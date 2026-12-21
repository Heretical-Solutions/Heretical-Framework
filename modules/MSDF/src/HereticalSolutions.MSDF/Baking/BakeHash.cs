using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// SHA-256 over font file bytes + codepoints + bake-relevant settings. Stored on
	/// the font asset so tooling can detect staleness without re-baking.
	/// </summary>
	public static class BakeHash
	{
		public static string Compute(string fontFilePath, uint[] codepoints, AtlasBakeSettings settings)
		{
			using (var sha = SHA256.Create())
			{
				void Feed(byte[] bytes)
				{
					if (bytes != null && bytes.Length > 0)
						sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
				}

				void FeedString(string s) => Feed(Encoding.UTF8.GetBytes(s ?? ""));

				Feed(System.IO.File.ReadAllBytes(fontFilePath));
				FeedString("\n--codepoints--\n");
				if (codepoints != null)
				{
					foreach (var cp in codepoints)
						Feed(BitConverter.GetBytes(cp));
				}
				FeedString("\n--settings--\n");
				FeedString(settings.FontSize.ToString(CultureInfo.InvariantCulture));
				FeedString(settings.PxRange.ToString(CultureInfo.InvariantCulture));
				FeedString(settings.Spacing.ToString(CultureInfo.InvariantCulture));
				FeedString(settings.OuterPadding.ToString(CultureInfo.InvariantCulture));
				FeedString(settings.AngleThreshold.ToString(CultureInfo.InvariantCulture));
				FeedString(settings.EdgeColoringSeed.ToString(CultureInfo.InvariantCulture));

				sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
				return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
			}
		}
	}
}
