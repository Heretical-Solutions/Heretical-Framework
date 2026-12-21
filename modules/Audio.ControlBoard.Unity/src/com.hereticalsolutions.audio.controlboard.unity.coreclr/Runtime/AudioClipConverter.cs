using System;
using UnityEngine;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Unity AudioClip → driver IBuffer conversion (PCM16 bytes).
	/// </summary>
	public static class AudioClipConverter
	{
		/// <summary>
		/// Extracts interleaved PCM16 from a Unity AudioClip and creates a driver buffer.
		/// </summary>
		public static IBuffer ToDriverBuffer(IAudioDriver driver, AudioClip clip, string name = null)
		{
			if (clip == null) throw new ArgumentNullException(nameof(clip));

			float[] samples = new float[clip.samples * clip.channels];
			if (!clip.GetData(samples, 0))
				throw new InvalidOperationException($"AudioClip '{clip.name}' data unavailable (not loaded / streaming clip)");

			byte[] bytes = new byte[samples.Length * 2];
			for (int i = 0; i < samples.Length; i++)
			{
				float v = Mathf.Clamp(samples[i], -1f, 1f);
				short s = (short)(v * 32767f);
				bytes[i * 2] = (byte)(s & 0xFF);
				bytes[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
			}

			var format = new BufferFormat
			{
				SampleRate = clip.frequency,
				Channels = clip.channels,
				BitDepth = 16,
				DataSize = bytes.Length
			};

			return driver.CreateBuffer(bytes, format, name ?? clip.name);
		}
	}
}
