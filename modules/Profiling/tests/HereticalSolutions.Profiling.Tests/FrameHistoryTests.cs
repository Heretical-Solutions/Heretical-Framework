using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Frame history ring buffer: capacity, wrapping, ordering.
	/// </summary>
	[TestFixture]
	public class FrameHistoryTests
	{
		[Test]
		public void RingBuffer_StoresUpToCapacity()
		{
			var buffer = new FrameHistoryBuffer(capacity: 5);

			for (int i = 0; i < 5; i++)
			{
				buffer.RecordFrame(new FrameSnapshot
				{
					FrameNumber = i + 1,
					FrameTimeMs = 16.6,
					Markers = System.Array.Empty<MarkerSnapshot>(),
				});
			}

			Assert.AreEqual(5, buffer.Count);
			Assert.AreEqual(5, buffer.Capacity);
		}

		[Test]
		public void RingBuffer_WrapsAround()
		{
			var buffer = new FrameHistoryBuffer(capacity: 3);

			for (int i = 0; i < 7; i++)
			{
				buffer.RecordFrame(new FrameSnapshot
				{
					FrameNumber = i + 1,
					FrameTimeMs = 16.6,
					Markers = System.Array.Empty<MarkerSnapshot>(),
				});
			}

			Assert.AreEqual(3, buffer.Count);

			// Should have frames 5, 6, 7 (oldest overwritten)
			Assert.AreEqual(5, buffer.GetFrame(0).FrameNumber);
			Assert.AreEqual(6, buffer.GetFrame(1).FrameNumber);
			Assert.AreEqual(7, buffer.GetFrame(2).FrameNumber);
		}

		[Test]
		public void RingBuffer_OldestToNewest()
		{
			var buffer = new FrameHistoryBuffer(capacity: 4);

			for (int i = 0; i < 4; i++)
			{
				buffer.RecordFrame(new FrameSnapshot
				{
					FrameNumber = i + 1,
					FrameTimeMs = 16.6,
					Markers = System.Array.Empty<MarkerSnapshot>(),
				});
			}

			Assert.AreEqual(1, buffer.GetFrame(0).FrameNumber);
			Assert.AreEqual(4, buffer.GetFrame(3).FrameNumber);
		}

		[Test]
		public void RingBuffer_Clear_ResetsCount()
		{
			var buffer = new FrameHistoryBuffer(capacity: 3);

			buffer.RecordFrame(new FrameSnapshot
			{
				FrameNumber = 1,
				FrameTimeMs = 16.6,
				Markers = System.Array.Empty<MarkerSnapshot>(),
			});

			Assert.AreEqual(1, buffer.Count);

			buffer.Clear();

			Assert.AreEqual(0, buffer.Count);
		}

		[Test]
		public void RingBuffer_GetFrame_InvalidIndex_Throws()
		{
			var buffer = new FrameHistoryBuffer(capacity: 3);

			Assert.Throws<System.ArgumentOutOfRangeException>(
				() => buffer.GetFrame(0));
		}
	}
}
