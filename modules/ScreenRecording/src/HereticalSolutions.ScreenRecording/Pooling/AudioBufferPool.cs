using System.Buffers;
using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Pool of reusable <see cref="PooledAudioBuffer"/>s and their sample buffers,
	/// for a zero-allocation steady-state audio path. Buffers come from
	/// <see cref="ArrayPool{Single}.Shared"/>. Thread-safe; not static.
	/// </summary>
	public sealed class AudioBufferPool
	{
		private readonly object gate = new object();
		private readonly Stack<PooledAudioBuffer> cache = new Stack<PooledAudioBuffer>();

		/// <summary>
		/// Rents a buffer holding at least <paramref name="minSamples"/> floats.
		/// Dispose the returned buffer exactly once to return it to the pool.
		/// </summary>
		public PooledAudioBuffer Rent(
			int minSamples,
			int sampleRate,
			int channels,
			int frameCount,
			long ptsTicks,
			TimeBase timeBase)
		{
			PooledAudioBuffer item;

			lock (gate)
			{
				item = cache.Count > 0
					? cache.Pop()
					: new PooledAudioBuffer(this);
			}

			float[] buffer = ArrayPool<float>.Shared.Rent(minSamples);

			item.Rent(
				buffer,
				minSamples,
				sampleRate,
				channels,
				frameCount,
				ptsTicks,
				timeBase);

			return item;
		}

		/// <summary>Recycles a disposed buffer (called by <see cref="PooledAudioBuffer.Dispose"/>).</summary>
		internal void Recycle(PooledAudioBuffer item, float[] buffer)
		{
			if (buffer != null)
			{
				ArrayPool<float>.Shared.Return(buffer, clearArray: false);
			}

			lock (gate)
			{
				cache.Push(item);
			}
		}
	}
}
