using System;
using OzzC;
using UnityEditor;
using UnityEngine;
using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Unity.Editor
{
	/// <summary>
	/// Editor bootstrap for the ozz native runtime. The native
	/// <c>libozz_*_r.so</c> libraries are loaded by Unity directly via the
	/// <c>PluginImporter</c> <c>isPreloaded</c> flag on their <c>.meta</c> files
	/// (the same mechanism <c>libjoltc.so</c> uses — no managed preload
	/// needed). This bootstrap only verifies the binding resolved by logging
	/// the ozz version + SIMD implementation on editor load.
	///
	/// Note: a previous version called
	/// <c>NativeLibraryLoader.LoadLibraries</c> from here, but that spawns
	/// <c>ldd</c>/<c>uname</c> subprocesses and dependency-sorts — it is not
	/// needed when the native <c>.so</c> metas use <c>isPreloaded: 1</c>, and
	/// the subprocess calls risk blocking the editor main thread during
	/// assembly load. It has been removed.
	/// </summary>
	[InitializeOnLoad]
	internal static class OzzRuntimeBootstrap
	{
		static OzzRuntimeBootstrap()
		{
			EditorApplication.delayCall += RunOnce;
		}

		private static void RunOnce()
		{
			if (SessionState.GetBool("OzzBootstrapDone", false)) return;
			SessionState.SetBool("OzzBootstrapDone", true);
			try
			{
				LogVersion();
			}
			catch (Exception e)
			{
				Debug.LogError($"[OzzRuntimeBootstrap] version probe failed — native lib not loaded? {e}");
			}
		}

		private static void LogVersion()
		{
			string version;
			try
			{
				version = MarshalUtils.PtrToUtf8(NativeMethods.ozzc_version_string()) ?? "<null>";
			}
			catch (Exception e)
			{
				Debug.LogError($"[OzzRuntimeBootstrap] ozzc_version_string() threw: {e}");
				return;
			}
			string simd = MarshalUtils.PtrToUtf8(NativeMethods.ozzc_simd_implementation()) ?? "<null>";
			Debug.Log($"[OzzRuntimeBootstrap] ozz_c v{version} (SIMD: {simd}) loaded OK.");
		}
	}
}
