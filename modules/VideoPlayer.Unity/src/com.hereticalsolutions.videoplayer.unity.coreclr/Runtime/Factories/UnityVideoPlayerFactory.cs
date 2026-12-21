using System.Collections.Generic;
using System.IO;

using UnityEngine;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using HereticalSolutions.VideoPlayer.Factories;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.VideoPlayer.Unity.Factories
{
	/// <summary>
	/// Unity-side factory: the single construction point for players and
	/// adapters in Unity. Wires Unity-specific concerns the engine-free core
	/// cannot know: plugin library paths under <c>Application.dataPath</c> and
	/// the framework logger bridge (the core's <see cref="VideoPlayerConfiguration.LogSink"/>
	/// is bridged to <see cref="ILogger"/>).
	/// </summary>
	public static class UnityVideoPlayerFactory
	{
		/// <summary>Creates a LibVLC-backed player with Unity plugin paths and logging.</summary>
		public static IVideoPlayer Create(
			VideoPlayerConfiguration configuration = null,
			ILogger logger = null)
		{
			configuration ??= VideoPlayerConfiguration.Default();

			logger ??= LoggerFactoryUnity.BuildDefaultUnityLogger(typeof(UnityVideoPlayerFactory));

			configuration.LogSink = message =>
				logger.Prepare(typeof(UnityVideoPlayerFactory), ESeverity.VERBOSE).Log(message);

			var backend = LibVLCBackendFactory.CreateBackend(
				configuration,
				UnityLibraryPaths());

			return VideoPlayerFactory.Create(backend, configuration);
		}

		/// <summary>Creates a player plus its Unity texture adapter.</summary>
		public static UnityVideoPlayerAdapter CreateUnityAdapter(
			VideoPlayerConfiguration configuration = null,
			ILogger logger = null)
		{
			return new UnityVideoPlayerAdapter(Create(configuration, logger));
		}

		/// <summary>Cheap LibVLC capability probe against Unity plugin paths.</summary>
		public static IVideoPlayerCapabilities ProbeCapabilities()
		{
			return LibVLCBackendFactory.ProbeCapabilities(UnityLibraryPaths());
		}

		/// <summary>
		/// Candidate directories for LibVLC native binaries, in probe order.
		/// </summary>
		public static IEnumerable<string> UnityLibraryPaths()
		{
			yield return Path.Combine(Application.dataPath, "Plugins", "libvlc", "linux-x64");
			yield return Path.Combine(Application.dataPath, "Plugins", "libvlc", "win-x64");
			yield return Path.Combine(Application.dataPath, "Plugins", "libvlc", "osx-arm64");
			yield return Path.Combine(Application.dataPath, "Plugins", "libvlc", "osx-x64");
			yield return Path.Combine(Application.dataPath, "Plugins", "libvlc");
			yield return Path.Combine(Application.dataPath, "Plugins", "x86_64");
			yield return Path.Combine(Application.streamingAssetsPath, "libvlc");
		}
	}
}
