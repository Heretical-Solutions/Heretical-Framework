using System;
using System.IO;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// Per-test temp directory + deterministic payload helpers.
	/// </summary>
	internal sealed class TempScope : IDisposable
	{
		public TempScope()
		{
			DirectoryPath = System.IO.Path.Combine(
				System.IO.Path.GetTempPath(),
				"ftxv2-tests-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(DirectoryPath);
		}

		public string DirectoryPath { get; }

		public string File(string name)
		{
			return System.IO.Path.Combine(DirectoryPath, name);
		}

		public void Dispose()
		{
			try
			{
				if (Directory.Exists(DirectoryPath))
					Directory.Delete(DirectoryPath, recursive: true);
			}
			catch
			{
				// Best-effort cleanup; the OS temp cleaner handles stragglers.
			}
		}

		/// <summary>Deterministic pseudo-random payload (stable across runs).</summary>
		public static byte[] Pattern(int size)
		{
			var bytes = new byte[size];

			for (int i = 0; i < size; i++)
				bytes[i] = (byte)((i * 31 + 17) & 0xFF);

			return bytes;
		}

		public static void AssertBytesEqual(byte[] expected, byte[] actual, string context)
		{
			NUnit.Framework.Assert.AreEqual(
				expected.Length, actual.Length, context + ": length mismatch");

			for (int i = 0; i < expected.Length; i++)
			{
				if (expected[i] != actual[i])
				{
					NUnit.Framework.Assert.Fail(
						$"{context}: first mismatch at byte {i} " +
						$"(expected {expected[i]}, got {actual[i]})");
				}
			}
		}
	}
}
