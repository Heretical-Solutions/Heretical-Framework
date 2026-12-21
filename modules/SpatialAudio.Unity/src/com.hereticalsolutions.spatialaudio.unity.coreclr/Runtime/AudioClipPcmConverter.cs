using System;
using HereticalSolutions.Audio;
using UnityEngine;

namespace HereticalSolutions.SpatialAudio.Unity
{
	/// <summary>
	/// Converts a Unity <see cref="AudioClip"/> to the little-endian interleaved PCM
	/// bytes and <see cref="BufferFormat"/> descriptor the spatial audio buffer
	/// contracts accept. The clip's normalized float samples are clamped to [-1, 1]
	/// and scaled to the requested integer bit depth.
	/// </summary>
	public static class AudioClipPcmConverter
	{
		/// <summary>
		/// Default bit depth for converted buffers (16-bit signed PCM).
		/// </summary>
		public const int DefaultBitDepth = 16;

		/// <summary>
		/// Converts the clip's samples to little-endian interleaved PCM and reports the
		/// matching buffer format. Supported bit depths are 16, 24, and 32.
		/// </summary>
		/// <param name="clip">The source clip. Must be loaded (not streaming-only).</param>
		/// <param name="format">The buffer format matching the produced bytes.</param>
		/// <param name="bitDepth">Signed PCM bit depth: 16 (default), 24, or 32.</param>
		/// <returns>The interleaved PCM bytes.</returns>
		public static byte[] ToInterleavedPcm(AudioClip clip, out BufferFormat format, int bitDepth = DefaultBitDepth)
		{
			if (clip == null)
				throw new ArgumentNullException(nameof(clip));

			if (bitDepth != 16 && bitDepth != 24 && bitDepth != 32)
				throw new ArgumentOutOfRangeException(nameof(bitDepth), "Bit depth must be 16, 24, or 32.");

			float[] samples = new float[clip.samples * clip.channels];
			if (!clip.GetData(samples, 0))
				throw new InvalidOperationException(
					$"AudioClip '{clip.name}' data unavailable (not loaded or streaming).");

			int bytesPerSample = bitDepth / 8;
			byte[] bytes = new byte[samples.Length * bytesPerSample];

			for (int i = 0; i < samples.Length; i++)
			{
				float clamped = Mathf.Clamp(samples[i], -1f, 1f);
				int offset = i * bytesPerSample;

				switch (bitDepth)
				{
					case 16:
						short s16 = (short)(clamped * 32767.0);
						bytes[offset] = (byte)(s16 & 0xFF);
						bytes[offset + 1] = (byte)((s16 >> 8) & 0xFF);
						break;

					case 24:
						int s24 = (int)(clamped * 8388607.0);
						bytes[offset] = (byte)(s24 & 0xFF);
						bytes[offset + 1] = (byte)((s24 >> 8) & 0xFF);
						bytes[offset + 2] = (byte)((s24 >> 16) & 0xFF);
						break;

					case 32:
						int s32 = (int)(clamped * 2147483647.0);
						bytes[offset] = (byte)(s32 & 0xFF);
						bytes[offset + 1] = (byte)((s32 >> 8) & 0xFF);
						bytes[offset + 2] = (byte)((s32 >> 16) & 0xFF);
						bytes[offset + 3] = (byte)((s32 >> 24) & 0xFF);
						break;
				}
			}

			format = new BufferFormat
			{
				SampleRate = clip.frequency,
				Channels = clip.channels,
				BitDepth = bitDepth,
				DataSize = bytes.Length,
			};

			return bytes;
		}
	}
}