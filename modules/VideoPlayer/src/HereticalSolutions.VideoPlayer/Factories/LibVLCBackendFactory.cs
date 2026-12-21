using System.Collections.Generic;

using LibVLCSharp.Shared;

namespace HereticalSolutions.VideoPlayer.Factories
{
	/// <summary>
	/// Creates LibVLC-backed players and probes LibVLC capabilities.
	/// </summary>
	public static class LibVLCBackendFactory
	{
		/// <summary>
		/// Creates a LibVLC decode backend. Call <see cref="VideoPlayerFactory.Create"/>
		/// with it to obtain a ready player.
		/// </summary>
		/// <param name="configuration">Player configuration (validated).</param>
		/// <param name="candidateLibraryDirs">
		/// Directories that may contain libvlc binaries, in probe order. The Unity
		/// layer passes Application.dataPath-based plugin folders; a non-Unity
		/// host passes its own. Null → system/RPATH resolution only.
		/// </param>
		public static IVideoPlayerBackend CreateBackend(
			VideoPlayerConfiguration configuration = null,
			IEnumerable<string> candidateLibraryDirs = null)
		{
			return new LibVLC.LibVLCVideoPlayerBackend(
				configuration ?? VideoPlayerConfiguration.Default(),
				candidateLibraryDirs);
		}

		/// <summary>Cheap capability probe without constructing a player.</summary>
		public static IVideoPlayerCapabilities ProbeCapabilities(
			IEnumerable<string> candidateLibraryDirs = null)
		{
			return LibVLC.LibVLCCapabilities.Probe(candidateLibraryDirs);
		}
	}
}
