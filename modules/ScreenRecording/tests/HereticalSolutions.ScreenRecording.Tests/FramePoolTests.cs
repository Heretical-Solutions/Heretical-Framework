using System;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class FramePoolTests
	{
		[Test]
		public void Rent_ProducesUsableFrame()
		{
			var pool = new FramePool();

			var frame = pool.Rent(
				minBytes: 64,
				width: 4,
				height: 4,
				format: PixelFormat.RGBA32,
				strideBytes: 16,
				ptsTicks: 123,
				timeBase: TimeBase.Default);

			Assert.That(frame.Width, Is.EqualTo(4));
			Assert.That(frame.Format, Is.EqualTo(PixelFormat.RGBA32));
			Assert.That(frame.PtsTicks, Is.EqualTo(123));
			Assert.That(frame.Data.Length, Is.GreaterThanOrEqualTo(64));

			frame.Dispose();
		}

		[Test]
		public void Data_ThrowsAfterDispose()
		{
			var pool = new FramePool();
			var frame = pool.Rent(64, 4, 4, PixelFormat.RGBA32, 16, 0, TimeBase.Default);

			frame.Dispose();

			Assert.Throws<ObjectDisposedException>(() =>
			{
				var _ = frame.Data;
			});
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			var pool = new FramePool();
			var frame = pool.Rent(64, 4, 4, PixelFormat.RGBA32, 16, 0, TimeBase.Default);

			frame.Dispose();
			Assert.DoesNotThrow(() => frame.Dispose(), "Double dispose must be safe.");
		}

		[Test]
		public void ReusesBuffer_AcrossRentDispose()
		{
			var pool = new FramePool();

			var f1 = pool.Rent(128, 4, 4, PixelFormat.RGBA32, 16, 0, TimeBase.Default);
			ReadOnlyMemory<byte> mem1 = f1.Data;
			f1.Dispose();

			var f2 = pool.Rent(128, 4, 4, PixelFormat.RGBA32, 16, 0, TimeBase.Default);
			ReadOnlyMemory<byte> mem2 = f2.Data;
			f2.Dispose();

			// ArrayPool should hand back the same underlying array for same-size rents.
			bool reused =
				System.Runtime.InteropServices.MemoryMarshal.TryGetArray<byte>(mem1, out var s1) &&
				System.Runtime.InteropServices.MemoryMarshal.TryGetArray<byte>(mem2, out var s2) &&
				ReferenceEquals(s1.Array, s2.Array);

			Assert.That(reused, Is.True, "Pool should reuse the underlying buffer (non-alloc steady state).");
		}

		[Test]
		public void AudioBufferPool_RentDispose_Works()
		{
			var pool = new AudioBufferPool();
			var buf = pool.Rent(256, 48000, 2, 128, 7, TimeBase.Default);

			Assert.That(buf.SampleRate, Is.EqualTo(48000));
			Assert.That(buf.Channels, Is.EqualTo(2));
			Assert.That(buf.PtsTicks, Is.EqualTo(7));
			Assert.That(buf.Samples.Length, Is.GreaterThanOrEqualTo(256));

			buf.Dispose();
			Assert.Throws<ObjectDisposedException>(() => { var _ = buf.Samples; });
		}
	}
}
