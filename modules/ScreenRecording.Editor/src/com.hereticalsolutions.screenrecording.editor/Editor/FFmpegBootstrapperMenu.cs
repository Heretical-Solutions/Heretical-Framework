#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using HereticalSolutions.ScreenRecording.Encoder.FFmpeg;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.ScreenRecording.Editor
{
	/// <summary>
	/// Editor menu front-end for the FFmpeg bootstrapper and environment
	/// validator. All heavy lifting lives in the Unity-independent
	/// <see cref="FFmpegBootstrapper"/> / <see cref="FFmpegEnvironment"/>; this
	/// class only resolves Unity paths, surfaces results in the Console, and
	/// exposes menu items under "Tools > Heretical Solutions > Screen Recording > FFmpeg".
	/// </summary>
	public static class FFmpegBootstrapperMenu
	{
		private const string ManifestAssetPath =
			"Assets/Plugins/FFmpeg/ffmpeg-manifest.json";

		private const string PluginsFFmpegAssetPath =
			"Assets/Plugins/FFmpeg";

		private const string MenuRoot = "Tools/Heretical Solutions/Screen Recording/FFmpeg/";

		private static string ProjectRoot
		{
			get
			{
				// Application.dataPath is "<project>/Assets".
				return Directory.GetParent(Application.dataPath).FullName;
			}
		}

		private static string PluginsFFmpegFullPath
		{
			get { return Path.GetFullPath(Path.Combine(ProjectRoot, PluginsFFmpegAssetPath)); }
		}

		[MenuItem(MenuRoot + "Install/Repair FFmpeg (this platform)")]
		internal static void InstallCurrentPlatform()
		{
			string rid = GetCurrentRid();

			if (rid == null)
			{
				Debug.LogError("[FFmpegBootstrapper] Unsupported editor platform for FFmpeg install.");
				return;
			}

			InstallRidAsync(rid);
		}

		[MenuItem(MenuRoot + "Install FFmpeg: win-x64")]
		private static void InstallWinX64()
		{
			InstallRidAsync("win-x64");
		}

		[MenuItem(MenuRoot + "Install FFmpeg: linux-x64")]
		private static void InstallLinuxX64()
		{
			InstallRidAsync("linux-x64");
		}

		[MenuItem(MenuRoot + "Verify FFmpeg (this platform)")]
		private static void VerifyCurrentPlatform()
		{
			string rid = GetCurrentRid();

			if (rid == null)
			{
				Debug.LogError("[FFmpegBootstrapper] Unsupported editor platform for FFmpeg verify.");
				return;
			}

			FFmpegManifest manifest = LoadManifest();

			var bootstrapper = new FFmpegBootstrapper(PluginsFFmpegFullPath, m => Debug.Log("[FFmpegBootstrapper] " + m));

			FFmpegBootstrapResult result = bootstrapper.VerifyInstalled(manifest, rid);

			Report(result);
		}

		[MenuItem(MenuRoot + "Validate FFmpeg Environment (ABI + encoders)")]
		internal static void ValidateEnvironment()
		{
			try
			{
				FFmpegEnvironmentReport report = FFmpegEnvironment.Validate();

				Debug.Log("[FFmpeg] Environment OK. " + report);
			}
			catch (FFmpegEnvironmentException ex)
			{
				Debug.LogError("[FFmpeg] Environment validation failed:\n" + ex.Message);
			}
		}

		private static async void InstallRidAsync(string rid)
		{
			try
			{
				FFmpegManifest manifest = LoadManifest();

				var bootstrapper = new FFmpegBootstrapper(PluginsFFmpegFullPath, m => Debug.Log("[FFmpegBootstrapper] " + m));

				Debug.Log($"[FFmpegBootstrapper] Installing FFmpeg for {rid}… (downloading pinned bundle, may take a while)");

				FFmpegBootstrapResult result = await bootstrapper.InstallAsync(manifest, rid).ConfigureAwait(false);

				// Marshal back to the main thread for Unity API calls.
				ReportOnMainThread(result);
			}
			catch (Exception ex)
			{
				Debug.LogError("[FFmpegBootstrapper] Install failed: " + ex.Message);
			}
		}

		private static void ReportOnMainThread(FFmpegBootstrapResult result)
		{
			// EditorApplication.delayCall runs on the main thread.
			EditorApplication.delayCall += () => Report(result);
		}

		private static void Report(FFmpegBootstrapResult result)
		{
			if (result.Success)
			{
				Debug.Log($"[FFmpegBootstrapper] {result}");
			}
			else
			{
				var sb = new StringBuilder();
				sb.AppendLine($"[FFmpegBootstrapper] {result}");

				foreach (string m in result.Missing) sb.AppendLine("  missing: " + m);
				foreach (string c in result.Corrupt) sb.AppendLine("  corrupt: " + c);

				Debug.LogWarning(sb.ToString());
			}

			AssetDatabase.Refresh();
		}

		private static FFmpegManifest LoadManifest()
		{
			string full = Path.GetFullPath(Path.Combine(ProjectRoot, ManifestAssetPath));

			if (!File.Exists(full))
			{
				throw new FileNotFoundException("FFmpeg manifest not found.", full);
			}

			string json = File.ReadAllText(full);

			return JsonConvert.DeserializeObject<FFmpegManifest>(json);
		}

		private static string GetCurrentRid()
		{
#if UNITY_EDITOR_WIN
			return "win-x64";
#elif UNITY_EDITOR_LINUX
			return "linux-x64";
#elif UNITY_EDITOR_OSX
#if UNITY_EDITOR_ARM64
			return "osx-arm64";
#else
			return "osx-x64";
#endif
#else
			return null;
#endif
		}
	}
}
#endif
