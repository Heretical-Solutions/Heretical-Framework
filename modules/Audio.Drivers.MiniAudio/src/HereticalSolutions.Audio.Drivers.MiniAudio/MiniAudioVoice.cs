using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace HereticalSolutions.Audio.Drivers.MiniAudio
{
	/// <summary>
	/// MiniAudio voice. Wraps a native ma_sound initialized from a file path
	/// (or a temp WAV materialized from in-memory PCM).
	/// </summary>
	public unsafe class MiniAudioVoice : IVoice
	{
		private const int MA_SOUND_REGION_BYTES = 512;

		private readonly MiniAudioDriver driver;
		private readonly MiniAudioSource templateSource;

		private byte[] soundRegion;
		private GCHandle soundPin;
		private IntPtr soundPtr = IntPtr.Zero;

		private string tempWavPath;
		private bool disposed = false;

		private Vector3? position = null;
		private Vector3? velocity = null;
		private float volume = 1f;
		private float pitch = 1f;
		private float cachedDurationSeconds = 0f;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying
		{
			get
			{
				if (!driver.IsInitialized || soundPtr == IntPtr.Zero)
					return false;
				return MiniAudioNative.ma_sound_is_playing((void*)soundPtr);
			}
		}

		/// <inheritdoc/>
		public bool IsPaused => false;

		/// <inheritdoc/>
		public bool IsStopped => !IsPlaying;

		/// <inheritdoc/>
		public VoiceState State => IsPlaying ? VoiceState.Playing : VoiceState.Stopped;

		/// <inheritdoc/>
		public float Volume
		{
			get
			{
				if (!driver.IsInitialized || soundPtr == IntPtr.Zero)
					return volume;
				return MiniAudioNative.ma_sound_get_volume((void*)soundPtr);
			}
			set
			{
				volume = Math.Clamp(value, 0f, 1f);
				if (driver.IsInitialized && soundPtr != IntPtr.Zero)
					MiniAudioNative.ma_sound_set_volume((void*)soundPtr, volume);
			}
		}

		/// <inheritdoc/>
		public float Pitch
		{
			get
			{
				if (!driver.IsInitialized || soundPtr == IntPtr.Zero)
					return pitch;
				return MiniAudioNative.ma_sound_get_pitch((void*)soundPtr);
			}
			set
			{
				pitch = Math.Max(0.01f, value);
				if (driver.IsInitialized && soundPtr != IntPtr.Zero)
					MiniAudioNative.ma_sound_set_pitch((void*)soundPtr, pitch);
			}
		}

		/// <inheritdoc/>
		public Vector3? Position
		{
			get => position;
			set
			{
				position = value;
				if (driver.IsInitialized && soundPtr != IntPtr.Zero && value.HasValue)
					MiniAudioNative.ma_sound_set_position((void*)soundPtr, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public Vector3? Velocity
		{
			get => velocity;
			set
			{
				velocity = value;
				if (driver.IsInitialized && soundPtr != IntPtr.Zero && value.HasValue)
					MiniAudioNative.ma_sound_set_velocity((void*)soundPtr, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public float ElapsedTime => 0f; // ma_sound cursor tracking is future work

		/// <inheritdoc/>
		public float TotalDuration => cachedDurationSeconds;

		/// <inheritdoc/>
		public float NormalizedTime => 0f;

		internal MiniAudioVoice(MiniAudioDriver driver, MiniAudioSource source)
		{
			this.driver = driver;
			templateSource = source;
		}

		/// <summary>
		/// Starts playback by initializing a native sound from the source buffer.
		/// </summary>
		public void Play()
		{
			if (disposed || soundPtr != IntPtr.Zero)
				return;

			if (templateSource.Buffer is MiniAudioSourceBuffer sourceBuffer
				&& !string.IsNullOrEmpty(sourceBuffer.FilePath))
			{
				PlayFromFile(sourceBuffer.FilePath);
			}
			else
			{
				tempWavPath = WriteTempPcm(templateSource.Buffer);
				if (tempWavPath == null)
					return;
				PlayFromFile(tempWavPath);
			}
		}

		private void PlayFromFile(string path)
		{
			var engPtr = driver.GetEngine().EnginePtr;
			IntPtr eng = engPtr;

			soundRegion = new byte[MA_SOUND_REGION_BYTES];
			soundPin = GCHandle.Alloc(soundRegion, GCHandleType.Pinned);
			soundPtr = soundPin.AddrOfPinnedObject();

			var pathBytes = Encoding.UTF8.GetBytes(path + '\0');
			uint flags = (1u << 2) | (1u << 3); // MA_SOUND_FLAG_DECODE | MA_SOUND_FLAG_ASYNC

			MiniAudioNative.MaResult result;
			fixed (byte* pName = pathBytes)
			{
				result = MiniAudioNative.ma_sound_init_from_file(
					(void*)eng,
					pName,
					flags,
					null,
					null,
					(void*)soundPtr);
			}

			if (result != MiniAudioNative.MaResult.Success)
			{
				soundPin.Free();
				soundPin = default;
				soundRegion = null;
				soundPtr = IntPtr.Zero;
				return;
			}

			CacheDuration();

			MiniAudioNative.ma_sound_start((void*)soundPtr);
		}

		private void CacheDuration()
		{
			// ma_sound_get_length_in_pcm_frames returns ma_int64.
			long frames = MiniAudioNative.ma_sound_get_length_in_pcm_frames((void*)soundPtr);
			if (frames > 0)
				cachedDurationSeconds = frames / 44100f;
		}

		private static string WriteTempPcm(IBuffer buffer)
		{
			try
			{
				var samples = buffer.Samples;
				if (samples == null || samples.Count == 0)
					return null;

				var format = buffer.Format;
				int sampleRate = format.SampleRate > 0 ? format.SampleRate : 44100;
				int channels = format.Channels > 0 ? format.Channels : 2;

				var tmp = System.IO.Path.Combine(
					System.IO.Path.GetTempPath(),
					$"hb_audio_{Guid.NewGuid():N}.wav");

				using (var fs = new System.IO.FileStream(tmp, System.IO.FileMode.Create, System.IO.FileAccess.Write))
				using (var bw = new System.IO.BinaryWriter(fs))
				{
					int blockAlign = channels * 2;
					int dataSize = samples.Count * 2;

					bw.Write(0x46464952); // RIFF
					bw.Write(36 + dataSize);
					bw.Write(0x57415645); // WAVE
					bw.Write(0x20746d66); // fmt
					bw.Write(16);
					bw.Write((short)1);   // PCM
					bw.Write((short)channels);
					bw.Write(sampleRate);
					bw.Write(sampleRate * blockAlign);
					bw.Write((short)blockAlign);
					bw.Write((short)16);  // 16-bit PCM
					bw.Write(0x61746164); // data
					bw.Write(dataSize);

					for (int i = 0; i < samples.Count; i++)
					{
						float v = Math.Clamp(samples[i], -1f, 1f);
						bw.Write((short)(v * 32767));
					}
				}
				return tmp;
			}
			catch
			{
				return null;
			}
		}

		/// <inheritdoc/>
		public void Pause()
		{
			if (!driver.IsInitialized || soundPtr == IntPtr.Zero) return;
			MiniAudioNative.ma_sound_stop((void*)soundPtr);
		}

		/// <inheritdoc/>
		public void Resume()
		{
			if (!driver.IsInitialized || soundPtr == IntPtr.Zero) return;
			MiniAudioNative.ma_sound_start((void*)soundPtr);
		}

		/// <inheritdoc/>
		public void Stop()
		{
			if (!driver.IsInitialized || soundPtr == IntPtr.Zero) return;
			MiniAudioNative.ma_sound_stop((void*)soundPtr);
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds) => Stop();

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			// ma_sound_seek_to_pcm_frame in a later pass.
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			disposed = true;

			if (soundPtr != IntPtr.Zero)
			{
				if (driver.IsInitialized)
					MiniAudioNative.ma_sound_uninit((void*)soundPtr);

				soundPin.Free();
				soundPin = default;
				soundRegion = null;
				soundPtr = IntPtr.Zero;
			}

			if (!string.IsNullOrEmpty(tempWavPath))
			{
				try { System.IO.File.Delete(tempWavPath); } catch { }
				tempWavPath = null;
			}
		}

		internal void SetPlaybackMode(PlaybackMode mode) =>
			SetLooping(mode == PlaybackMode.Loop);

		internal void SetLooping(bool looping)
		{
			if (!driver.IsInitialized || soundPtr == IntPtr.Zero) return;
			MiniAudioNative.ma_sound_set_looping((void*)soundPtr, looping);
		}

		/// <summary>
		/// The native ma_sound pointer for this voice, or <see cref="IntPtr.Zero"/>
		/// when the voice has not been started. Exposed internally so the
		/// spatial audio backend can route additional miniaudio spatial setters
		/// (attenuation model, rolloff, cone, doppler) through the same sound.
		/// </summary>
		internal IntPtr SoundPtr => soundPtr;
	}
}
