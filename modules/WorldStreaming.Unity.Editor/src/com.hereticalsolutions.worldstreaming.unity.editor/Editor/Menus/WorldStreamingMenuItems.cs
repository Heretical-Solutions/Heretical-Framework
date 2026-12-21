using UnityEngine;

using UnityEditor;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// The "Heretical/World Streaming" menu group (spec §6).
	/// </summary>
	public static class WorldStreamingMenuItems
	{
		/// <summary>Opens the world slicer window.</summary>
		[MenuItem("Heretical/World Streaming/Slice World…")]
		public static void OpenSlicerWindow()
		{
			WorldSlicerWindow.Open();
		}

		/// <summary>Opens the manifest baker window.</summary>
		[MenuItem("Heretical/World Streaming/Bake Manifest…")]
		public static void OpenManifestBakerWindow()
		{
			ManifestBakerWindow.Open();
		}

		/// <summary>Opens the HLOD proxy baker window.</summary>
		[MenuItem("Heretical/World Streaming/Bake HLOD Proxies…")]
		public static void OpenProxyBakerWindow()
		{
			HlodProxyBakerWindow.Open();
		}

		/// <summary>Opens the streaming debugger window.</summary>
		[MenuItem("Heretical/World Streaming/Streaming Debugger")]
		public static void OpenDebuggerWindow()
		{
			StreamingDebuggerWindow.Open();
		}

		/// <summary>
		/// Scans the open scene for renderers uncovered by any cell
		/// (spec §6 MissingContentAuditor).
		/// </summary>
		[MenuItem("Heretical/World Streaming/Audit Missing Content")]
		public static void RunMissingContentAudit()
		{
			var settings = new WorldSliceSettings();

			var renderers = WorldSlicer.CollectRenderers(
				UnityEngine.SceneManagement.SceneManager.GetActiveScene(),
				includeInactive: true);

			MissingContentReport report = MissingContentAuditor.Audit(
				renderers,
				settings,
				wideAssetFactor: 2f);

			if (report.IsClean)
			{
				Debug.Log(
					$"[WorldStreaming] Missing-content audit CLEAN — {report.RenderersScanned} renderers scanned, every one covered");
			}
			else
			{
				var builder = new System.Text.StringBuilder();

				builder.AppendLine(
					$"[WorldStreaming] Missing-content audit: {report.UnassignedRenderers.Count}/{report.RenderersScanned} renderers uncovered by any cell:");

				for (int i = 0; i < report.UnassignedRenderers.Count; i++)
					builder.AppendLine($"  {GetPath(report.UnassignedRenderers[i])}");

				Debug.LogWarning(builder.ToString());

				// Ping the offenders for quick navigation.
				Selection.objects = report.UnassignedRenderers.ToArray();
			}

			for (int i = 0; i < report.WideAssetHints.Count; i++)
				Debug.LogWarning(
					$"[WorldStreaming] Wide-asset hint: {report.WideAssetHints[i]}");

			if (!report.IsClean || report.WideAssetHints.Count > 0)
			{
				EditorUtility.DisplayDialog(
					"World Streaming — Missing Content",
					report.IsClean
						? $"All {report.RenderersScanned} renderers covered.\n{report.WideAssetHints.Count} wide-asset hints (see console)."
						: $"{report.UnassignedRenderers.Count} of {report.RenderersScanned} renderers are uncovered (see console).\n{report.WideAssetHints.Count} wide-asset hints.",
					"OK");
			}
		}

		private static string GetPath(Renderer renderer)
		{
			if (renderer == null)
				return "<null>";

			var builder = new System.Text.StringBuilder(renderer.name);

			Transform current = renderer.transform.parent;

			while (current != null)
			{
				builder.Insert(0, current.name + "/");

				current = current.parent;
			}

			return builder.ToString();
		}
	}
}
