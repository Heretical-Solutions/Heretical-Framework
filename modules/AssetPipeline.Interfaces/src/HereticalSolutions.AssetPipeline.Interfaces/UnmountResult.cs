using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Result of a failed <see cref="IAssetRuntime.Unmount(IAssetArchive)"/>: the
	/// assets of the archive that are still referenced, named by guid and name.
	/// </summary>
	public sealed class UnmountResult
	{
		private static readonly OffendingAsset[] EmptyOffenders = new OffendingAsset[0];

		private UnmountResult(bool success, OffendingAsset[] offenders)
		{
			Success = success;
			Offenders = offenders;
		}

		/// <summary>True when the archive was unmounted.</summary>
		public bool Success { get; }

		/// <summary>
		/// The still-referenced assets that blocked the unmount. Empty when
		/// <see cref="Success"/> is true.
		/// </summary>
		public OffendingAsset[] Offenders { get; }

		/// <summary>A successful result.</summary>
		public static UnmountResult Succeeded()
		{
			return new UnmountResult(true, EmptyOffenders);
		}

		/// <summary>A refused result naming the offending assets.</summary>
		public static UnmountResult Refused(OffendingAsset[] offenders)
		{
			if (offenders == null || offenders.Length == 0)
				throw new ArgumentException("A refused unmount must name at least one offender.", nameof(offenders));

			return new UnmountResult(false, offenders);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			if (Success)
				return "Unmount succeeded.";

			System.Text.StringBuilder builder = new System.Text.StringBuilder();

			builder.Append("Unmount refused; still-referenced assets: ");

			for (int i = 0; i < Offenders.Length; i++)
			{
				if (i > 0)
					builder.Append(", ");

				builder.Append(Offenders[i].ToString());
			}

			return builder.ToString();
		}
	}
}
