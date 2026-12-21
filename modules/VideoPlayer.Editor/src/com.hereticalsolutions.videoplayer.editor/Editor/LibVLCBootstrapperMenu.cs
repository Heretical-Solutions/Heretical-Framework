using System;
using System.IO;
using System.Threading.Tasks;

using Newtonsoft.Json;

using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.VideoPlayer.Editor
{
	/// <summary>
	/// Editor menu front-end for the LibVLC bootstrapper. All heavy lifting lives
	/// in the Unity-independent <see cref="LibVLCBootstrapper"/>; this class only
	/// resolves Unity paths, loads the manifest, and surfaces results in the
	/// Console. Menu items under "Tools > Heretical Solutions > Video Player > LibVLC".
	/// </summary>
	public static class LibVLCBootstrapperMenu
	{
		private const string ManifestAssetPath =
			"Assets/Plugins/libvlc/libvlc-manifest.json";

		private const string PluginsLibVLCAssetPath =
			"Assets/Plugins/libvlc";

		private const string MenuRoot = "Tools/Heretical Solutions/Video Player/LibVLC/";

		private static string ProjectRoot =>
			Directory.GetParent(Application.dataPath).FullName;

		private static string PluginsLibVLCFullPath =>
			Path.GetFullPath(Path.Combine(ProjectRoot, PluginsLibVLCAssetPath));

		private static string ManifestFullPath =>
			Path.GetFullPath(Path.Combine(ProjectRoot, ManifestAssetPath));

		[MenuItem(MenuRoot + "Install LibVLC (this platform)", false, 0)]
		private static void InstallCurrentPlatform()
		{
			string rid = GetCurrentRid();

			if (rid == null)
			{
				Debug.LogError("[LibVLCBootstrapper] Unsupported editor platform for LibVLC install.");

				return;
			}

			_ = InstallRidAsync(rid);
		}

		[MenuItem(MenuRoot + "Install LibVLC: win-x64", false, 1)]
		private static void InstallWinX64()
		{
			_ = InstallRidAsync("win-x64");
		}

		[MenuItem(MenuRoot + "Install LibVLC: osx-x64", false, 2)]
		private static void InstallOsxX64()
		{
			_ = InstallRidAsync("osx-x64");
		}

		[MenuItem(MenuRoot + "Verify LibVLC (this platform)", false, 20)]
		private static void VerifyCurrentPlatform()
		{
			string rid = GetCurrentRid();

			if (rid == null)
			{
				Debug.LogError("[LibVLCBootstrapper] Unsupported editor platform for LibVLC verify.");

				return;
			}

			LibVLCManifest manifest = LoadManifest();

			var bootstrapper = new LibVLCBootstrapper(
				PluginsLibVLCFullPath,
				m => Debug.Log("[LibVLCBootstrapper] " + m));

			LibVLCBootstrapResult result = bootstrapper.Verify(manifest, rid);

			Report(result, rid);
		}

		private static async Task InstallRidAsync(string rid)
		{
			LibVLCManifest manifest = LoadManifest();

			var bootstrapper = new LibVLCBootstrapper(
				PluginsLibVLCFullPath,
				m => Debug.Log("[LibVLCBootstrapper] " + m));

			try
			{
				LibVLCBootstrapResult result = await bootstrapper.InstallAsync(manifest, rid);

				Report(result, rid);

				if (result.Success)
					AssetDatabase.Refresh();
			}
			catch (Exception ex)
			{
				Debug.LogError($"[LibVLCBootstrapper] Install failed: {ex.Message}");
			}
		}

		private static void Report(LibVLCBootstrapResult result, string rid)
		{
			if (result.Success)
			{
				Debug.Log(
					$"[LibVLCBootstrapper] {rid} OK — {result.Verified.Count} verified, " +
					$"{result.Installed.Count} installed.");

				foreach (var file in result.Verified)
					Debug.Log($"  [verified] {file}");

				foreach (var file in result.Installed)
					Debug.Log($"  [installed] {file}");
			}
			else
			{
				foreach (var missing in result.Missing)
					Debug.LogWarning($"[LibVLCBootstrapper] Missing: {missing}");

				foreach (var error in result.Errors)
					Debug.LogError($"[LibVLCBootstrapper] Error: {error}");
			}
		}

		private static LibVLCManifest LoadManifest()
		{
			if (!File.Exists(ManifestFullPath))
			{
				throw new FileNotFoundException(
					$"LibVLC manifest not found at '{ManifestFullPath}'.");
			}

			string json = File.ReadAllText(ManifestFullPath);

			return JsonConvert.DeserializeObject<LibVLCManifest>(json);
		}

		private static string GetCurrentRid()
		{
#if UNITY_EDITOR_WIN
			return "win-x64";
#elif UNITY_EDITOR_LINUX
			return "linux-x64";
#elif UNITY_EDITOR_OSX
			return "osx-x64";
#else
			return null;
#endif
		}
	}
}
