using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;

namespace HereticalSolutions.ScreenRecording.Audio
{
	/// <summary>
	/// Captures the application's final mixed audio (game audio) via Unity's
	/// <see cref="AudioRenderer"/>, producing timestamped <see cref="IAudioBuffer"/>s
	/// on the shared <see cref="RecordingClock"/>.
	///
	/// Threading model: <see cref="AudioRenderer"/> is a main-thread, per-frame API,
	/// so this source is pumped from the main thread (<see cref="PumpMainThread"/>) by
	/// the composition layer, alongside the video capture source. Each pump renders
	/// the audio produced for the current capture frame into a pooled buffer, stamps
	/// it with the shared clock, and pushes it via <see cref="BufferReady"/>.
	///
	/// Note: <see cref="AudioRenderer"/> requires the audio engine to be running —
	/// i.e. PlayMode (or a running player). In EditMode with no audio running it
	/// produces no buffers; the source reports <see cref="IsAvailable"/> accordingly.
	/// </summary>
	public sealed class AudioRendererCaptureSource
		: IAudioSource, IMainThreadPumped
	{
		private readonly AudioBufferPool bufferPool;
		private readonly RecordingClock clock;

		private IAudioSettings settings;
		private int sampleRate;
		private int channels;

		private bool capturing;
		private bool disposed;
		private bool started;

		public bool IsAvailable
		{
			// AudioRenderer needs an active audio engine; it only produces samples
			// while playing. We can't detect "playing" here, so report availability
			// and let PumpMainThread no-op when nothing is being produced.
			get { return true; }
		}

		public bool IsCapturing
		{
			get { return capturing; }
		}

		public AudioSourceKind Kind
		{
			get { return AudioSourceKind.GameAudio; }
		}

		public event Action<IAudioBuffer> BufferReady;

		public AudioRendererCaptureSource(AudioBufferPool bufferPool, RecordingClock clock)
		{
			this.bufferPool = bufferPool ?? throw new ArgumentNullException(nameof(bufferPool));
			this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
		}

		/// <inheritdoc/>
		public ValueTask InitializeAsync(IAudioSettings settings, CancellationToken ct)
		{
			ThrowIfDisposed();

			if (settings == null)
			{
				throw new ArgumentNullException(nameof(settings));
			}

			this.settings = settings;

			// Use the requested sample rate / channels (default 48kHz stereo).
			sampleRate = settings.SampleRate > 0 ? settings.SampleRate : 48000;
			channels = settings.Channels > 0 ? settings.Channels : 2;

			return default;
		}

		/// <inheritdoc/>
		public ValueTask StartCaptureAsync(CancellationToken ct)
		{
			ThrowIfDisposed();

			if (settings == null)
			{
				throw new InvalidOperationException("Audio source not initialized.");
			}

			if (!capturing)
			{
				// AudioRenderer.Start() begins capturing the final mix. Returns false
				// if the audio engine isn't running (e.g. EditMode without play).
				started = AudioRenderer.Start();
				capturing = true;
			}

			return default;
		}

		/// <inheritdoc/>
		public ValueTask StopCaptureAsync(CancellationToken ct)
		{
			if (capturing)
			{
				if (started)
				{
					AudioRenderer.Stop();
					started = false;
				}

				capturing = false;
			}

			return default;
		}

		/// <summary>
		/// Pumps audio from the main thread: renders the current capture frame's
		/// samples into a pooled buffer, timestamps it, and pushes it. No-op unless
		/// capturing and the audio engine is producing samples.
		/// </summary>
		public void PumpMainThread()
		{
			if (!capturing || !started || disposed)
			{
				return;
			}

			// Samples available this frame (per channel).
			int available = AudioRenderer.GetSampleCountForCaptureFrame();
			if (available <= 0)
			{
				return; // nothing produced (e.g. audio engine idle / EditMode)
			}

			int frameCount = available;
			int totalSamples = frameCount * channels;

			// Render the capture frame into a temporary native buffer.
			var native = new Unity.Collections.NativeArray<float>(
				totalSamples, Unity.Collections.Allocator.Temp);

			bool ok = AudioRenderer.Render(native);

			if (!ok)
			{
				native.Dispose();
				return;
			}

			// Rent a pooled buffer, copy the rendered samples in, timestamp it.
			var buffer = bufferPool.Rent(
				totalSamples,
				sampleRate,
				channels,
				frameCount,
				clock.NowTicks,
				clock.TimeBase);

			// NativeArray<float> converts to ReadOnlySpan<float> in Unity.Collections.
			buffer.FillFrom(native.AsReadOnly().AsReadOnlySpan());
			native.Dispose();

			BufferReady?.Invoke(buffer);
		}

		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return default;
			}

			disposed = true;

			if (started)
			{
				AudioRenderer.Stop();
				started = false;
			}

			capturing = false;

			return default;
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(AudioRendererCaptureSource));
			}
		}
	}
}
