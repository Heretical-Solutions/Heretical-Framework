using System;
using System.IO;
using NVorbis;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Decodes OGG Vorbis audio files via NVorbis.
	/// </summary>
	public class OggDecoder : IDecoder
	{
		/// <inheritdoc/>
		public bool CanDecode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath)) return false;
			if (!string.Equals(Path.GetExtension(filePath), ".ogg", StringComparison.OrdinalIgnoreCase)) return false;
			if (!File.Exists(filePath)) return false;
			return true;
		}

		/// <inheritdoc/>
		public IBufferContent Decode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath))
				throw new ArgumentNullException(nameof(filePath));
			if (!File.Exists(filePath))
				throw new AudioException(AudioErrorCode.BufferLoadFailed, $"OGG file not found: {filePath}");

			try
			{
				using (var reader = new VorbisReader(filePath))
				{
					int sampleRate = reader.SampleRate;
					int channels = reader.Channels;
					long totalSamplesLong = reader.TotalSamples * channels;
					if (totalSamplesLong > int.MaxValue)
						throw new AudioException(AudioErrorCode.BufferLoadFailed, $"OGG too large to decode: {filePath}");

					float[] samples = new float[totalSamplesLong];
					int read = reader.ReadSamples(samples, 0, samples.Length);

					if (read < samples.Length)
						Array.Resize(ref samples, read);

					return new PcmBufferContent(
						samples,
						new BufferFormat
						{
							SampleRate = sampleRate,
							Channels = channels,
							BitDepth = 16,
							DataSize = samples.Length * sizeof(float)
						},
						reader.TotalTime);
				}
			}
			catch (AudioException)
			{
				throw;
			}
			catch (Exception ex)
			{
				throw new AudioException(
					AudioErrorCode.BufferLoadFailed,
					$"OGG decode failed for '{filePath}'",
					ex);
			}
		}

		private class PcmBufferContent : IBufferContent
		{
			public float[] Samples { get; }
			public BufferFormat Format { get; }
			public TimeSpan Duration { get; }

			public PcmBufferContent(float[] samples, BufferFormat format, TimeSpan duration)
			{
				Samples = samples;
				Format = format;
				Duration = duration;
			}
		}
	}
}
