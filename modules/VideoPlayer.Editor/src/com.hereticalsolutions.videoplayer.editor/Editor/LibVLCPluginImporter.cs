using System.IO;

using UnityEditor;

namespace HereticalSolutions.VideoPlayer.Editor
{
	/// <summary>
	/// Applies correct <see cref="PluginImporter"/> platform settings to LibVLC
	/// native binaries under <c>Assets/Plugins/libvlc/&lt;rid&gt;/</c>: each rid
	/// folder is enabled for its own OS (editor + standalone) and excluded from
	/// the others. Runs on import and after a bootstrapper install.
	/// </summary>
	public static class LibVLCPluginImporter
	{
		private const string PluginsLibVLCAssetPath = "Assets/Plugins/libvlc";

		/// <summary>
		/// Applies platform settings to every libvlc binary currently under the
		/// plugins folder. Safe to call repeatedly (idempotent).
		/// </summary>
		public static void ConfigureAll()
		{
			ConfigureRid("win-x64", BuildTarget.StandaloneWindows64, os: "Windows");
			ConfigureRid("osx-x64", BuildTarget.StandaloneOSX, os: "OSX");
			ConfigureRid("osx-arm64", BuildTarget.StandaloneOSX, os: "OSX");
			ConfigureRid("linux-x64", BuildTarget.StandaloneLinux64, os: "Linux");
		}

		private static void ConfigureRid(string rid, BuildTarget buildTarget, string os)
		{
			string ridPath = Path.Combine(PluginsLibVLCAssetPath, rid);

			if (!Directory.Exists(ridPath))
				return;

			foreach (string fullPath in Directory.GetFiles(ridPath, "*", SearchOption.AllDirectories))
			{
				if (!IsNativeLibrary(fullPath))
					continue;

				string assetPath = fullPath.Replace('\\', '/');

				if (!(AssetImporter.GetAtPath(assetPath) is PluginImporter importer))
					continue;

				importer.SetCompatibleWithAnyPlatform(false);

				// Exclude from all OSes, then enable only the target one.
				importer.SetExcludeFromAnyPlatform(buildTarget, false);

				importer.SetCompatibleWithPlatform(buildTarget, true);

				importer.SetPlatformData(buildTarget, "CPU", os == "OSX" ? "AnyCPU" : "x86_64");

				importer.SaveAndReimport();
			}
		}

		private static bool IsNativeLibrary(string path)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();

			return ext == ".dll"
				|| ext == ".dylib"
				|| ext == ".so"
				|| path.Contains(".so."); // versioned .so.5 / .so.9
		}
	}
}
