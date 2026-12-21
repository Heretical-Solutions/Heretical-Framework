using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.SpatialAudio
{
	/// <summary>
	/// Spatial audio source — the public-facing, transform-driven component.
	/// Wraps a driver ISource template, owns the voices it spawns, and keeps
	/// them position-synced each frame while the engine is ticking.
	/// </summary>
	public class SpatialAudioSource : IDisposable
	{
		private readonly SpatialAudioEngine engine;
		private readonly List<IVoice> liveVoices = new List<IVoice>();

		private bool disposed;

		/// <summary>Underlying driver-level source template.</summary>
		public ISource DriverSource { get; }

		/// <summary>Source name.</summary>
		public string Name => DriverSource.Name;

		/// <summary>The buffer this source plays.</summary>
		public IBuffer Buffer => DriverSource.Buffer;

		/// <summary>World position. Pushed to spatial voices each engine Update.</summary>
		public Vector3 Position { get; set; }

		/// <summary>World forward (cone direction when used).</summary>
		public Vector3 Forward { get; set; } = Vector3.UnitZ;

		/// <summary>Linear velocity (drives Doppler on capable drivers).</summary>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		/// <summary>
		/// True: non-spatial playback (2D). False: full 3D positional.
		/// Mirrors onto the driver source's Spatial settings.
		/// </summary>
		public bool Is2D
		{
			get => DriverSource.Spatial.Is2D;
			set
			{
				var s = DriverSource.Spatial;
				s.Is2D = value;
				DriverSource.Spatial = s;
			}
		}

		/// <summary>Spatial settings passthrough (min/max distance, model, rolloff, Doppler).</summary>
		public SpatialSettings Spatial
		{
			get => DriverSource.Spatial;
			set => DriverSource.Spatial = value;
		}

		/// <summary>Default playback volume for spawned voices.</summary>
		public float Volume
		{
			get => DriverSource.DefaultVolume;
			set => DriverSource.DefaultVolume = value;
		}

		/// <summary>Default playback pitch for spawned voices.</summary>
		public float Pitch
		{
			get => DriverSource.DefaultPitch;
			set => DriverSource.DefaultPitch = value;
		}

		/// <summary>Default playback mode (one-shot / loop).</summary>
		public PlaybackMode DefaultPlaybackMode
		{
			get => DriverSource.DefaultPlaybackMode;
			set => DriverSource.DefaultPlaybackMode = value;
		}

		/// <summary>Currently live voices spawned by this source.</summary>
		public IReadOnlyList<IVoice> LiveVoices => liveVoices;

		/// <summary>True if any voice is currently playing.</summary>
		public bool IsPlaying
		{
			get
			{
				for (int i = 0; i < liveVoices.Count; i++)
					if (liveVoices[i].IsPlaying)
						return true;
				return false;
			}
		}

		internal SpatialAudioSource(SpatialAudioEngine engine, ISource driverSource)
		{
			this.engine = engine;
			DriverSource = driverSource;
		}

		/// <summary>Plays the source (2D or 3D at current Position depending on Is2D).</summary>
		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(SpatialAudioSource));

			IVoice voice;
			var spatial = engine.ActiveDriver.GetCapability<ISpatialAudioDriver>();

			if (Is2D || spatial == null)
			{
				voice = DriverSource.Play(overrides);
			}
			else
			{
				voice = DriverSource.PlayAt(Position, overrides);
			}

			liveVoices.Add(voice);

			engine.Events.Publish(new VoiceStartedEvent { Voice = voice, Source = this });
			return voice;
		}

		/// <summary>Plays the source at an explicit position (3D).</summary>
		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(SpatialAudioSource));

			var voice = DriverSource.PlayAt(position, overrides);
			liveVoices.Add(voice);
			engine.Events.Publish(new VoiceStartedEvent { Voice = voice, Source = this });
			return voice;
		}

		/// <summary>Stops all live voices.</summary>
		public void StopAll()
		{
			for (int i = 0; i < liveVoices.Count; i++)
			{
				try { liveVoices[i].Stop(); } catch { }
			}
		}

		/// <summary>Per-frame sync: push position/velocity into live spatial voices; reclaim stopped ones.</summary>
		internal void Update(float deltaTime)
		{
			var spatial = engine.ActiveDriver?.GetCapability<ISpatialAudioDriver>();

			for (int i = liveVoices.Count - 1; i >= 0; i--)
			{
				var voice = liveVoices[i];

				if (voice.IsStopped)
				{
					liveVoices.RemoveAt(i);
					voice.Dispose();
					engine.Events.Publish(new VoiceStoppedEvent { Voice = voice, Source = this });
					continue;
				}

				if (spatial != null && !Is2D)
				{
					spatial.Set3DSourcePosition(voice, Position);
					spatial.Set3DSourceVelocity(voice, Velocity);
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;

			StopAll();
			for (int i = 0; i < liveVoices.Count; i++)
				liveVoices[i].Dispose();
			liveVoices.Clear();

			DriverSource?.Dispose();
		}
	}

	/// <summary>Published when a voice starts playing.</summary>
	public struct VoiceStartedEvent
	{
		/// <summary>The voice that started.</summary>
		public IVoice Voice;
		/// <summary>The owning spatial source.</summary>
		public SpatialAudioSource Source;
	}

	/// <summary>Published when a voice stops (collected on engine Update).</summary>
	public struct VoiceStoppedEvent
	{
		/// <summary>The voice that stopped.</summary>
		public IVoice Voice;
		/// <summary>The owning spatial source.</summary>
		public SpatialAudioSource Source;
	}
}
