using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Steam Audio buffer — decoded float PCM, downmixed to mono for the
	/// binaural render path (phonon's BinauralEffect is mono-in / stereo-out).
	/// </summary>
	public class SteamAudioBuffer : IBuffer
	{
		private readonly SteamAudioDriver driver;
		private readonly float[] monoPcm;
		private bool disposed = false;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IAudioDriver Owner => driver;

		/// <inheritdoc/>
		public BufferFormat Format { get; }

		/// <inheritdoc/>
		public BufferState State => disposed ? BufferState.Failed : BufferState.Ready;

		/// <inheritdoc/>
		public TimeSpan Duration { get; }

		/// <inheritdoc/>
		public int DataSize { get; }

		/// <inheritdoc/>
		public bool IsStreaming => false;

		/// <inheritdoc/>
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		/// <summary>Mono float PCM at the driver's sampling rate.</summary>
		internal float[] MonoPcm => monoPcm;

		internal SteamAudioBuffer(SteamAudioDriver driver, float[] samples, BufferFormat format, string name)
		{
			this.driver = driver;
			Name = name;
			Format = format;

			monoPcm = DownmixToMono(samples, Math.Max(1, format.Channels));
			int sourceRate = format.SampleRate > 0 ? format.SampleRate : 44100;
			if (sourceRate != 44100)
				monoPcm = ResampleTo44100(monoPcm, sourceRate);

			Duration = TimeSpan.FromSeconds(monoPcm.Length / 44100.0);
			DataSize = samples?.Length * sizeof(float) ?? 0;
		}

		internal SteamAudioBuffer(SteamAudioDriver driver, byte[] audioData, BufferFormat format, string name)
			: this(driver, BytesToFloat(audioData, format), format, name)
		{
		}

		private static float[] BytesToFloat(byte[] data, BufferFormat format)
		{
			if (data == null || data.Length == 0) return Array.Empty<float>();
			int bps = format.BitDepth / 8;
			if (bps <= 0) bps = 2;
			int count = data.Length / bps;
			var outArr = new float[count];
			switch (format.BitDepth)
			{
				case 16:
					for (int i = 0; i < count; i++) outArr[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
					break;
				case 32:
					// Assume IEEE float32
					Buffer.BlockCopy(data, 0, outArr, 0, Math.Min(data.Length, count * 4));
					break;
				case 8:
					for (int i = 0; i < count; i++) outArr[i] = (data[i] - 128) / 128f;
					break;
				default:
					for (int i = 0; i < count && (i * 2 + 1) < data.Length; i++)
						outArr[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
					break;
			}
			return outArr;
		}

		private static float[] DownmixToMono(float[] samples, int channels)
		{
			if (samples == null || samples.Length == 0) return Array.Empty<float>();
			if (channels <= 1) return samples;

			int frames = samples.Length / channels;
			var mono = new float[frames];
			for (int i = 0; i < frames; i++)
			{
				float sum = 0f;
				for (int c = 0; c < channels; c++)
					sum += samples[i * channels + c];
				mono[i] = sum / channels;
			}
			return mono;
		}

		// Naive linear resample — good enough for the binaural path (phonon is
		// rate-flexible per AudioSettings; we keep the pipeline at 44.1k).
		private static float[] ResampleTo44100(float[] samples, int sourceRate)
		{
			if (sourceRate <= 0 || sourceRate == 44100) return samples;
			double ratio = 44100.0 / sourceRate;
			int outLen = (int)(samples.Length * ratio);
			var outArr = new float[outLen];
			for (int i = 0; i < outLen; i++)
			{
				double srcPos = i / ratio;
				int idx = (int)srcPos;
				double frac = srcPos - idx;
				float a = idx < samples.Length ? samples[idx] : 0f;
				float b = idx + 1 < samples.Length ? samples[idx + 1] : a;
				outArr[i] = (float)(a + (b - a) * frac);
			}
			return outArr;
		}

		/// <inheritdoc/>
		public void Dispose() => disposed = true;
	}
}
