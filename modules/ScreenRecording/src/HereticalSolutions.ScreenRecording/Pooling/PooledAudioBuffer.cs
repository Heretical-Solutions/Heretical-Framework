using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A pooled <see cref="IAudioBuffer"/>. <see cref="Dispose"/> returns the
	/// underlying sample buffer to its <see cref="AudioBufferPool"/> exactly once.
	/// </summary>
	public sealed class PooledAudioBuffer
		: IAudioBuffer
	{
		private readonly AudioBufferPool pool;

		private float[] buffer;
		private int length;
		private bool disposed = true;

		public int SampleRate { get; private set; }

		public int Channels { get; private set; }

		public int FrameCount { get; private set; }

		public long PtsTicks { get; private set; }

		public TimeBase TimeBase { get; private set; }

		public ReadOnlyMemory<float> Samples
		{
			get
			{
				if (disposed)
				{
					throw new ObjectDisposedException(nameof(PooledAudioBuffer));
				}

				return new ReadOnlyMemory<float>(buffer, 0, length);
			}
		}

		internal PooledAudioBuffer(AudioBufferPool pool)
		{
			this.pool = pool;
		}

		internal void Rent(
			float[] buffer,
			int length,
			int sampleRate,
			int channels,
			int frameCount,
			long ptsTicks,
			TimeBase timeBase)
		{
			this.buffer = buffer;
			this.length = length;
			SampleRate = sampleRate;
			Channels = channels;
			FrameCount = frameCount;
			PtsTicks = ptsTicks;
			TimeBase = timeBase;
			disposed = false;
		}

		public void FillFrom(ReadOnlySpan<float> source)
		{
			if (source.Length > buffer.Length)
			{
				throw new ArgumentException("Source is larger than the pooled buffer.", nameof(source));
			}

			source.CopyTo(buffer);
			length = source.Length;
		}

		/// <summary>Returns the buffer and object to the pool (idempotent).</summary>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}

			disposed = true;

			float[] toReturn = buffer;
			buffer = null;
			length = 0;

			pool.Recycle(this, toReturn);
		}
	}
}
