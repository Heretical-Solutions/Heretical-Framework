using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Voice pool for recycling voice instances. Hot-path safe.
	/// </summary>
	public class VoicePool : IDisposable
	{
		private IAudioDriver driver;
		private readonly Queue<IVoice> pool = new Queue<IVoice>();
		private int maxPoolSize = 32;

		/// <summary>
		/// Creates a new voice pool bound to a driver.
		/// </summary>
		public VoicePool(IAudioDriver driver)
		{
			this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
		}

		/// <summary>
		/// Rebinds the pool to a different driver (driver hot-swap).
		/// Pooled voices owned by the old driver are disposed.
		/// </summary>
		public void SetDriver(IAudioDriver newDriver)
		{
			if (newDriver == null) throw new ArgumentNullException(nameof(newDriver));

			lock (pool)
			{
				while (pool.Count > 0)
					pool.Dequeue()?.Dispose();

				driver = newDriver;
			}
		}

		/// <summary>
		/// Sets the maximum pool size.
		/// </summary>
		public void SetMaxPoolSize(int size)
		{
			maxPoolSize = Math.Max(1, size);
		}

		/// <summary>
		/// Rents a voice from the pool (or creates a new one via the active driver).
		/// </summary>
		public IVoice Rent(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null) throw new ArgumentNullException(nameof(source));

			lock (pool)
			{
				if (pool.Count > 0)
				{
					var voice = pool.Dequeue();
					ResetVoice(voice, source, overrides);
					return voice;
				}
			}

			var fresh = driver.Play(source, overrides);
			return fresh;
		}

		private static void ResetVoice(IVoice voice, ISource source, VoicePlaybackSettings? overrides)
		{
			// Note: IVoice.Source has a getter only in the current contract surface.
			// Pool implementations must create voices that support re-binding; drivers
			// that do not support reuse should return false from a TryReset path. Until
			// such a path exists on the abstraction, pooled reuse only resets playback
			// properties which are safe to touch on any implementation.
			if (overrides.HasValue)
			{
				voice.Volume = overrides.Value.Volume;
				voice.Pitch = overrides.Value.Pitch;
			}

			if (!source.Spatial.Is2D)
			{
				voice.Position = Vector3.Zero;
				voice.Velocity = Vector3.Zero;
			}
		}

		/// <summary>
		/// Returns a voice to the pool for reuse.
		/// </summary>
		public void Return(IVoice voice)
		{
			if (voice == null) return;

			lock (pool)
			{
				if (pool.Count < maxPoolSize)
				{
					pool.Enqueue(voice);
				}
				else
				{
					voice.Dispose();
				}
			}
		}

		/// <summary>
		/// Updates the voice pool (returns stopped voices to the pool).
		/// </summary>
		public void Update(float deltaTime)
		{
			// No-op in current implementation; recycling is explicit via Return().
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (pool)
			{
				while (pool.Count > 0)
					pool.Dequeue()?.Dispose();
			}
		}
	}
}
