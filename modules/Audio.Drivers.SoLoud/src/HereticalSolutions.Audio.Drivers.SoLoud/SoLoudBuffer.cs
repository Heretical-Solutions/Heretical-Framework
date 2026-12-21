using System;
using System.Collections.Generic;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// SoLoud buffer — wraps a global::SoLoud.Wav (fully decoded) or global::SoLoud.WavStream (streaming).
	/// Format/duration probing routes through Core's DecoderFactory (Sharploud 2020.2.7
	/// has no stable format probe; the legacy engine's hardcoded 44.1k/2ch was BUG-005).
	/// </summary>
	public class SoLoudBuffer : IBuffer
	{
		private readonly SoLoudDriver driver;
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
		public bool IsStreaming { get; }

		/// <inheritdoc/>
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		internal global::SoLoud.Wav Wav { get; }
		internal global::SoLoud.WavStream Stream { get; }

		// Raw PCM path: prefer SoLoud's loadRawWave (float[]); fall back to a WAV-wrapped
		// loadMem when the native build is an older SoLoud without loadRawWave
		// (e.g., the legacy bundled soloud_x64.so, which the Unity Editor may resolve
		// in place of the fork build).
		internal SoLoudBuffer(SoLoudDriver driver, byte[] audioData, BufferFormat format, string name)
		{
			this.driver = driver;
			Name = name;
			Format = format;
			DataSize = audioData?.Length ?? 0;

			float[] samples = ConvertToFloatPcm(audioData, format);
			int rate = format.SampleRate > 0 ? format.SampleRate : 44100;
			int channels = Math.Max(1, format.Channels);

			Wav = new global::SoLoud.Wav();
			int result;
			try
			{
				result = Wav.loadRawWave(
					samples,
					(uint)samples.Length,
					rate,
					(uint)channels,
					1,  // copy
					0); // do not take ownership of managed array
			}
			catch (EntryPointNotFoundException)
			{
				// Older native build — wrap PCM in a WAV container and loadMem it.
				var wavBytes = WrapPcmAsWav(audioData, format);
				unsafe
				{
					fixed (byte* p = wavBytes)
					{
						result = Wav.loadMem((IntPtr)p, (uint)wavBytes.Length, 1, 0);
					}
				}
			}

			if (result != 0)
				throw new AudioException(AudioErrorCode.BufferLoadFailed, $"SoLoud buffer load failed for '{name}' (error {result})");

			int bytesPerFrame = Math.Max(1, format.BitDepth / 8) * Math.Max(1, format.Channels);
			Duration = format.SampleRate > 0 && bytesPerFrame > 0
				? TimeSpan.FromSeconds(DataSize / (double)(format.SampleRate * bytesPerFrame))
				: TimeSpan.Zero;
		}

		private static byte[] WrapPcmAsWav(byte[] pcm, BufferFormat format)
		{
			int channels = Math.Max(1, format.Channels);
			int sampleRate = format.SampleRate > 0 ? format.SampleRate : 44100;
			int bits = format.BitDepth > 0 ? format.BitDepth : 16;
			int blockAlign = channels * (bits / 8);
			int byteRate = sampleRate * blockAlign;

			using var ms = new System.IO.MemoryStream();
			using var bw = new System.IO.BinaryWriter(ms);
			bw.Write(0x46464952);                       // "RIFF"
			bw.Write(36 + pcm.Length);
			bw.Write(0x57415645);                       // "WAVE"
			bw.Write(0x20746D66);                       // "fmt "
			bw.Write(16);
			bw.Write((short)1);                         // PCM
			bw.Write((short)channels);
			bw.Write(sampleRate);
			bw.Write(byteRate);
			bw.Write((short)blockAlign);
			bw.Write((short)bits);
			bw.Write(0x61746164);                       // "data"
			bw.Write(pcm.Length);
			bw.Write(pcm);
			bw.Flush();
			return ms.ToArray();
		}

		private static float[] ConvertToFloatPcm(byte[] data, BufferFormat format)
		{
			if (data == null || data.Length == 0) return Array.Empty<float>();

			int bytesPerSample = format.BitDepth / 8;
			if (bytesPerSample <= 0) bytesPerSample = 2;

			int sampleCount = data.Length / bytesPerSample;
			var outArr = new float[sampleCount];

			switch (format.BitDepth)
			{
				case 8:
					for (int i = 0; i < sampleCount; i++)
						outArr[i] = (data[i] - 128) / 128f;
					break;

				case 16:
					for (int i = 0; i < sampleCount; i++)
						outArr[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
					break;

				case 24:
					for (int i = 0; i < sampleCount; i++)
					{
						int b = i * 3;
						int v = (data[b + 2] << 16) | (data[b + 1] << 8) | data[b];
						if ((data[b + 2] & 0x80) != 0) v |= unchecked((int)0xFF000000);
						outArr[i] = v / 8388608f;
					}
					break;

				case 32:
					for (int i = 0; i < sampleCount; i++)
						outArr[i] = BitConverter.ToInt32(data, i * 4) / 2147483648f;
					break;

				default:
					// Unknown bit depth — treat as 16-bit
					for (int i = 0; i < sampleCount && (i * 2 + 1) < data.Length; i++)
						outArr[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
					break;
			}

			return outArr;
		}

		// ── File path: SoLoud decodes containers; format/duration probed via Core. ──

		private SoLoudBuffer(SoLoudDriver driver, string filePath, string name, bool streaming)
		{
			this.driver = driver;
			Name = name;
			IsStreaming = streaming;

			var probed = ProbeFormat(filePath);

			if (streaming)
			{
				Stream = new global::SoLoud.WavStream();
				int result = Stream.load(filePath);
				if (result != 0)
					throw new AudioException(AudioErrorCode.BufferLoadFailed, $"SoLoud WavStream.load failed for '{filePath}' (error {result})");
			}
			else
			{
				Wav = new global::SoLoud.Wav();
				int result = Wav.load(filePath);
				if (result != 0)
					throw new AudioException(AudioErrorCode.BufferLoadFailed, $"SoLoud Wav.load failed for '{filePath}' (error {result})");
			}

			Format = probed.format;
			Duration = probed.duration;
			DataSize = probed.dataSize;
		}

		private static (BufferFormat format, TimeSpan duration, int dataSize) ProbeFormat(string filePath)
		{
			if (Core.DecoderFactory.CanDecode(filePath))
			{
				var content = Core.DecoderFactory.Decode(filePath);
				return (content.Format, content.Duration, content.Format.DataSize);
			}

			// Container Core doesn't decode (e.g., FLAC): mark format as unknown-but-playable.
			return (new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 0 }, TimeSpan.Zero, 0);
		}

		internal static SoLoudBuffer FromFile(SoLoudDriver driver, string filePath, string name)
			=> new SoLoudBuffer(driver, filePath, name, streaming: false);

		internal static SoLoudBuffer FromFileStreaming(SoLoudDriver driver, string filePath, string name)
			=> new SoLoudBuffer(driver, filePath, name, streaming: true);

		/// <inheritdoc/>
		public void Dispose()
		{
			disposed = true;

			// Sharploud's Wav/WavStream have no Dispose and their finalizers P/Invoke
			// Wav_destroy / WavStream_destroy. If the native library is already gone
			// (or the finalizer thread can't resolve it), the process crashes.
			// Destroy explicitly via the C API using the internal handle, then suppress
			// the finalizer so it never fires.
			DestroyNative(Wav, "Wav_destroy");
			DestroyNative(Stream, "WavStream_destroy");
		}

		private static void DestroyNative(global::SoLoud.SoloudObject obj, string entryPoint)
		{
			if (obj == null) return;

			var field = typeof(global::SoLoud.SoloudObject).GetField(
				"objhandle",
				System.Reflection.BindingFlags.NonPublic |
				System.Reflection.BindingFlags.Instance);

			var handle = field?.GetValue(obj) is IntPtr h ? h : IntPtr.Zero;

			if (handle != IntPtr.Zero)
			{
				try
				{
					switch (entryPoint)
					{
						case "Wav_destroy":
							SoLoudNativeBindings.Wav_destroy(handle);
							break;
						case "WavStream_destroy":
							SoLoudNativeBindings.WavStream_destroy(handle);
							break;
					}
				}
				catch (DllNotFoundException) { /* lib already gone */ }
				catch (EntryPointNotFoundException) { /* old lib variant */ }
			}

			try { GC.SuppressFinalize(obj); } catch { }
		}
	}
}
