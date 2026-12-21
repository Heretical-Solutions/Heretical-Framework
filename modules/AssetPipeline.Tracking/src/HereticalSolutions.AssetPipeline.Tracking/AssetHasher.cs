using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Content hashing for change classification. SHA-256, lowercase hex.
	/// </summary>
	public static class AssetHasher
	{
		/// <summary>Computes the hash of a file on disk.</summary>
		public static string ComputeHash(string filePath)
		{
			using (FileStream stream = File.OpenRead(filePath))
			{
				return ComputeHash(stream);
			}
		}

		/// <summary>Computes the hash of a stream's remaining content.</summary>
		public static string ComputeHash(Stream stream)
		{
			using (SHA256 sha = SHA256.Create())
			{
				byte[] bytes = sha.ComputeHash(stream);

				return ToLowerHex(bytes);
			}
		}

		/// <summary>Computes the hash of a byte array.</summary>
		public static string ComputeHash(byte[] data)
		{
			using (SHA256 sha = SHA256.Create())
			{
				byte[] bytes = sha.ComputeHash(data);

				return ToLowerHex(bytes);
			}
		}

		private static string ToLowerHex(byte[] bytes)
		{
			StringBuilder builder = new StringBuilder(bytes.Length * 2);

			for (int i = 0; i < bytes.Length; i++)
				builder.Append(bytes[i].ToString("x2"));

			return builder.ToString();
		}
	}
}
