using System;
using System.Collections.Generic;
using System.IO;
using NLayer;
using NVorbis;
using Silk.NET.OpenAL;

namespace HereticalSolutions.MusicPlayer.Audio
{
	/// <summary>
	/// Handles decoding various audio formats into PCM data for OpenAL.
	/// </summary>
	public static class AudioDecoder
	{
		/// <summary>
		/// Decodes a WAV file into PCM data.
		/// </summary>
		/// <param name="filePath">Path to the WAV file.</param>
		/// <returns>Audio format info containing PCM data and format.</returns>
		public static AudioFormatInfo DecodeWavFile(
			string filePath)
		{
			try
			{
				using FileStream fs =
					new FileStream(
						filePath,
						FileMode.Open,
						FileAccess.Read);

				using BinaryReader reader =
					new BinaryReader(fs);

				// Parse WAV header
				// "RIFF" chunk descriptor
				string chunkId = new string(reader.ReadChars(4));

				if (chunkId != "RIFF")
				{
					throw new Exception(
						"Invalid WAV file - RIFF header not found");
				}

				// Skip file size
				reader.ReadInt32();

				// "WAVE" format
				string format = new string(reader.ReadChars(4));

				if (format != "WAVE")
				{
					throw new Exception(
						"Invalid WAV file - WAVE format not found");
				}

				// "fmt " sub-chunk
				string subChunk1Id = new string(reader.ReadChars(4));

				if (subChunk1Id != "fmt ")
				{
					throw new Exception(
						"Invalid WAV file - fmt chunk not found");
				}

				// Skip sub-chunk size
				int subChunk1Size = reader.ReadInt32();

				// Audio format (1 = PCM)
				short audioFormat = reader.ReadInt16();

				if (audioFormat != 1)
				{
					throw new Exception(
						"Only PCM WAV files are supported");
				}

				// Read format info
				short numChannels = reader.ReadInt16();

				int sampleRate = reader.ReadInt32();

				// Skip byte rate and block align
				reader.ReadInt32(); // byteRate

				reader.ReadInt16(); // blockAlign

				short bitsPerSample = reader.ReadInt16();

				// Skip to "data" sub-chunk if we're not already there
				string subChunk2Id = new string(reader.ReadChars(4));

				while (subChunk2Id != "data"
					&& fs.Position < fs.Length)
				{
					// Skip this chunk
					int subChunk2Size = reader.ReadInt32();

					reader.ReadBytes(
						subChunk2Size);

					if (fs.Position < fs.Length - 4)
					{
						subChunk2Id = new string(reader.ReadChars(4));
					}
					else
					{
						break;
					}
				}

				if (subChunk2Id != "data")
				{
					throw new Exception(
						"Invalid WAV file - data chunk not found");
				}

				// Read data size
				int pcmDataSize = reader.ReadInt32();

				// Read PCM data
				byte[] data = reader.ReadBytes(pcmDataSize);

				// Determine OpenAL format
				BufferFormat alFormat;

				if (numChannels == 1)
				{
					alFormat = (bitsPerSample == 8)
						? BufferFormat.Mono8
						: BufferFormat.Mono16;
				}
				else
				{
					alFormat = (bitsPerSample == 8)
						? BufferFormat.Stereo8
						: BufferFormat.Stereo16;
				}

				// Return format info
				return new AudioFormatInfo
				{
					Channels = numChannels,
					BitsPerSample = bitsPerSample,
					SampleRate = sampleRate,
					Format = alFormat,
					Data = data,
				};
			}
			catch (Exception ex)
			{
				// logger.LogError(
				//    GetType(),
				//    $"Error decoding WAV file: {ex.Message}");
				throw;
			}
		}

