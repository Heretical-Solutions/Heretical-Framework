namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Cheap preflight probe: what the active backend can do on this machine,
	/// without constructing a player.
	/// </summary>
	public interface IVideoPlayerCapabilities
	{
		/// <summary>Native libraries present and loadable.</summary>
		bool CanDecode { get; }

		/// <summary>Network streaming supported.</summary>
		bool CanStreamNetwork { get; }

		/// <summary>Hardware decoding available.</summary>
		bool HardwareDecodingAvailable { get; }

		/// <summary>Backend identifier, e.g. "LibVLC 3.x".</summary>
		string BackendName { get; }

		/// <summary>Human-readable reason when <see cref="CanDecode"/> is false; null otherwise.</summary>
		string UnavailableReason { get; }
	}
}
