using System;
using System.Collections.Generic;
using HereticalSolutions.Audio.Core;
using Silk.NET.OpenAL;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// OpenAL buffer. Internally converts f32 PCM to 16-bit PCM and uploads
	/// to the AL as Mono16 / Stereo16. (AL 1.1 native formats; float32
	/// via AL_EXT_float32 intentionally avoided to stay maximally portable
	/// across OpenAL-Soft's backend chain.)
	/// </summary>
	public class OpenALSoftBuffer : IBuffer
	{
		private readonly OpenALSoftDriver driver;
		private readonly uint alBufferId;
		private readonly TimeSpan duration;
		private readonly int dataSize;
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
		public TimeSpan Duration => duration;

		/// <inheritdoc/>
		public int DataSize => dataSize;

		/// <inheritdoc/>
		public bool IsStreaming => false; // streaming voices come via queueing; future work

		/// <inheritdoc/>
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		internal uint BufferId => alBufferId;

		internal OpenALSoftBuffer(OpenALSoftDriver driver, byte[] audioData, BufferFormat format, string name)
		{
			this.driver = driver;
			Name = name;
			Format = format;
			dataSize = audioData?.Length ?? 0;

			short[] pcm16 = ConvertBytesToPcm16(audioData, format);
			alBufferId = Upload(pcm16, format);

			duration = ComputeDuration(format, audioData?.Length ?? 0);
		}

		internal OpenALSoftBuffer(OpenALSoftDriver driver, float[] samples, BufferFormat format, string name)
		{
			this.driver = driver;
			Name = name;
			Format = format;

			short[] pcm16 = ConvertFloatToPcm16(samples);
			dataSize = samples?.Length * sizeof(float) ?? 0;
			alBufferId = Upload(pcm16, format);

			duration = ComputeDuration(format, samples?.Length ?? 0, fromInterleavedSamples: true);
		}

		private unsafe uint Upload(short[] pcm16, BufferFormat format)
		{
			var al = driver.GetAl();
			if (al == null)
				throw new InvalidOperationException("OpenAL API not available");

			uint id;
			var buffers = al.GenBuffers(1);
			id = buffers[0];

			fixed (short* ptr = pcm16)
			{
				al.BufferData(
					id,
					format.Channels == 1 ? Silk.NET.OpenAL.BufferFormat.Mono16 : Silk.NET.OpenAL.BufferFormat.Stereo16,
					ptr,
					pcm16.Length * sizeof(short),
					format.SampleRate);
			}

			return id;
		}

		private static TimeSpan ComputeDuration(BufferFormat fmt, int dataSize, bool fromInterleavedSamples = false)
		{
			if (fmt.SampleRate <= 0 || fmt.Channels <= 0)
				return TimeSpan.Zero;

			double frames;
			if (fromInterleavedSamples)
			{
				frames = dataSize / (double)fmt.Channels;
			}
			else
			{
				int bytesPerFrame = (fmt.BitDepth / 8) * fmt.Channels;
				if (bytesPerFrame <= 0) return TimeSpan.Zero;
				frames = dataSize / (double)bytesPerFrame;
			}
			return TimeSpan.FromSeconds(frames / fmt.SampleRate);
		}

		// PCM16 conversion helpers
		internal static short[] ConvertFloatToPcm16(float[] samples)
		{
			if (samples == null) return new short[0];
			var outArr = new short[samples.Length];
			for (int i = 0; i < samples.Length; i++)
			{
				float v = samples[i];
				if (v > 1f) v = 1f;
				if (v < -1f) v = -1f;
				outArr[i] = (short)Math.Round(v * 32767.0f);
			}
			return outArr;
		}

		internal static short[] ConvertBytesToPcm16(byte[] data, BufferFormat format)
		{
			if (data == null) return new short[0];

			int srcBytesPerSample = format.BitDepth / 8;
			if (srcBytesPerSample <= 0) return new short[0];

			int sampleCount = data.Length / srcBytesPerSample;
			var outArr = new short[sampleCount];

			switch (format.BitDepth)
			{
				case 8:
					for (int i = 0; i < sampleCount; i++)
						outArr[i] = (short)((data[i] - 128) << 8); // 8-bit unsigned -> 16-bit signed
					break;

				case 16:
					for (int i = 0; i < sampleCount; i++)
						outArr[i] = BitConverter.ToInt16(data, i * 2);
					break;

				case 24:
					for (int i = 0; i < sampleCount; i++)
					{
						int b = i * 3;
						int v = (data[b + 2] << 16) | (data[b + 1] << 8) | data[b];
						if ((data[b + 2] & 0x80) != 0) v |= unchecked((int)0xFF000000);
						outArr[i] = (short)(v >> 8); // drop 8 LSBs
					}
					break;

				case 32:
					for (int i = 0; i < sampleCount; i++)
					{
						int v = BitConverter.ToInt32(data, i * 4);
						outArr[i] = (short)(v >> 16); // drop 16 LSBs
					}
					break;

				default:
					throw new Audio.Core.AudioException(
						Audio.Core.AudioErrorCode.CodecNotSupported,
						$"Unsupported bit depth for PCM16 conversion: {format.BitDepth}");
			}

			return outArr;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;

			var al = driver.GetAl();
			if (al != null && alBufferId != 0)
			{
				uint[] ids = { alBufferId };
				al.DeleteBuffers(ids);
			}
		}
	}
}
