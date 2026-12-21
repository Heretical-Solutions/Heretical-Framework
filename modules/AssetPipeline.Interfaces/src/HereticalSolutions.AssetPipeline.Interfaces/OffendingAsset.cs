using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Identifies one still-referenced asset that blocks an unmount; unmount
	/// names offenders instead of reporting a bare failure.
	/// </summary>
	public readonly struct OffendingAsset
	{
		/// <summary>Guid of the still-referenced asset.</summary>
		public readonly Guid Guid;

		/// <summary>Name of the still-referenced asset (may be empty).</summary>
		public readonly string Name;

		/// <summary>Number of live leases still holding the asset.</summary>
		public readonly int ActiveReferenceCount;

		/// <summary>
		/// Creates the record.
		/// </summary>
		public OffendingAsset(Guid guid, string name, int activeReferenceCount)
		{
			Guid = guid;
			Name = name;
			ActiveReferenceCount = activeReferenceCount;
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return "'" + (Name ?? string.Empty) + "' (" + Guid.ToString("N")
				+ ", " + ActiveReferenceCount + " refs)";
		}
	}
}
