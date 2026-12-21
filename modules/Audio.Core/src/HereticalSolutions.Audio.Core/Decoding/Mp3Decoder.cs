using System;
using System.Collections.Generic;
using System.IO;
using NLayer;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Decodes MP3 audio files via NLayer.
	/// </summary>
	public class Mp3Decoder : IDecoder
	{
		/// <inheritdoc/>
		public bool CanDecode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath)) return false;
			if (!string.Equals(Path.GetExtension(filePath), ".mp3", StringComparison.OrdinalIgnoreCase)) return false;
			if (!File.Exists(filePath)) return false;
			return true;
		}

		/// <inheritdoc/>
		public IBufferContent Decode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath))
				throw new ArgumentNullException(nameof(filePath));
			if (!File.Exists(filePath))
				throw new AudioException(AudioErrorCode.BufferLoadFailed, $"MP3 file not found: {filePath}");

			try
			{
				using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
				using (var mp3 = new MpegFile(stream))
				{
					int channels = mp3.Channels;
					int sampleRate = mp3.SampleRate;

					long totalEstimated = mp3.Length / sizeof(float); // Length is in bytes of float PCM
					var samples = new List<float>((int)Math.Min(totalEstimated, int.MaxValue));

					float[] chunk = new float[4096];
					int read;
					while ((read = mp3.ReadSamples(chunk, 0, chunk.Length)) > 0)
					{
						for (int i = 0; i < read; i++)
							samples.Add(chunk[i]);
					}

					var arr = samples.ToArray();
					int frameCount = channels > 0 ? arr.Length / channels : 0;

					return new PcmBufferContent(
						arr,
						new BufferFormat
						{
							SampleRate = sampleRate,
							Channels = channels,
							BitDepth = 16,
							DataSize = arr.Length * sizeof(float)
						},
						TimeSpan.FromSeconds(frameCount / (double)sampleRate));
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
					$"MP3 decode failed for '{filePath}'",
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
