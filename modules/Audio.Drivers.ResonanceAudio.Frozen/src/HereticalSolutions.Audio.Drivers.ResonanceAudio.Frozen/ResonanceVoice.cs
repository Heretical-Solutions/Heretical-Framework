using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen
{
	/// <summary>
	/// Resonance voice — a sound-object source in the native graph plus a PCM
	/// cursor; pushes one frame block per driver Update.
	/// </summary>
	public unsafe class ResonanceVoice : IVoice
	{
		private readonly ResonanceAudioDriver driver;
		private readonly ResonanceSource templateSource;

		private int sourceId = -1;
		private bool disposed;
		private int pcmCursor = 0;

		private float volume = 1f;
		private float pitch = 1f;
		private Vector3? position = null;
		private Vector3? velocity = null;
		private VoiceState state = VoiceState.Stopped;
		private PlaybackMode playbackMode = PlaybackMode.OneShot;

		private readonly float[] frameScratch;
		private readonly float durationSeconds;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying => state == VoiceState.Playing;

		/// <inheritdoc/>
		public bool IsPaused => state == VoiceState.Paused;

		/// <inheritdoc/>
		public bool IsStopped => state == VoiceState.Stopped;

		/// <inheritdoc/>
		public VoiceState State => state;

		/// <inheritdoc/>
		public float Volume
		{
			get => volume;
			set
			{
				volume = Math.Clamp(value, 0f, 1f);
				if (sourceId >= 0)
					ResonanceNative.ResonanceAudio_SetSourceVolume(driver.Api, sourceId, volume);
			}
		}

		/// <inheritdoc/>
		public float Pitch { get => pitch; set => pitch = Math.Max(0.01f, value); }

		/// <inheritdoc/>
		public Vector3? Position
		{
			get => position;
			set
			{
				position = value;
				if (sourceId >= 0 && value.HasValue)
					ResonanceNative.ResonanceAudio_SetSourcePosition(
						driver.Api, sourceId, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public Vector3? Velocity { get => velocity; set => velocity = value; }

		/// <inheritdoc/>
		public float ElapsedTime => pcmCursor / 44100f;

		/// <inheritdoc/>
		public float TotalDuration => durationSeconds;

		/// <inheritdoc/>
		public float NormalizedTime => durationSeconds > 0f ? Math.Clamp(ElapsedTime / durationSeconds, 0f, 1f) : 0f;

		internal ResonanceVoice(ResonanceAudioDriver driver, ResonanceSource source)
		{
			this.driver = driver;
			templateSource = source;
			durationSeconds = (float)(source.Buffer?.Duration.TotalSeconds ?? 0.0);
			playbackMode = source.DefaultPlaybackMode;
			frameScratch = new float[driver.FrameSize];
		}

		/// <summary>Creates the native sound-object source and starts playback.</summary>
		public void Play()
		{
			if (disposed) return;

			sourceId = ResonanceNative.ResonanceAudio_CreateSoundObjectSource(
				driver.Api, ResonanceNative.RENDERING_BINAURAL_HIGH_QUALITY);

			if (sourceId < 0)
				throw new Audio.Core.AudioException(
					Audio.Core.AudioErrorCode.NativeCallFailed,
					"ResonanceAudio source creation failed");

			if (position.HasValue)
				ResonanceNative.ResonanceAudio_SetSourcePosition(
					driver.Api, sourceId, position.Value.X, position.Value.Y, position.Value.Z);
			ResonanceNative.ResonanceAudio_SetSourceVolume(driver.Api, sourceId, volume);

			state = VoiceState.Playing;
		}

		/// <summary>
		/// Pushes the next frame block of the source's PCM into the native graph.
		/// Stops when the buffer is exhausted (non-looping).
		/// </summary>
		internal void PushNextFrame()
		{
			if (state != VoiceState.Playing || sourceId < 0) return;

			var buffer = templateSource.Buffer as ResonanceBuffer;
			if (buffer == null || buffer.MonoPcm.Length == 0) return;

			var pcm = buffer.MonoPcm;
			int frame = driver.FrameSize;
			int remaining = pcm.Length - pcmCursor;
			int count = Math.Min(frame, remaining);

			Array.Clear(frameScratch, 0, frame);
			if (count > 0)
				Array.Copy(pcm, pcmCursor, frameScratch, 0, count);

			fixed (float* p = frameScratch)
			{
				ResonanceNative.ResonanceAudio_SetInterleavedBufferFloat(driver.Api, sourceId, p, count > 0 ? count : frame);
			}

			pcmCursor += count;

			if (remaining <= 0)
			{
				if (playbackMode == PlaybackMode.Loop)
					pcmCursor = 0;
				else
					state = VoiceState.Stopped;
			}
		}

		/// <inheritdoc/>
		public void Pause() { if (state == VoiceState.Playing) state = VoiceState.Paused; }

		/// <inheritdoc/>
		public void Resume() { if (state == VoiceState.Paused) state = VoiceState.Playing; }

		/// <inheritdoc/>
		public void Stop()
		{
			state = VoiceState.Stopped;
			pcmCursor = 0;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds) => Stop();

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			pcmCursor = (int)(Math.Clamp(seconds, 0f, durationSeconds > 0f ? durationSeconds : seconds) * 44100f);
			if (state == VoiceState.Stopped) state = VoiceState.Playing;
		}

		/// <summary>Applies playback mode.</summary>
		internal void SetPlaybackMode(PlaybackMode mode) => playbackMode = mode;

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;
			state = VoiceState.Stopped;
			if (sourceId >= 0 && driver.IsInitialized)
			{
				ResonanceNative.ResonanceAudio_DestroySource(driver.Api, sourceId);
				sourceId = -1;
			}
		}
	}
}
