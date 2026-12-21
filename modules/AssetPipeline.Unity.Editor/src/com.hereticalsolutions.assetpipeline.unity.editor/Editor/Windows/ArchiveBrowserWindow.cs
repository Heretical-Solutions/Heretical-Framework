using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.AssetPipeline.Archives;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The archive browser (spec `02_` §8): opens a baked asset-pipeline archive and shows
	/// the manifest — header info, the entries table (guid, name, path, type
	/// tag, sizes, codec), the chainlink view, the dependency view, and a
	/// statistics footer.
	///
	/// <para>Read-only: the archive is mounted as a <see cref="FileArchive"/>
	/// (lazy payloads); nothing is deserialized, only the directory is
	/// inspected. The entries table renders only the visible slice so large
	/// archives (10k+ entries) stay responsive.</para>
	/// </summary>
	public sealed class ArchiveBrowserWindow : EditorWindow
	{
		private const float EntryRowHeight = 18f;

		private const int MaxEntryRowsWithoutFilter = 2000;

		private static readonly string[] TabTitles = { "Entries", "Chainlinks", "Dependencies" };

		private string archivePath = string.Empty;

		private FileArchive archive;

		private string openError;

		private int tab;

		private string entryFilter = string.Empty;

		private int entrySort; // 0 = path, 1 = name, 2 = stored size desc

		private Vector2 entriesScroll;

		private Vector2 chainlinksScroll;

		private Vector2 dependenciesScroll;

		private List<ArchiveEntry> visibleEntries = new List<ArchiveEntry>();

		private Dictionary<Guid, ArchiveEntry> entriesByGuid;

		private int selectedEntryIndex = -1;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			GetWindow<ArchiveBrowserWindow>("AssetPipeline Archive").Show();
		}

		private void OnDisable()
		{
			CloseArchive();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("AssetPipeline — Archive browser", EditorStyles.boldLabel);

			DrawOpenBar();

			if (openError != null)
			{
				EditorGUILayout.HelpBox(openError, MessageType.Error);

				return;
			}

			if (archive == null)
			{
				EditorGUILayout.HelpBox("Open a baked .ap3 archive to inspect its manifest.", MessageType.Info);

				return;
			}

			DrawHeader();

			EditorGUILayout.Space();

			tab = GUILayout.Toolbar(tab, TabTitles);

			switch (tab)
			{
				case 0: DrawEntries(); break;
				case 1: DrawChainlinks(); break;
				case 2: DrawDependencies(); break;
			}

			DrawStatistics();
		}

		// --------------------------------------------------------------
		// Open / header
		// --------------------------------------------------------------

		private void DrawOpenBar()
		{
			EditorGUILayout.BeginHorizontal();

			archivePath = EditorGUILayout.TextField("Archive path", archivePath);

			if (GUILayout.Button("Browse…", GUILayout.Width(80)))
			{
				string picked = EditorUtility.OpenFilePanel("Open asset pipeline archive", string.Empty, "ap3");

				if (!string.IsNullOrEmpty(picked))
				{
					archivePath = picked;

					OpenArchive();
				}
			}

			using (new EditorGUI.DisabledScope(archivePath.Length == 0))
			{
				if (GUILayout.Button("Open", GUILayout.Width(50)))
					OpenArchive();
			}

			using (new EditorGUI.DisabledScope(archive == null))
			{
				if (GUILayout.Button("Close", GUILayout.Width(50)))
					CloseArchive();
			}

			EditorGUILayout.EndHorizontal();
		}

		private void OpenArchive()
		{
			CloseArchive();

			try
			{
				archive = new FileArchive(ArchiveLocator.FromFile(archivePath));

				entriesByGuid = new Dictionary<Guid, ArchiveEntry>();

				IReadOnlyList<ArchiveEntry> entries = archive.Manifest.Entries;

				for (int i = 0; i < entries.Count; i++)
					entriesByGuid[entries[i].Guid] = entries[i];

				openError = null;

				RebuildVisibleEntries();
			}
			catch (Exception exception)
			{
				openError = exception.GetType().Name + ": " + exception.Message;

				Debug.LogException(exception);
			}
		}

		private void CloseArchive()
		{
			if (archive != null)
			{
				archive.Dispose();

				archive = null;
			}

			entriesByGuid = null;

			visibleEntries.Clear();

			selectedEntryIndex = -1;
		}

		private void DrawHeader()
		{
			ArchiveInfo info = archive.Info;

			EditorGUILayout.LabelField(
				info.Name
					+ "   format v" + info.FormatVersion
					+ "   " + info.EntryCount + " entries"
					+ "   baked " + info.CreatedUtc.ToString("u"),
				EditorStyles.miniLabel);

			EditorGUILayout.LabelField(
				"codec: " + info.DefaultCodecId
					+ "   block: " + info.BlockSize
					+ "   recipe hash: 0x" + info.RecipeContentHash.ToString("x16"),
				EditorStyles.miniLabel);
		}

		// --------------------------------------------------------------
		// Entries tab
		// --------------------------------------------------------------

		private void RebuildVisibleEntries()
		{
			visibleEntries.Clear();

			if (archive == null)
				return;

			string filter = entryFilter.Trim();

			IReadOnlyList<ArchiveEntry> entries = archive.Manifest.Entries;

			for (int i = 0; i < entries.Count; i++)
			{
				ArchiveEntry entry = entries[i];

				if (filter.Length > 0
					&& entry.Path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
					&& (entry.Name == null
						|| entry.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0))
				{
					continue;
				}

				visibleEntries.Add(entry);
			}

			visibleEntries.Sort(CompareEntries);
		}

		private int CompareEntries(ArchiveEntry a, ArchiveEntry b)
		{
			switch (entrySort)
			{
				case 1: return string.CompareOrdinal(a.Name, b.Name);
				case 2: return b.StoredLength.CompareTo(a.StoredLength);
				default: return string.CompareOrdinal(a.Path, b.Path);
			}
		}

		private void DrawEntries()
		{
			EditorGUI.BeginChangeCheck();

			entryFilter = EditorGUILayout.TextField("Filter (path or name)", entryFilter);

			entrySort = EditorGUILayout.Popup("Sort", entrySort, new[] { "Path", "Name", "Stored size (desc)" });

			if (EditorGUI.EndChangeCheck())
				RebuildVisibleEntries();

			int rowCount = visibleEntries.Count;

			bool capped = rowCount > MaxEntryRowsWithoutFilter;

			int displayCount = capped ? MaxEntryRowsWithoutFilter : rowCount;

			if (capped)
			{
				EditorGUILayout.HelpBox(
					"Showing the first " + MaxEntryRowsWithoutFilter + " of " + rowCount
						+ " matching entries — refine the filter.",
					MessageType.Info);
			}

			// Header row.
			EditorGUILayout.BeginHorizontal(EditorStyles.miniBoldLabel);

			GUILayout.Label("name", GUILayout.MinWidth(140));
			GUILayout.Label("path", GUILayout.MinWidth(220));
			GUILayout.Label("type tag", GUILayout.Width(90));
			GUILayout.Label("codec", GUILayout.Width(50));
			GUILayout.Label("stored", GUILayout.Width(80));
			GUILayout.Label("raw", GUILayout.Width(80));

			EditorGUILayout.EndHorizontal();

			Rect scrollRect = GUILayoutUtility.GetRect(
				GUIContent.none,
				GUIStyle.none,
				GUILayout.ExpandWidth(true),
				GUILayout.MinHeight(140),
				GUILayout.MaxHeight(320));

			float contentHeight = displayCount * EntryRowHeight;

			Rect contentRect = new Rect(0, 0, scrollRect.width - 16, Mathf.Max(contentHeight, scrollRect.height));

			entriesScroll = GUI.BeginScrollView(scrollRect, entriesScroll, contentRect);

			float columnWidth = (contentRect.width - 340) / 2f;

			int firstVisible = Mathf.Clamp((int)(entriesScroll.y / EntryRowHeight), 0, Mathf.Max(displayCount - 1, 0));

			int lastVisible = Mathf.Min(
				displayCount - 1,
				firstVisible + (int)(scrollRect.height / EntryRowHeight) + 1);

			for (int i = firstVisible; i <= lastVisible; i++)
			{
				ArchiveEntry entry = visibleEntries[i];

				Rect rowRect = new Rect(0, i * EntryRowHeight, contentRect.width, EntryRowHeight);

				if (i == selectedEntryIndex)
					EditorGUI.DrawRect(rowRect, new Color(0.3f, 0.5f, 0.8f, 0.25f));

				GUI.Label(new Rect(rowRect.x, rowRect.y, columnWidth, rowRect.height), entry.Name ?? string.Empty);

				GUI.Label(
					new Rect(rowRect.x + columnWidth, rowRect.y, columnWidth, rowRect.height),
					entry.Path ?? string.Empty,
					EditorStyles.miniLabel);

				GUI.Label(
					new Rect(rowRect.x + columnWidth * 2, rowRect.y, 90, rowRect.height),
					entry.TypeTag ?? string.Empty,
					EditorStyles.miniLabel);

				GUI.Label(
					new Rect(rowRect.x + columnWidth * 2 + 92, rowRect.y, 50, rowRect.height),
					entry.Codec.ToString(),
					EditorStyles.miniLabel);

				GUI.Label(
					new Rect(rowRect.x + columnWidth * 2 + 144, rowRect.y, 80, rowRect.height),
					FormatBytes(entry.StoredLength),
					EditorStyles.miniLabel);

				GUI.Label(
					new Rect(rowRect.x + columnWidth * 2 + 226, rowRect.y, 80, rowRect.height),
					FormatBytes(entry.RawLength),
					EditorStyles.miniLabel);

				if (Event.current.type == EventType.MouseDown
					&& rowRect.Contains(Event.current.mousePosition))
				{
					selectedEntryIndex = i;

					Event.current.Use();

					Repaint();
				}
			}

			GUI.EndScrollView();

			DrawSelectedEntry();
		}

		private void DrawSelectedEntry()
		{
			if (selectedEntryIndex < 0 || selectedEntryIndex >= visibleEntries.Count)
				return;

			ArchiveEntry entry = visibleEntries[selectedEntryIndex];

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Selected entry", EditorStyles.miniBoldLabel);

			using (new EditorGUI.IndentLevelScope())
			{
				EditorGUILayout.SelectableLabel("guid: " + entry.Guid.ToString("N"), EditorStyles.miniLabel);

				EditorGUILayout.LabelField(
					"link: " + (entry.LinkKind ?? string.Empty)
						+ "   offset: " + entry.DataOffset
						+ "   hash: 0x" + entry.ContentHash.ToString("x16"),
					EditorStyles.miniLabel);
			}
		}

		// --------------------------------------------------------------
		// Chainlinks tab
		// --------------------------------------------------------------

		private void DrawChainlinks()
		{
			IReadOnlyList<ChainlinkRecord> chainlinks = archive.Manifest.Chainlinks;

			EditorGUILayout.LabelField("Chainlinks (" + chainlinks.Count + ")", EditorStyles.miniBoldLabel);

			chainlinksScroll = EditorGUILayout.BeginScrollView(chainlinksScroll);

			for (int i = 0; i < chainlinks.Count; i++)
			{
				ChainlinkRecord chainlink = chainlinks[i];

				EditorGUILayout.LabelField(chainlink.Name, EditorStyles.boldLabel);

				using (new EditorGUI.IndentLevelScope())
				{
					for (int v = 0; v < chainlink.Variants.Length; v++)
					{
						ChainlinkVariant variant = chainlink.Variants[v];

						ArchiveEntry target;

						string targetDescription =
							entriesByGuid != null && entriesByGuid.TryGetValue(variant.Guid, out target)
								? target.Name + "   (" + target.Path + ")"
								: "<entry missing>";

						EditorGUILayout.LabelField(
							"priority " + variant.Priority,
							variant.Guid.ToString("N") + "  →  " + targetDescription);
					}
				}
			}

			EditorGUILayout.EndScrollView();
		}

		// --------------------------------------------------------------
		// Dependencies tab
		// --------------------------------------------------------------

		private void DrawDependencies()
		{
			IReadOnlyList<DependencyEdge> edges = archive.Manifest.Dependencies;

			EditorGUILayout.LabelField("Dependency edges (" + edges.Count + ")", EditorStyles.miniBoldLabel);

			dependenciesScroll = EditorGUILayout.BeginScrollView(dependenciesScroll);

			for (int i = 0; i < edges.Count; i++)
			{
				DependencyEdge edge = edges[i];

				EditorGUILayout.LabelField(ResolveEntry(edge.From), EditorStyles.boldLabel);

				using (new EditorGUI.IndentLevelScope())
				{
					for (int d = 0; d < edge.Dependencies.Length; d++)
						EditorGUILayout.LabelField("depends on", ResolveEntry(edge.Dependencies[d]));
				}
			}

			EditorGUILayout.EndScrollView();
		}

		private string ResolveEntry(Guid guid)
		{
			ArchiveEntry entry;

			if (entriesByGuid != null && entriesByGuid.TryGetValue(guid, out entry))
				return entry.Name + "   (" + entry.Path + ")";

			return "<missing " + guid.ToString("N") + ">";
		}

		// --------------------------------------------------------------
		// Statistics footer
		// --------------------------------------------------------------

		private void DrawStatistics()
		{
			IReadOnlyList<ArchiveEntry> entries = archive.Manifest.Entries;

			long totalRaw = 0;

			long totalStored = 0;

			var countByCodec = new Dictionary<ArchiveCodecId, int>();

			var countByTypeTag = new Dictionary<string, int>(StringComparer.Ordinal);

			for (int i = 0; i < entries.Count; i++)
			{
				totalRaw += entries[i].RawLength;

				totalStored += entries[i].StoredLength;

				int codecCount;

				countByCodec.TryGetValue(entries[i].Codec, out codecCount);

				countByCodec[entries[i].Codec] = codecCount + 1;

				string typeTag = entries[i].TypeTag ?? string.Empty;

				int tagCount;

				countByTypeTag.TryGetValue(typeTag, out tagCount);

				countByTypeTag[typeTag] = tagCount + 1;
			}

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Statistics", EditorStyles.boldLabel);

			float ratio = totalRaw > 0 ? (float)totalStored / totalRaw : 1f;

			EditorGUILayout.LabelField(
				entries.Count + " entries   " + archive.Manifest.Chainlinks.Count + " chainlinks   "
					+ archive.Manifest.Dependencies.Count + " dependency edges   "
					+ FormatBytes(totalRaw) + " raw → " + FormatBytes(totalStored) + " stored"
					+ " (ratio " + ratio.ToString("0.00") + ")",
				EditorStyles.miniLabel);

			var codecSummary = new System.Text.StringBuilder();

			foreach (KeyValuePair<ArchiveCodecId, int> pair in countByCodec)
			{
				if (codecSummary.Length > 0)
					codecSummary.Append("   ");

				codecSummary.Append(pair.Key).Append(": ").Append(pair.Value);
			}

			var tagSummary = new System.Text.StringBuilder();

			foreach (KeyValuePair<string, int> pair in countByTypeTag)
			{
				if (tagSummary.Length > 0)
					tagSummary.Append("   ");

				tagSummary.Append(pair.Key).Append(": ").Append(pair.Value);
			}

			EditorGUILayout.LabelField("codecs — " + codecSummary, EditorStyles.miniLabel);

			EditorGUILayout.LabelField("type tags — " + tagSummary, EditorStyles.miniLabel);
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
