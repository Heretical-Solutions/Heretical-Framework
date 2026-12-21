using System;

namespace HereticalSolutions.AssetPipeline.Processing.Cache
{
	/// <summary>
	/// Deterministic derived-cache key derivation:
	/// <c>key = xxHash64(sourceContentHash | recipeId | recipeVersion | paramsHash | upstreamKeys…)</c>.
	/// All components are hashed in a fixed order with length prefixes so no
	/// concatenation ambiguity exists; bumping a recipe version invalidates its
	/// entries; an upstream key change invalidates all downstream entries.
	/// </summary>
	public static class DerivedCacheKeys
	{
		/// <summary>
		/// Computes the cache key of one recipe run.
		/// </summary>
		/// <param name="sourceContentHash">xxHash64 of the source content.</param>
		/// <param name="recipeId">Recipe id string.</param>
		/// <param name="recipeVersion">Recipe version.</param>
		/// <param name="parameters">Node parameter string (may be empty).</param>
		/// <param name="upstreamKeys">Cache keys of the upstream runs, in binding order.</param>
		public static ulong Compute(
			ulong sourceContentHash,
			string recipeId,
			int recipeVersion,
			string parameters,
			ulong[] upstreamKeys)
		{
			var hash = Archives.XxHash64.Create();

			AppendULong(ref hash, sourceContentHash);

			AppendString(ref hash, recipeId);

			AppendInt(ref hash, recipeVersion);

			AppendString(ref hash, parameters ?? string.Empty);

			AppendInt(ref hash, upstreamKeys != null ? upstreamKeys.Length : 0);

			if (upstreamKeys != null)
			{
				for (int i = 0; i < upstreamKeys.Length; i++)
					AppendULong(ref hash, upstreamKeys[i]);
			}

			return hash.FinalizeHash();
		}

		/// <summary>
		/// One-shot xxHash64 of a byte array (source content hashing).
		/// </summary>
		public static ulong HashBytes(byte[] data)
		{
			return Archives.XxHash64.Compute(data);
		}

		private static void AppendString(ref Archives.XxHash64 hash, string value)
		{
			byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value);

			AppendInt(ref hash, bytes.Length);

			hash.Update(bytes, 0, bytes.Length);
		}

		private static void AppendInt(ref Archives.XxHash64 hash, int value)
		{
			var bytes = BitConverter.GetBytes(value);

			if (!BitConverter.IsLittleEndian)
				Array.Reverse(bytes);

			hash.Update(bytes, 0, bytes.Length);
		}

		private static void AppendULong(ref Archives.XxHash64 hash, ulong value)
		{
			var bytes = BitConverter.GetBytes(value);

			if (!BitConverter.IsLittleEndian)
				Array.Reverse(bytes);

			hash.Update(bytes, 0, bytes.Length);
		}
	}
}
