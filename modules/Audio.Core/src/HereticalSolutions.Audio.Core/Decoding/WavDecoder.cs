using System;
using System.IO;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Decodes PCM RIFF/WAV audio files (16/24/32-bit integer PCM).
	/// </summary>
	public class WavDecoder : IDecoder
	{
		/// <inheritdoc/>
		public bool CanDecode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath)) return false;
			if (!string.Equals(Path.GetExtension(filePath), ".wav", StringComparison.OrdinalIgnoreCase)) return false;
			if (!File.Exists(filePath)) return false;

			try
			{
				using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
				using (var br = new BinaryReader(fs))
				{
					if (br.ReadUInt32() != 0x46464952) return false; // "RIFF"
					br.ReadUInt32(); // riff size
					if (br.ReadUInt32() != 0x57415645) return false; // "WAVE"

					// Walk chunks until fmt + data are both validated.
					bool fmtOk = false;
					bool dataOk = false;

					while (fs.Position + 8 <= fs.Length)
					{
						uint chunkId = br.ReadUInt32();
						uint chunkSize = br.ReadUInt32();
						long dataStart = fs.Position;

						if (chunkId == 0x20746d66) // "fmt "
						{
							if (chunkSize < 16) return false;
							ushort audioFormat = br.ReadUInt16();
							ushort channels = br.ReadUInt16();
							uint sampleRate = br.ReadUInt32();
							br.ReadUInt32(); // byte rate
							br.ReadUInt16(); // block align
							ushort bits = br.ReadUInt16();

							// integer PCM only (format 1); reject float/extensible here
							if (audioFormat != 1) return false;
							if (channels == 0 || sampleRate == 0) return false;
							if (bits != 16 && bits != 24 && bits != 32) return false;
							fmtOk = true;
						}
						else if (chunkId == 0x61746164) // "data"
						{
							dataOk = chunkSize > 0;
						}

						// Move to next chunk (word-aligned)
						fs.Position = dataStart + chunkSize + (chunkSize & 1);

						if (fmtOk && dataOk) return true;
					}

					return fmtOk && dataOk;
				}
			}
			catch
			{
				return false;
			}
		}

		/// <inheritdoc/>
		public IBufferContent Decode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath))
				throw new ArgumentNullException(nameof(filePath));
			if (!File.Exists(filePath))
				throw new AudioException(AudioErrorCode.BufferLoadFailed, $"WAV file not found: {filePath}");

			using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
			using (var br = new BinaryReader(fs))
			{
				if (br.ReadUInt32() != 0x46464952)
					throw new AudioException(AudioErrorCode.CodecNotSupported, $"Not a RIFF file: {filePath}");
				br.ReadUInt32(); // riff size
				if (br.ReadUInt32() != 0x57415645)
					throw new AudioException(AudioErrorCode.CodecNotSupported, $"Not a WAVE file: {filePath}");

				ushort channels = 0;
				uint sampleRate = 0;
				ushort bitsPerSample = 0;
				bool fmtFound = false;

				uint dataChunkSize = 0;
				long dataChunkStart = -1;

				while (fs.Position + 8 <= fs.Length)
				{
					uint chunkId = br.ReadUInt32();
					uint chunkSize = br.ReadUInt32();
					long chunkDataStart = fs.Position;

					if (chunkId == 0x20746d66) // "fmt "
					{
						ushort audioFormat = br.ReadUInt16();
						channels = br.ReadUInt16();
						sampleRate = br.ReadUInt32();
						br.ReadUInt32(); // byte rate
						br.ReadUInt16(); // block align
						bitsPerSample = br.ReadUInt16();

						if (audioFormat != 1)
							throw new AudioException(AudioErrorCode.CodecNotSupported, $"Not integer PCM WAV: {filePath}");
						fmtFound = true;
					}
					else if (chunkId == 0x61746164) // "data"
					{
						dataChunkSize = chunkSize;
						dataChunkStart = chunkDataStart;
					}

					fs.Position = chunkDataStart + chunkSize + (chunkSize & 1);
				}

				if (!fmtFound)
					throw new AudioException(AudioErrorCode.CodecNotSupported, $"WAV has no fmt chunk: {filePath}");
				if (dataChunkStart < 0 || dataChunkSize == 0)
					throw new AudioException(AudioErrorCode.BufferLoadFailed, $"WAV has no data chunk: {filePath}");

				fs.Position = dataChunkStart;

				int bytesPerSample = bitsPerSample / 8;
				int blockAlign = bytesPerSample * channels;
				int frameCount = (int)(dataChunkSize / blockAlign);

				// Interleaved: frameCount * channels samples.
				float[] samples = new float[frameCount * channels];

				byte[] buffer = new byte[bytesPerSample];
				for (int frame = 0; frame < frameCount; frame++)
				{
					for (int channel = 0; channel < channels; channel++)
					{
						int read = fs.Read(buffer, 0, bytesPerSample);
						if (read < bytesPerSample)
							throw new AudioException(AudioErrorCode.BufferLoadFailed, $"Truncated WAV data: {filePath}");

						int idx = frame * channels + channel;
						switch (bitsPerSample)
						{
							case 16:
								samples[idx] = BitConverter.ToInt16(buffer, 0) / 32768.0f;
								break;

							case 24:
								{
									int sample24 = (buffer[2] << 16) | (buffer[1] << 8) | buffer[0];
									if ((buffer[2] & 0x80) != 0)
										sample24 |= unchecked((int)0xFF000000);
									samples[idx] = sample24 / 8388608.0f;
								}
								break;

							case 32:
								samples[idx] = BitConverter.ToInt32(buffer, 0) / 2147483648.0f;
								break;

							default:
								throw new AudioException(AudioErrorCode.CodecNotSupported, $"Unsupported bit depth: {bitsPerSample}");
						}
					}
				}

				return new PcmBufferContent(
					samples,
					new BufferFormat
					{
						SampleRate = (int)sampleRate,
						Channels = channels,
						BitDepth = bitsPerSample,
						DataSize = samples.Length * sizeof(float)
					},
					TimeSpan.FromSeconds(frameCount / (double)sampleRate));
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
