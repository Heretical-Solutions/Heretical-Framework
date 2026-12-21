#if UNITY_EDITOR
using System.IO;
using UnityEditor;

namespace HereticalSolutions.ScreenRecording.Editor
{
	/// <summary>
	/// Ensures every native binary under <c>Assets/Plugins/FFmpeg/&lt;rid&gt;/</c> has the
	/// correct <see cref="PluginImporter"/> settings: enabled for the Editor on its host
	/// platform and for the matching standalone build target, disabled everywhere else.
	///
	/// Without this, freshly downloaded FFmpeg binaries are imported with Unity's default
	/// settings (Editor not enabled on Linux), so the wrapper never loads in the Editor and
	/// <c>FFmpegEnvironment.IsAvailable</c> reports false. Runs automatically on editor load;
	/// also exposed via a menu item for manual repair after the bootstrapper installs binaries.
	/// </summary>
	[InitializeOnLoad]
	public static class FFmpegPluginImporter
	{
		private const string PluginsRoot = "Assets/Plugins/FFmpeg";

		static FFmpegPluginImporter()
		{
			// Deferred so the asset database is ready.
			EditorApplication.delayCall += ConfigureAll;
		}

		[MenuItem("Tools/Heretical Solutions/Screen Recording/Configure Plugin Import Settings")]
		public static void ConfigureAllMenu()
		{
			ConfigureAll();
		}

		private static void ConfigureAll()
		{
			if (!Directory.Exists(PluginsRoot))
			{
				return;
			}

			foreach (string ridDir in Directory.GetDirectories(PluginsRoot))
			{
				string rid = Path.GetFileName(ridDir);

				if (!TryGetPlatform(rid, out BuildTarget buildTarget, out bool isWindows, out bool isLinux, out bool isOsx))
				{
					continue; // unknown rid (e.g. Licenses) — leave alone
				}

				foreach (string file in Directory.GetFiles(ridDir, "*.*", SearchOption.AllDirectories))
				{
					if (!IsNativeBinary(file, isWindows, isLinux, isOsx))
					{
						continue;
					}

					string assetPath = file.Replace('\\', '/');

					if (AssetImporter.GetAtPath(assetPath) is PluginImporter importer)
					{
						Configure(importer, buildTarget, isWindows, isLinux, isOsx);
					}
				}
			}

			// Resolve ffmpeg_wrapper name collisions: any OTHER ffmpeg_wrapper outside
			// Plugins/FFmpeg (e.g. the old NuGet package, which lacks the newer exports)
			// must not be Editor-loadable, or the loader may bind the stale one.
			DisableStaleWrapperCopies();

			// NOTE: no recursive ImportAsset here — reimporting from an [InitializeOnLoad]
			// handler causes an import/recompile loop. SaveAndReimport (called only when a
			// setting actually changed) is sufficient and safe.
			AssetDatabase.SaveAssets();
		}

		private static void DisableStaleWrapperCopies()
		{
			// Find every ffmpeg_wrapper asset in the project; keep only the ones under
			// Assets/Plugins/FFmpeg, mark the rest Editor-incompatible.
			foreach (string guid in AssetDatabase.FindAssets("libffmpeg_wrapper"))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);

				if (path.Replace('\\', '/').StartsWith(PluginsRoot + "/"))
				{
					continue; // this is the good copy
				}

				if (AssetImporter.GetAtPath(path) is PluginImporter importer &&
					importer.GetCompatibleWithEditor())
				{
					importer.SetCompatibleWithEditor(false);
					importer.SetCompatibleWithAnyPlatform(false);
					importer.SaveAndReimport();
					UnityEngine.Debug.Log($"[FFmpegPluginImporter] Disabled stale ffmpeg_wrapper copy (Editor-incompatible): {path}");
				}
			}
		}

		private static void Configure(
			PluginImporter importer, BuildTarget buildTarget, bool isWindows, bool isLinux, bool isOsx)
		{
			bool dirty = false;

			// Compatible with this platform only.
			if (importer.GetCompatibleWithAnyPlatform())
			{
				importer.SetCompatibleWithAnyPlatform(false);
				dirty = true;
			}

			// Standalone build target.
			if (!importer.GetCompatibleWithPlatform(buildTarget))
			{
				importer.SetCompatibleWithPlatform(buildTarget, true);
				dirty = true;
			}

			// Editor on the matching host OS.
			if (!importer.GetCompatibleWithEditor())
			{
				importer.SetCompatibleWithEditor(true);
				dirty = true;
			}

			string editorOs = isWindows ? "Windows" : isLinux ? "Linux" : "OSX";

			if (importer.GetEditorData("CPU") != "AnyCPU" &&
				!string.IsNullOrEmpty(importer.GetEditorData("CPU")))
			{
				// Normalize: native plugins should be AnyCPU unless arch-specific.
				importer.SetEditorData("CPU", "AnyCPU");
				dirty = true;
			}

			if (importer.GetEditorData("OS") != editorOs)
			{
				importer.SetEditorData("OS", editorOs);
				dirty = true;
			}

			// Exclude from the other standalone targets so they don't collide.
			if (!isWindows && importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64))
			{
				importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, false);
				dirty = true;
			}

			if (dirty)
			{
				importer.SaveAndReimport();
			}
		}

		private static bool TryGetPlatform(string rid, out BuildTarget target, out bool isWindows, out bool isLinux, out bool isOsx)
		{
			target = BuildTarget.NoTarget;
			isWindows = rid.StartsWith("win");
			isLinux = rid.StartsWith("linux");
			isOsx = rid.StartsWith("osx");

			if (isWindows) target = BuildTarget.StandaloneWindows64;
			else if (isLinux) target = BuildTarget.StandaloneLinux64;
			else if (isOsx) target = BuildTarget.StandaloneOSX;

			return isWindows || isLinux || isOsx;
		}

		private static bool IsNativeBinary(string path, bool isWindows, bool isLinux, bool isOsx)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();
			string name = Path.GetFileName(path).ToLowerInvariant();

			if (isWindows) return ext == ".dll";
			if (isOsx) return ext == ".dylib";
			// Linux: *.so and versioned *.so.N[.N.N]
			return ext == ".so" || name.Contains(".so.");
		}
	}
}
#endif
