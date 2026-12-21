using System;
using System.Collections.Generic;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Audio engine orchestrator.
	/// Owns the active driver, voice pool, and buffer cache.
	/// </summary>
	public class AudioEngine : IDisposable
	{
		private readonly ILogger logger;

		private readonly List<IAudioDriver> drivers;
		private IAudioDriver activeDriver;

		private readonly VoicePool voicePool;
		private readonly BufferCache bufferCache;

		/// <summary>Currently active driver.</summary>
		public IAudioDriver ActiveDriver => activeDriver;

		/// <summary>All instantiated drivers.</summary>
		public IReadOnlyList<IAudioDriver> AllDrivers => drivers;

		/// <summary>Voice pool bound to the active driver.</summary>
		public VoicePool Voices => voicePool;

		/// <summary>Buffer cache bound to the active driver.</summary>
		public BufferCache Buffers => bufferCache;

		/// <summary>
		/// Constructs the engine: discovers drivers, selects the best one for the settings, initializes it.
		/// </summary>
		public AudioEngine(AudioSettings settings, ILogger logger = null)
		{
			this.logger = logger;

			drivers = new List<IAudioDriver>(DriverCatalog.DiscoverDrivers());

			if (drivers.Count == 0)
				throw new AudioException(
					AudioErrorCode.InvalidConfiguration,
					"No audio drivers registered in DriverCatalog");

			activeDriver = SelectAndInitialize(drivers, settings);

			voicePool = new VoicePool(activeDriver);
			bufferCache = new BufferCache(activeDriver);
		}

		private IAudioDriver SelectAndInitialize(List<IAudioDriver> candidates, AudioSettings settings)
		{
			// Preferred driver by name, if any
			if (!string.IsNullOrEmpty(settings.PreferredDriverName))
			{
				foreach (var d in candidates)
				{
					if (string.Equals(d.Info.Name, settings.PreferredDriverName, StringComparison.OrdinalIgnoreCase))
					{
						if (d.Initialize(settings))
							return d;
						throw new AudioException(
							AudioErrorCode.InvalidConfiguration,
							$"Preferred driver '{settings.PreferredDriverName}' failed to initialize");
					}
				}

				throw new AudioException(
					AudioErrorCode.DeviceNotFound,
					$"Preferred driver '{settings.PreferredDriverName}' not found");
			}

			// Initialize and select by capability score
			var initialized = new List<IAudioDriver>();
			foreach (var d in candidates)
			{
				if (d.Initialize(settings))
					initialized.Add(d);
			}

			if (initialized.Count == 0)
				throw new AudioException(
					AudioErrorCode.InvalidConfiguration,
					"No audio driver could be initialized");

			return DriverSelector.SelectBest(initialized, settings);
		}

		/// <summary>
		/// Switches the active driver. Rebinds voice pool and buffer cache to the new driver.
		/// </summary>
		public void SwitchDriver(IAudioDriver newDriver)
		{
			if (newDriver == null)
				throw new ArgumentNullException(nameof(newDriver));

			activeDriver = newDriver;
			voicePool.SetDriver(newDriver);
			bufferCache.SetDriver(newDriver);
		}

		/// <summary>
		/// Plays a source through the active driver via the voice pool.
		/// </summary>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			return voicePool.Rent(source, overrides);
		}

		/// <summary>
		/// Per-frame update.
		/// </summary>
		public void Update(float deltaTime)
		{
			activeDriver?.Update(deltaTime);
			voicePool.Update(deltaTime);
			bufferCache.CollectGarbage();
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			voicePool.Dispose();
			bufferCache.Dispose();

			foreach (var driver in drivers)
				driver.Dispose();
		}
	}
}
