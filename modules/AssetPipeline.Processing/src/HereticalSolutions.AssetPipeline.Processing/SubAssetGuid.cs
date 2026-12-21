using System;
using System.Security.Cryptography;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Processing
{
	/// <summary>
	/// Deterministic sub-asset guid derivation (the pipeline identity model):
	/// <c>guid = MD5(parentGuid + "/" + subAssetPath)</c> — the parent guid's
	/// "N" hex form, the forward slash, UTF-8, and the raw MD5 bytes interpreted
	/// as a guid. Deterministic, idempotent: re-running the same source produces
	/// identical sub-asset guids.
	/// </summary>
	public static class SubAssetGuid
	{
		/// <summary>
		/// Derives the guid of a sub-asset at <paramref name="subAssetPath"/>
		/// inside the source identified by <paramref name="parentGuid"/>.
		/// </summary>
		public static Guid Derive(Guid parentGuid, string subAssetPath)
		{
			if (subAssetPath == null)
				throw new ArgumentNullException(nameof(subAssetPath));

			string combined = parentGuid.ToString("N") + "/" + subAssetPath;

			byte[] bytes;

			using (MD5 md5 = MD5.Create())
				bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(combined));

			return new Guid(bytes);
		}
	}
}
