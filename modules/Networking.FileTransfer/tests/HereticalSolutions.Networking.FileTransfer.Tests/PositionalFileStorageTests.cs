using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class PositionalFileStorageTests
	{
		[Test]
		public void ShuffledPositionalWrites_ProduceExactSource()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				byte[] source = TempScope.Pattern(100_013);

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					const int pieceSize = 8_192;

					int pieceCount = (source.Length + pieceSize - 1) / pieceSize;

					var order = new int[pieceCount];

					for (int i = 0; i < pieceCount; i++)
						order[i] = i;

					// Deterministic Fisher-Yates shuffle.
					var random = new Random(42);

					for (int i = pieceCount - 1; i > 0; i--)
					{
						int j = random.Next(i + 1);

						(order[i], order[j]) = (order[j], order[i]);
					}

					for (int k = 0; k < pieceCount; k++)
					{
						int piece = order[k];

						long offset = (long)piece * pieceSize;

						int count = (int)Math.Min(pieceSize, source.Length - offset);

						var pieceBuffer = new byte[count];

						Array.Copy(source, offset, pieceBuffer, 0, count);

						storage.WriteAsync(offset, pieceBuffer, count, default)
							.GetAwaiter().GetResult();
					}

					storage.HardFlush();
				}

				TempScope.AssertBytesEqual(
					source,
					File.ReadAllBytes(file),
					"shuffled writes");
			}
		}

		[Test]
		public void OverlappingWrites_LastWriterWins()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					byte[] baseData = TempScope.Pattern(4096);

					storage.WriteAsync(0, baseData, baseData.Length, default)
						.GetAwaiter().GetResult();

					// Overwrite the middle with a different pattern.
					var overwrite = new byte[2048];

					for (int i = 0; i < overwrite.Length; i++)
						overwrite[i] = 0xAB;

					storage.WriteAsync(1024, overwrite, overwrite.Length, default)
						.GetAwaiter().GetResult();

					Array.Copy(overwrite, 0, baseData, 1024, overwrite.Length);

					storage.HardFlush();

					TempScope.AssertBytesEqual(
						baseData,
						File.ReadAllBytes(file),
						"overlapping writes");
				}
			}
		}

		[Test]
		public void EnsureLength_ExtendsWithZeros_AndPreservesData()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					byte[] head = TempScope.Pattern(128);

					storage.WriteAsync(0, head, head.Length, default)
						.GetAwaiter().GetResult();

					storage.EnsureLength(4096);

					Assert.AreEqual(4096, storage.Length);

					storage.HardFlush();
				}

				byte[] onDisk = File.ReadAllBytes(file);

				Assert.AreEqual(4096, onDisk.Length);

				for (int i = 128; i < onDisk.Length; i++)
					Assert.AreEqual(0, onDisk[i], $"byte {i} in the extended region");

				TempScope.AssertBytesEqual(
					TempScope.Pattern(128),
					onDisk.AsSpan(0, 128).ToArray(),
					"prefix preserved");
			}
		}

		[Test]
		public void TrimTo_AfterGrowth_ShortensToExactLength()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					byte[] data = TempScope.Pattern(8192);

					storage.WriteAsync(0, data, data.Length, default)
						.GetAwaiter().GetResult();

					storage.TrimTo(1000);

					Assert.AreEqual(1000, storage.Length);

					storage.HardFlush();
				}

				byte[] onDisk = File.ReadAllBytes(file);

				Assert.AreEqual(1000, onDisk.Length);

				TempScope.AssertBytesEqual(
					TempScope.Pattern(8192).AsSpan(0, 1000).ToArray(),
					onDisk,
					"trimmed prefix");
			}
		}

		[Test]
		public void Preallocation_ProducesExactLength_GrowBeyondWorks()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file, preallocateLength: 65_536);

					Assert.AreEqual(65_536, storage.Length);
					Assert.IsFalse(storage.GrowAsWritten);

					// Writes landing exactly at the pre-allocated end must extend.
					byte[] tail = TempScope.Pattern(100);

					storage.WriteAsync(65_536, tail, tail.Length, default)
						.GetAwaiter().GetResult();

					Assert.AreEqual(65_636, storage.Length);

					storage.HardFlush();
				}

				byte[] onDisk = File.ReadAllBytes(file);

				Assert.AreEqual(65_636, onDisk.Length);

				for (int i = 0; i < 65_536; i++)
					Assert.AreEqual(0, onDisk[i], $"pre-allocated byte {i}");

				TempScope.AssertBytesEqual(
					TempScope.Pattern(100),
					onDisk.AsSpan(65_536, 100).ToArray(),
					"tail beyond pre-allocation");
			}
		}

		[Test]
		public void ConcurrentWrites_FromMultipleTasks_AllLand()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				const int writers = 32;
				const int blockSize = 2048;

				byte[] expected = TempScope.Pattern(writers * blockSize);

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					var tasks = new Task[writers];

					for (int w = 0; w < writers; w++)
					{
						long offset = (long)w * blockSize;

						var block = new byte[blockSize];

						Array.Copy(expected, offset, block, 0, blockSize);

						tasks[w] = storage.WriteAsync(offset, block, blockSize, default);
					}

					Task.WaitAll(tasks);

					storage.HardFlush();
				}

				TempScope.AssertBytesEqual(
					expected,
					File.ReadAllBytes(file),
					"concurrent writes");
			}
		}

		[Test]
		public void HardFlush_MakesDataReadableWhileOpen()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				byte[] data = TempScope.Pattern(512);

				using (var storage = new PositionalFileStorage())
				{
					storage.Open(file);

					storage.WriteAsync(0, data, data.Length, default)
						.GetAwaiter().GetResult();

					storage.HardFlush();

					// FileShare.Read must allow a concurrent reader while open.
					TempScope.AssertBytesEqual(
						data,
						File.ReadAllBytes(file),
						"read while open");
				}
			}
		}

		[Test]
		public void Misuse_ThrowsClearErrors()
		{
			using (var scope = new TempScope())
			{
				string file = scope.File("data.bin");

				using (var storage = new PositionalFileStorage())
				{
					Assert.Throws<InvalidOperationException>(
						() => storage.EnsureLength(10),
						"write before open");

					storage.Open(file);

					Assert.Throws<InvalidOperationException>(
						() => storage.Open(file),
						"double open");

					Assert.Throws<ArgumentOutOfRangeException>(
						() => storage
							.WriteAsync(-1, new byte[1], 1, default)
							.GetAwaiter().GetResult(),
						"negative offset");
				}
			}
		}
	}
}
