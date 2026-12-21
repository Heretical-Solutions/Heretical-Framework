using System;
using System.Collections.Generic;
using System.IO;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The tracker browser (spec `02_` §8): tracker roots discovered under
	/// <c>Assets/</c>, an explicit scan button (the tracker is
	/// scan-on-demand — no live watching), the drained change list
	/// (Created/Updated/Moved/Renamed/Deleted), and a per-file metadata
	/// inspector (guid, content hash, VFS coordinates, locked flag).
	///
	/// <para>A thin client over <see cref="AssetTracker"/>: the window never
	/// walks or classifies itself — scanning is
	/// <see cref="AssetTracker.Scan"/>, the change list is the tracker's
	/// drained <see cref="AssetChangeEventQueue"/>, file candidacy comes from
	/// <see cref="TrackedFileEnumerator"/>.</para>
	/// </summary>
	public sealed class AssetTrackerWindow : EditorWindow
	{
		private const int MaxChangeLogEntries = 500;

		private EditorPipelineHost host;

		private List<string> roots = new List<string>();

		private int selectedRootIndex = -1;

		private readonly List<AssetChangeEvent> changeLog = new List<AssetChangeEvent>();

		private List<string> selectedRootFiles = new List<string>();

		private int selectedFileIndex = -1;

		private string fileFilter = string.Empty;

		private Vector2 rootsScroll;

		private Vector2 changesScroll;

		private Vector2 filesScroll;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			GetWindow<AssetTrackerWindow>("AssetPipeline Tracker").Show();
		}

		private void OnEnable()
		{
			host = EditorAuditRunner.Host;

			host.Tracker.Events.OnEvent += OnTrackerEvent;

			RefreshRoots();
		}

		private void OnDisable()
		{
			if (host != null)
				host.Tracker.Events.OnEvent -= OnTrackerEvent;
		}

		private void OnTrackerEvent(AssetChangeEvent changeEvent)
		{
			changeLog.Add(changeEvent);

			if (changeLog.Count > MaxChangeLogEntries)
				changeLog.RemoveRange(0, changeLog.Count - MaxChangeLogEntries);

			Repaint();
		}

		private void RefreshRoots()
		{
			roots = host.DiscoverAndRegisterRoots();

			if (selectedRootIndex >= roots.Count)
				selectedRootIndex = -1;

			RefreshFiles();
		}

		private void RefreshFiles()
		{
			selectedRootFiles.Clear();

			selectedFileIndex = -1;

			if (selectedRootIndex < 0 || selectedRootIndex >= roots.Count)
				return;

			TrackerRoot root;

			if (!host.Tracker.TryRegisterTrackerRoot(roots[selectedRootIndex], out root))
				return;

			selectedRootFiles = TrackedFileEnumerator.EnumerateSourceFiles(root.Path, root.Rules);
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("AssetPipeline — Tracker browser", EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Re-discover roots", GUILayout.Width(130)))
				RefreshRoots();

			if (GUILayout.Button("Scan now", GUILayout.Width(80)))
			{
				host.Tracker.Scan();

				host.Tracker.Events.Drain();

				RefreshFiles();
			}

			if (GUILayout.Button("Clear change log", GUILayout.Width(110)))
				changeLog.Clear();

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space();

			// ---- roots + files (left) / metadata inspector (right) ----

			EditorGUILayout.BeginHorizontal();

			EditorGUILayout.BeginVertical(GUILayout.MinWidth(320));

			DrawRoots();

			EditorGUILayout.Space();

			DrawFiles();

			EditorGUILayout.EndVertical();

			DrawMetadataInspector();

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space();

			DrawChangeLog();
		}

		// --------------------------------------------------------------
		// Sections
		// --------------------------------------------------------------

		private void DrawRoots()
		{
			EditorGUILayout.LabelField("Tracker roots (" + roots.Count + ")", EditorStyles.boldLabel);

			rootsScroll = EditorGUILayout.BeginScrollView(rootsScroll, GUILayout.MaxHeight(160));

			for (int i = 0; i < roots.Count; i++)
			{
				TrackerRoot root;

				bool registered = host.Tracker.TryRegisterTrackerRoot(roots[i], out root);

				string label = ToProjectRelative(roots[i]);

				string status = registered
					? "vfs: " + root.Config.VfsPath + "   tracked: " + root.Metadata.Count
						+ (root.Config.AutoTrack ? "   auto-track" : "   manual")
					: "(not registered)";

				bool isSelected = i == selectedRootIndex;

				if (isSelected)
				{
					EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
				}
				else
				{
					EditorGUILayout.BeginHorizontal();
				}

				if (GUILayout.Button(label + "   [" + status + "]", EditorStyles.label))
				{
					selectedRootIndex = i;

					RefreshFiles();
				}

				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.EndScrollView();
		}

		private void DrawFiles()
		{
			EditorGUILayout.LabelField(
				"Files (" + selectedRootFiles.Count + ")",
				EditorStyles.boldLabel);

			fileFilter = EditorGUILayout.TextField("Filter", fileFilter);

			filesScroll = EditorGUILayout.BeginScrollView(filesScroll, GUILayout.MinHeight(160));

			string filter = fileFilter.Trim();

			for (int i = 0; i < selectedRootFiles.Count; i++)
			{
				string file = selectedRootFiles[i];

				if (filter.Length > 0
					&& file.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}

				bool tracked = host.Tracker.GetMetadata(file) != null;

				string label = (tracked ? "● " : "○ ") + GetRootRelativePath(file);

				GUIStyle style = i == selectedFileIndex
					? EditorStyles.boldLabel
					: EditorStyles.label;

				if (GUILayout.Button(label, style))
					selectedFileIndex = i;
			}

			EditorGUILayout.EndScrollView();
		}

		private void DrawMetadataInspector()
		{
			EditorGUILayout.BeginVertical(GUILayout.MinWidth(340));

			EditorGUILayout.LabelField("Metadata", EditorStyles.boldLabel);

			if (selectedFileIndex < 0 || selectedFileIndex >= selectedRootFiles.Count)
			{
				EditorGUILayout.HelpBox("Select a file to inspect its tracking metadata.", MessageType.Info);

				EditorGUILayout.EndVertical();

				return;
			}

			string file = selectedRootFiles[selectedFileIndex];

			EditorGUILayout.LabelField("File", ToProjectRelative(file), EditorStyles.wordWrappedLabel);

			AssetMetadata metadata = host.Tracker.GetMetadata(file);

			if (metadata == null)
			{
				EditorGUILayout.HelpBox(
					"Untracked — no .assetmeta sibling. Run the untracked-content auditor for the full list.",
					MessageType.Warning);
			}
			else
			{
				DrawSelectable("Guid", metadata.Guid.ToString("N"));
				DrawSelectable("Content hash (SHA-256)", metadata.ContentHash);
				DrawSelectable("VFS path", metadata.VfsPath);
				DrawSelectable("Path inside VFS", metadata.PathInsideVFS);
				EditorGUILayout.Toggle("VFS path locked (author-pinned)", metadata.IsVfsPathLocked);
			}

			try
			{
				var info = new FileInfo(file);

				if (info.Exists)
				{
					EditorGUILayout.LabelField("File size", FormatBytes(info.Length));

					EditorGUILayout.LabelField("Last write (UTC)", info.LastWriteTimeUtc.ToString("u"));
				}
			}
			catch (IOException)
			{
			}

			EditorGUILayout.EndVertical();
		}

		private void DrawChangeLog()
		{
			EditorGUILayout.LabelField(
				"Changes since last scans (" + changeLog.Count + ")",
				EditorStyles.boldLabel);

			changesScroll = EditorGUILayout.BeginScrollView(changesScroll, GUILayout.MinHeight(120));

			// Newest on top.
			for (int i = changeLog.Count - 1; i >= 0; i--)
			{
				AssetChangeEvent changeEvent = changeLog[i];

				string text = changeEvent.Kind.ToString().ToUpperInvariant()
					+ "  " + ToProjectRelative(changeEvent.FilePath);

				if (changeEvent.OldFilePath != null)
					text += "  (from " + ToProjectRelative(changeEvent.OldFilePath) + ")";

				Color previous = GUI.color;

				GUI.color = ColorFor(changeEvent.Kind);

				EditorGUILayout.LabelField(text, EditorStyles.miniLabel);

				GUI.color = previous;
			}

			EditorGUILayout.EndScrollView();
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private static void DrawSelectable(string label, string value)
		{
			EditorGUILayout.BeginHorizontal();

			EditorGUILayout.PrefixLabel(label);

			EditorGUILayout.SelectableLabel(value ?? string.Empty, EditorStyles.miniLabel);

			EditorGUILayout.EndHorizontal();
		}

		private static Color ColorFor(AssetChangeKind kind)
		{
			switch (kind)
			{
				case AssetChangeKind.Created: return new Color(0.55f, 0.85f, 0.55f);
				case AssetChangeKind.Updated: return new Color(0.95f, 0.85f, 0.45f);
				case AssetChangeKind.Moved: return new Color(0.60f, 0.75f, 0.95f);
				case AssetChangeKind.Renamed: return new Color(0.60f, 0.75f, 0.95f);
				case AssetChangeKind.Deleted: return new Color(0.90f, 0.55f, 0.55f);
				default: return Color.white;
			}
		}

		private string GetRootRelativePath(string file)
		{
			if (selectedRootIndex >= 0 && selectedRootIndex < roots.Count)
			{
				string root = roots[selectedRootIndex];

				if (file.Length > root.Length
					&& file.StartsWith(root, StringComparison.OrdinalIgnoreCase)
					&& file[root.Length] == '/')
				{
					return file.Substring(root.Length + 1);
				}
			}

			return ToProjectRelative(file);
		}

		private string ToProjectRelative(string absolutePath)
		{
			string normalized = absolutePath.Replace('\\', '/');

			string root = host.ProjectRootPath;

			if (normalized.Length > root.Length
				&& normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase)
				&& normalized[root.Length] == '/')
			{
				return normalized.Substring(root.Length + 1);
			}

			return normalized;
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 1024)
				return bytes + " B";

			if (bytes < 1024L * 1024)
				return (bytes / 1024.0).ToString("0.0") + " KiB";

			return (bytes / (1024.0 * 1024.0)).ToString("0.00") + " MiB";
		}
	}
}
