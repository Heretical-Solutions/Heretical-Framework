using System;
using System.Collections.Generic;

using LibVLCSharp.Shared;

namespace HereticalSolutions.VideoPlayer.LibVLC
{
	/// <summary>
	/// Cheap preflight probe of LibVLC availability on this machine, without
	/// constructing a player. The probe initializes the core once and creates
	/// a throwaway LibVLC instance to verify the native libraries actually load.
	/// </summary>
	public sealed class LibVLCCapabilities
		: IVideoPlayerCapabilities
	{
		private LibVLCCapabilities(
			bool canDecode,
			string backendName,
			string unavailableReason)
		{
			CanDecode = canDecode;
			BackendName = backendName;
			UnavailableReason = unavailableReason;
		}

		public bool CanDecode { get; }

		public bool CanStreamNetwork => CanDecode; // VLC streams whenever it decodes.

		public bool HardwareDecodingAvailable => CanDecode; // VLC negotiates HW decode at runtime.

		public string BackendName { get; }

		public string UnavailableReason { get; }

		/// <summary>
		/// Probes LibVLC availability. Never throws; failure is reported via
		/// <see cref="UnavailableReason"/>.
		/// </summary>
		public static LibVLCCapabilities Probe(
			IEnumerable<string> candidateLibraryDirs = null)
		{
			try
			{
				if (!LibVLCSharpBridge.EnsureInitialized(candidateLibraryDirs))
					return new LibVLCCapabilities(false, "LibVLC", "Core initialization returned false");

				using (var probe = new LibVLCSharp.Shared.LibVLC(Array.Empty<string>()))
				{
					return new LibVLCCapabilities(
						true,
						$"LibVLC {probe.Version}",
						null);
				}
			}
			catch (Exception ex)
			{
				return new LibVLCCapabilities(
					false,
					"LibVLC",
					$"{ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}
