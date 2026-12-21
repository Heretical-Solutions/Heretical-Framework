using System;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Ambisonic buffer interface.
	/// </summary>
	public interface IAmbisonicBuffer : IBuffer
	{
		/// <summary>Ambisonic order (First / Second / Third).</summary>
		AmbisonicOrder Order { get; }
	}

	/// <summary>
	/// Ambisonic order.
	/// </summary>
	public enum AmbisonicOrder
	{
		/// <summary>First-order Ambisonics (4 channels B-format).</summary>
		First,

		/// <summary>Second-order Ambisonics (9 channels).</summary>
		Second,

		/// <summary>Third-order Ambisonics (16 channels).</summary>
		Third
	}

	/// <summary>
	/// Capture stream for loopback / microphone input.
	/// </summary>
	public interface ICaptureStream : IDisposable
	{
		/// <summary>Bytes captured so far.</summary>
		long BytesCaptured { get; }

		/// <summary>True if stream is active.</summary>
		bool IsCapturing { get; }

		/// <summary>Starts capture.</summary>
		void Start();

		/// <summary>Stops capture.</summary>
		void Stop();

		/// <summary>Reads captured samples into destination.</summary>
		int ReadSamples(float[] destination);

		/// <summary>Seek to position in capture buffer.</summary>
		void Seek(long position);
	}

	/// <summary>
	/// Channel configuration info.
	/// </summary>
	public struct ChannelConfiguration
	{
		/// <summary>Channel count.</summary>
		public int Channels;

		/// <summary>Channel layout (e.g., "Stereo", "5.1", "7.1").</summary>
		public string Layout;

		/// <summary>Sample rate for the configuration.</summary>
		public int SampleRate;
	}

	/// <summary>
	/// Event arguments for device change events.
	/// </summary>
	public class AudioDevicesChangedEventArgs : EventArgs
	{
		/// <summary>Current device snapshot.</summary>
		public AudioDeviceInfo[] Devices { get; }

		/// <summary>Creates the event args.</summary>
		public AudioDevicesChangedEventArgs(AudioDeviceInfo[] devices)
		{
			Devices = devices;
		}
	}
}
