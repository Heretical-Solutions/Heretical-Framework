using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class BufferPoolTests
	{
		[Test]
		public void Rent_ReturnsAtLeastMinimumLength()
		{
			var pool = new BufferPool();

			byte[] buffer = pool.Rent(128 * 1024);

			try
			{
				Assert.NotNull(buffer);
				Assert.GreaterOrEqual(buffer.Length, 128 * 1024);
			}
			finally
			{
				pool.Return(buffer);
			}
		}

		[Test]
		public void Return_AcceptsReturnedBuffers()
		{
			var pool = new BufferPool();

			byte[] first = pool.Rent(1024);

			pool.Return(first);

			byte[] second = pool.Rent(1024);

			Assert.NotNull(second);
			Assert.GreaterOrEqual(second.Length, 1024);

			pool.Return(second);
		}

		[Test]
		public void Return_Null_IsIgnored()
		{
			var pool = new BufferPool();

			Assert.DoesNotThrow(() => pool.Return(null));
		}
	}
}