		/// <summary>
		/// Decodes an OGG file into PCM data using NVorbis library.
		/// </summary>
		/// <param name="filePath">Path to the OGG file.</param>
		/// <returns>Audio format info containing PCM data and format.</returns>
		public static AudioFormatInfo DecodeOggFile(
			string filePath)
		{
			try
			{
				using var vorbisReader = new VorbisReader(filePath);

				// Get format information
				int channels = vorbisReader.Channels;

				int sampleRate = vorbisReader.SampleRate;

				const int bitsPerSample = 16; // NVorbis outputs 16-bit samples

				// Calculate buffer size
				int totalSamples = (int)(vorbisReader.TotalSamples * channels);

				float[] pcmBuffer = new float[totalSamples];

				// Read all samples
				int samplesRead = vorbisReader.ReadSamples(
					pcmBuffer,
					0,
					totalSamples);

				// Convert float array to 16-bit PCM
				byte[] data = new byte[samplesRead * 2]; // 16-bit = 2 bytes per sample

				for (int i = 0; i < samplesRead; i++)
				{
					// Convert float (-1.0f to 1.0f) to short (-32768 to 32767)
					short value = (short)(pcmBuffer[i] * 32767.0f);

					// Write as little-endian (low byte first)
					data[i * 2] = (byte)(value & 0xFF);

					data[(i * 2) + 1] = (byte)((value >> 8) & 0xFF);
				}

				// Determine OpenAL format
				BufferFormat alFormat = (channels == 1)
					? BufferFormat.Mono16
					: BufferFormat.Stereo16;

				// Return format info
				return new AudioFormatInfo
				{
					Channels = channels,
					BitsPerSample = bitsPerSample,
					SampleRate = sampleRate,
					Format = alFormat,
					Data = data,
				};
			}
			catch (Exception ex)
			{
				// logger.LogError(
				//    GetType(),
				//    $"Error decoding OGG file: {ex.Message}");
				throw;
			}
		}

		/// <summary>
		/// Decodes an MP3 file into PCM data using NLayer library.
		/// </summary>
		/// <param name="filePath">Path to the MP3 file.</param>
		/// <returns>Audio format info containing PCM data and format.</returns>
		public static AudioFormatInfo DecodeMp3File(
			string filePath)
		{
			try
			{
				using var mp3Stream =
					new FileStream(
						filePath,
						FileMode.Open,
						FileAccess.Read);

				using var mp3Decoder =
					new MpegFile(mp3Stream);

				// Get format information
				int channels = mp3Decoder.Channels;

				int sampleRate = mp3Decoder.SampleRate;

				const int bitsPerSample = 16; // We'll output as 16-bit PCM

				// Calculate buffer sizes for reading float samples
				int totalSamplesPerChannel = (int)(mp3Decoder.Length / (channels * sizeof(float)));

				int samplesPerFrame = 4096; // Read in chunks

				// Create buffers for reading float samples
				float[] floatSamples = new float[samplesPerFrame * channels];

				List<byte> pcmData = new List<byte>();

				int samplesRead;

				// Read and convert float samples to 16-bit PCM
				while ((samplesRead = mp3Decoder.ReadSamples(
					floatSamples,
					0,
					floatSamples.Length)) > 0)
				{
					// Convert float samples to 16-bit PCM bytes
					for (int i = 0; i < samplesRead; i++)
					{
						// Convert float (-1.0f to 1.0f) to short (-32768 to 32767)
						short value = (short)(floatSamples[i] * 32767.0f);

						// Write as little-endian (low byte first)
						pcmData.Add((byte)(value & 0xFF));

						pcmData.Add((byte)((value >> 8) & 0xFF));
					}
				}

				// Convert to byte array
				byte[] data = pcmData.ToArray();

				// Determine OpenAL format
				BufferFormat alFormat = (channels == 1)
					? BufferFormat.Mono16
					: BufferFormat.Stereo16;

				// Return format info
				return new AudioFormatInfo
				{
					Channels = channels,
					BitsPerSample = bitsPerSample,
					SampleRate = sampleRate,
					Format = alFormat,
					Data = data,
				};
			}
			catch (Exception ex)
			{
				// logger.LogError(
				//    GetType(),
				//    $"Error decoding MP3 file: {ex.Message}");
				throw;
			}
		}
	}
}
