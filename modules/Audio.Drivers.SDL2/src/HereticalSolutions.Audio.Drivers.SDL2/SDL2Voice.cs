using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SDL2
{
	/// <summary>
	/// SDL2 voice. Pushes PCM chunks into the SDL device's audio queue.
	/// Playing &lt;-&gt; queue drained. Pause/Resume gate feed.
	/// </summary>
	public class SDL2Voice : IVoice
	{
		private const int CHUNK_FRAMES = 2048;          // match AudioSpec.Samples
		private const float QUEUED_TARGET_SECONDS = 0.25f;

		private readonly SDL2Driver driver;
		private readonly SDL2Source templateSource;

		private int byteCursor = 0;
		private bool playing = false;

		private float volume = 1f;
		private float pitch = 1f;
		private Vector3? position = null;
		private Vector3? velocity = null;

		private bool disposed = false;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying => playing;

		/// <inheritdoc/>
		public bool IsPaused => !playing && byteCursor > 0;

		/// <inheritdoc/>
		public bool IsStopped => !playing;

		/// <inheritdoc/>
		public VoiceState State => IsPlaying ? VoiceState.Playing : VoiceState.Stopped;

		/// <inheritdoc/>
		public float Volume
		{
			get => volume;
			set => volume = Math.Clamp(value, 0f, 1f);
		}

		/// <inheritdoc/>
		public float Pitch
		{
			get => pitch;
			set => pitch = Math.Max(0.01f, value);
		}

		/// <inheritdoc/>
		public Vector3? Position
		{
			get => position;
			set => position = value;
		}

		/// <inheritdoc/>
		public Vector3? Velocity
		{
			get => velocity;
			set => velocity = value;
		}

		/// <inheritdoc/>
		public float ElapsedTime
		{
			get
			{
				var buffer = templateSource.Buffer as SDL2Buffer;
				if (buffer == null) return 0f;
				int bytesPerFrame = Math.Max(1, buffer.Format.BitDepth / 8) * Math.Max(1, buffer.Format.Channels);
				if (bytesPerFrame <= 0) return 0f;
				return byteCursor / (float)(buffer.Format.SampleRate * bytesPerFrame);
			}
		}

		/// <inheritdoc/>
		public float TotalDuration => (float)(templateSource.Buffer?.Duration.TotalSeconds ?? 0.0);

		/// <inheritdoc/>
		public float NormalizedTime
		{
			get
			{
				var total = TotalDuration;
				if (total <= 0f) return 0f;
				return Math.Clamp(ElapsedTime / total, 0f, 1f);
			}
		}

		internal SDL2Voice(SDL2Driver driver, SDL2Source source)
		{
			this.driver = driver;
			templateSource = source;

			// Push enough to get audible immediately; the per-frame Update () drives the rest.
		}

		/// <summary>Starts playback.</summary>
		public void Play()
		{
			if (disposed) return;
			playing = true;
		}

		/// <inheritdoc/>
		public void Pause()
		{
			playing = false;
		}

		/// <inheritdoc/>
		public void Resume()
		{
			playing = true;
		}

		/// <inheritdoc/>
		public void Stop()
		{
			playing = false;
			byteCursor = 0;

			// Drain the device queue of anything we pushed (approximate stop).
			// SDL_QueueAudio is device-global; clearing flushes everything in flight,
			// so calling Stop mid-frame may cause a pop. That's the documented SDL2 caveat.
			var sdl = driver.GetSdl();
			uint devId = driver.GetDeviceId();
			if (sdl != null && devId != 0)
				sdl.ClearQueuedAudio(devId);
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds) => Stop();

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			var buffer = templateSource.Buffer as SDL2Buffer;
			if (buffer == null) return;
			int bytesPerFrame = Math.Max(1, buffer.Format.BitDepth / 8) * Math.Max(1, buffer.Format.Channels);
			if (bytesPerFrame <= 0) return;

			int frames = (int)(seconds * buffer.Format.SampleRate);
			int target = frames * bytesPerFrame;

			byteCursor = Math.Clamp(target, 0, buffer.Data.Length - (buffer.Data.Length % bytesPerFrame));
		}

		/// <summary>
		/// Called by the driver's Update — pushes PCM chunks until the queue has enough,
		/// based on the driver's GlobalVolume.
		/// </summary>
		internal void PushAudioData()
		{
			if (!playing || disposed) return;
			var sdl = driver.GetSdl();
			if (sdl == null) return;

			unsafe
			{
				uint devId = driver.GetDeviceId();
				if (devId == 0) return;

				var buffer = templateSource.Buffer as SDL2Buffer;
				if (buffer == null || buffer.Data == null) return;

				// How many bytes SDL currently has queued?
				uint queued = sdl.GetQueuedAudioSize(devId);
				float queueSeconds = queued / (float)(buffer.Format.SampleRate * (buffer.Format.BitDepth / 8) * buffer.Format.Channels);
				if (queueSeconds >= QUEUED_TARGET_SECONDS)
					return;

				int bytesPerFrame = Math.Max(1, buffer.Format.BitDepth / 8) * buffer.Format.Channels;
				int chunkBytes = CHUNK_FRAMES * bytesPerFrame;
				int remaining = buffer.Data.Length - byteCursor;
				if (remaining <= 0)
				{
					playing = false;
					return;
				}

				int pushLen = Math.Min(chunkBytes, remaining);
				pushLen -= pushLen % bytesPerFrame;   // align to full frames

				if (pushLen <= 0)
				{
					playing = false;
					return;
				}

				if (buffer.Format.BitDepth == 32 && buffer.Format.Channels > 0)
				{
					// float32 PCM data
					fixed (byte* p = buffer.Data)
					{
						// Apply gain scaling per frame
						int frames = pushLen / bytesPerFrame;
						int offset = byteCursor;
						float gain = volume * driver.GlobalVolume;

						if (gain == 1f)
						{
							sdl.QueueAudio(devId, p + offset, (uint)pushLen);
						}
						else
						{
							// Scale into a temp buffer (float32)
							var tmp = new byte[pushLen];
							fixed (byte* p2 = tmp)
							{
								float* srcF = (float*)(p + offset);
								float* dstF = (float*)p2;
								for (int i = 0; i < frames * buffer.Format.Channels; i++)
								{
									dstF[i] = Math.Clamp(srcF[i] * gain, -1f, 1f);
								}
								sdl.QueueAudio(devId, p2, (uint)pushLen);
							}
						}

						byteCursor += pushLen;
					}
				}
				else
				{
					// 16-bit PCM
					fixed (byte* p = buffer.Data)
					{
						if (volume * driver.GlobalVolume == 1f)
						{
							sdl.QueueAudio(devId, p + byteCursor, (uint)pushLen);
						}
						else
						{
							var tmp = new byte[pushLen];
							fixed (byte* p2 = tmp)
							{
								short* srcS = (short*)(p + byteCursor);
								short* dstS = (short*)p2;
								int samples16 = pushLen / 2;
								float gain = Math.Clamp(volume * driver.GlobalVolume, 0f, 1f);
								for (int i = 0; i < samples16; i++)
								{
									dstS[i] = (short)Math.Clamp(srcS[i] * gain, short.MinValue, short.MaxValue);
								}
								sdl.QueueAudio(devId, p2, (uint)pushLen);
							}
						}
						byteCursor += pushLen;
					}
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose() => disposed = true;
	}
}
