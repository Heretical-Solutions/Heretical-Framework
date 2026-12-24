using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer.Unity.Editor
{
	/// <summary>
	/// Plain-IMGUI editor window for Networking.FileTransfer (spec §10).
	///
	/// Renders exclusively immutable <see cref="TransferSnapshot"/>s — no live
	/// job objects cross the API, which removes the legacy window's UI-thread
	/// enumeration race by construction (stage-9 notes).
	///
	/// Marshalled events (R7): the core publishes snapshots on thread-pool
	/// threads; this window forwards them through a
	/// <see cref="MainThreadDispatcher"/> pumped from
	/// <see cref="EditorApplication.update"/> before touching any IMGUI state.
	///
	/// Lifetime (R10): the client is composed in <see cref="OnEnable"/> and
	/// disposed in <see cref="OnDisable"/>. Domain reloads (play mode, script
	/// compilation) fire OnDisable; <see cref="ITransferClient.Dispose"/>
	/// cancels jobs and flushes checkpoints, so resume-after-reload is exactly
	/// the checkpoint path (persisted-downloads section below).
	///
	/// MANUAL TEST MATRIX (stage 9 exit criteria — run with any static-file
	/// HTTP server, e.g. the Tests assembly's LoopbackServer harness or a local
	/// `python3 -m http.server`):
	///  - KnownSize: server returns Content-Length + accepts ranges (default
	///    static server). Verify: grid fills, byte-identical file, Completed.
	///  - RangeDiscovery: server returns 206 without a total. Verify: grid
	///    grows at the frontier, progress flips from indeterminate to a ratio
	///    at EOF, file byte-identical.
	///  - Stream: server ignores Range (plain 200 to ranged requests).
	///    Verify: mid-download switch happens exactly once, marquee-style
	///    indeterminate bar, no .ftxmeta left behind, file byte-identical.
	///  - Pause/resume: pause at ~50%, resume. Verify: no re-download of
	///    written chunks, speed recovers, file byte-identical.
	///  - Cancel: cancel mid-flight with and without "keep partial" semantics.
	///    Verify: partial file / checkpoint deleted (or kept) accordingly.
	///  - Resume after editor restart: start a large download, close the window
	///    (or trigger a domain reload), reopen, use the persisted-downloads
	///    section → Resume. Verify: only missing chunks re-download.
	///  - Mid-download 200 switch: configure a server mode that stops honoring
	///    ranges mid-transfer. Verify: single in-place restart as Stream.
	///  - Settings: change chunk size / channels / checksum type in the foldout,
	///    Apply &amp; Save, close + reopen the window. Verify: values persisted
	///    (PlayerPrefs round-trip).
	/// </summary>
	public sealed class FileTransferEditorWindow : EditorWindow
	{
		private const int MaxChunkCells = 512;

		private const int DispatcherPumpBudget = 256;

		private TransferClient client;

		private MainThreadDispatcher dispatcher;

		private SnapshotMarshallingForwarder forwarder;

		private readonly Dictionary<string, TransferSnapshot> snapshotsByJobId =
			new Dictionary<string, TransferSnapshot>(StringComparer.Ordinal);

		private readonly List<TransferSnapshot> orderedSnapshots =
			new List<TransferSnapshot>();

		private readonly List<PersistedTransferDescriptor> persisted =
			new List<PersistedTransferDescriptor>();

		private string url = string.Empty;

		private string destinationPath = string.Empty;

		private string message = string.Empty;

		private bool settingsFoldout;

		private bool persistedFoldout = true;

		private FileTransferSettings workingSettings;

		private Vector2 scroll;

		[MenuItem("Tools/Heretical Solutions/Core/Networking/File Transfer")]
		public static void ShowWindow()
		{
			var window = GetWindow<FileTransferEditorWindow>();

			window.titleContent = new GUIContent("File Transfer");

			window.minSize = new Vector2(560f, 420f);

			window.Show();
		}

		private void OnEnable()
		{
			dispatcher = new MainThreadDispatcher();

			client = FileTransferUnityComposition.CreateClient(
				persistSettings: true);

			forwarder = new SnapshotMarshallingForwarder(client, dispatcher);

			forwarder.SnapshotDispatched += OnSnapshotOnMainThread;

			workingSettings = FileTransferUnityComposition.LoadSettings();

			if (string.IsNullOrEmpty(destinationPath))
			{
				destinationPath = Path.Combine(
					Application.persistentDataPath,
					"Downloads");
			}

			EditorApplication.update += OnEditorUpdate;
		}

		private void OnDisable()
		{
			EditorApplication.update -= OnEditorUpdate;

			forwarder?.Dispose();
			forwarder = null;

			// R10: cancel jobs + flush checkpoints before the domain goes down.
			client?.Dispose();
			client = null;

			dispatcher?.Dispose();
			dispatcher = null;

			snapshotsByJobId.Clear();
			orderedSnapshots.Clear();
		}

		private void OnEditorUpdate()
		{
			if (dispatcher == null)
				return;

			int pumped = dispatcher.Pump(DispatcherPumpBudget);

			if (pumped > 0)
				Repaint();
		}

		private void OnSnapshotOnMainThread(TransferSnapshot snapshot)
		{
			bool isNew = !snapshotsByJobId.ContainsKey(snapshot.JobId);

			snapshotsByJobId[snapshot.JobId] = snapshot;

			if (isNew)
				RebuildOrderedSnapshots();
			else
				UpdateOrderedSnapshot(snapshot);
		}

		private void RebuildOrderedSnapshots()
		{
			orderedSnapshots.Clear();
			orderedSnapshots.AddRange(snapshotsByJobId.Values);
		}

		private void UpdateOrderedSnapshot(TransferSnapshot snapshot)
		{
			for (int i = 0; i < orderedSnapshots.Count; i++)
			{
				if (orderedSnapshots[i].JobId == snapshot.JobId)
				{
					orderedSnapshots[i] = snapshot;

					return;
				}
			}

			orderedSnapshots.Add(snapshot);
		}

		private void OnGUI()
		{
			if (client == null)
			{
				EditorGUILayout.HelpBox(
					"Transfer client is not composed (window is disabled).",
					MessageType.Info);

				return;
			}

			scroll = EditorGUILayout.BeginScrollView(scroll);

			DrawInputSection();

			EditorGUILayout.Space();

			DrawSettingsFoldout();

			EditorGUILayout.Space();

			DrawJobList();

			EditorGUILayout.Space();

			DrawPersistedSection();

			EditorGUILayout.EndScrollView();
		}

		// ----------------------------------------------------------
		// Sections
		// ----------------------------------------------------------

		private void DrawInputSection()
		{
			EditorGUILayout.LabelField("New download", EditorStyles.boldLabel);

			using (new EditorGUILayout.HorizontalScope())
			{
				url = EditorGUILayout.TextField("URL", url);

				if (GUILayout.Button("Clear", GUILayout.Width(50f)))
					url = string.Empty;
			}

			using (new EditorGUILayout.HorizontalScope())
			{
				destinationPath = EditorGUILayout.TextField(
					"Destination", destinationPath);

				if (GUILayout.Button("Browse…", GUILayout.Width(70f)))
					BrowseDestination();
			}

			using (new EditorGUI.DisabledGroupScope(string.IsNullOrEmpty(url)))
			{
				if (GUILayout.Button("Start download"))
					StartDownload();
			}

			if (!string.IsNullOrEmpty(message))
				EditorGUILayout.HelpBox(message, MessageType.None);
		}

		private void BrowseDestination()
		{
			string fileName = "download.bin";

			try
			{
				if (!string.IsNullOrEmpty(url))
					fileName = Path.GetFileName(new Uri(url).LocalPath);

				if (string.IsNullOrEmpty(fileName))
					fileName = "download.bin";
			}
			catch (UriFormatException)
			{
			}

			string picked = EditorUtility.SaveFilePanel(
				"Download destination",
				string.IsNullOrEmpty(destinationPath)
					? Application.persistentDataPath
					: destinationPath,
				fileName,
				string.Empty);

			if (!string.IsNullOrEmpty(picked))
				destinationPath = picked;
		}

		private void DrawSettingsFoldout()
		{
			settingsFoldout = EditorGUILayout.Foldout(
				settingsFoldout, "Settings (client-wide, PlayerPrefs-persisted)");

			if (!settingsFoldout || workingSettings == null)
				return;

			bool anyActive = HasActiveJobs();

			using (new EditorGUI.IndentLevelScope())
			{
				float chunkMb = Mathf.Max(
					0.25f,
					workingSettings.ChunkSizeBytes / (1024f * 1024f));

				float editedMb = EditorGUILayout.FloatField(
					"Chunk size (MB)", chunkMb);

				if (!Mathf.Approximately(editedMb, chunkMb))
				{
					workingSettings.ChunkSizeBytes = Mathf.Max(
						64 * 1024,
						(int)(editedMb * 1024f * 1024f));
				}

				workingSettings.MaxChannels = Mathf.Max(
					1,
					EditorGUILayout.IntField(
						"Max channels / job", workingSettings.MaxChannels));

				workingSettings.IoBufferSize = Mathf.Max(
					16 * 1024,
					EditorGUILayout.IntField(
						"IO buffer (bytes)", workingSettings.IoBufferSize));

				workingSettings.MaxChunkRetries = Mathf.Max(
					0,
					EditorGUILayout.IntField(
						"Chunk retries", workingSettings.MaxChunkRetries));

				workingSettings.ConnectTimeoutMs = Mathf.Max(
						1000,
						EditorGUILayout.IntField(
							"Connect timeout (ms)",
							workingSettings.ConnectTimeoutMs));

				// D6: SHA256 default; MD5 selectable for legacy servers.
				workingSettings.ChecksumType =
					(EChecksumType)EditorGUILayout.EnumPopup(
						"Checksum (D6)", workingSettings.ChecksumType);

				workingSettings.AllowStreamFallback = EditorGUILayout.Toggle(
					"Allow stream fallback",
					workingSettings.AllowStreamFallback);

				workingSettings.WriteCheckpoints = EditorGUILayout.Toggle(
					"Write checkpoints", workingSettings.WriteCheckpoints);

				using (new EditorGUILayout.HorizontalScope())
				{
					using (new EditorGUI.DisabledGroupScope(anyActive))
					{
						if (GUILayout.Button("Apply && Save"))
						{
							// Settings are client-wide: applying rebuilds the
							// client, which is only safe without active jobs.
							FileTransferUnityComposition.SaveSettings(
								workingSettings);

							RebuildClient();

							message = "Settings saved and applied.";
						}
					}

					if (GUILayout.Button("Reset to defaults"))
					{
						workingSettings = new FileTransferSettings();

						FileTransferUnityComposition.SaveSettings(
							workingSettings);

						if (!anyActive)
							RebuildClient();

						message = "Settings reset to defaults.";
					}
				}

				if (anyActive)
				{
					EditorGUILayout.HelpBox(
						"Applying is disabled while transfers are active " +
						"(settings are client-wide). Values above are still " +
						"editable and can be saved once jobs finish.",
						MessageType.Info);
				}
			}
		}

		private void DrawJobList()
		{
			EditorGUILayout.LabelField("Jobs", EditorStyles.boldLabel);

			if (orderedSnapshots.Count == 0)
			{
				EditorGUILayout.LabelField(
					"No transfers yet.", EditorStyles.miniLabel);

				return;
			}

			foreach (TransferSnapshot snapshot in orderedSnapshots)
				DrawJob(snapshot);
		}

		private void DrawJob(TransferSnapshot snapshot)
		{
			using (new EditorGUILayout.VerticalScope(GUI.skin.box))
			{
				using (new EditorGUILayout.HorizontalScope())
				{
					Color previous = GUI.color;

					GUI.color = TransferFormatting.StatusColor(snapshot.Status);

					EditorGUILayout.LabelField(
						snapshot.Status.ToString(),
						EditorStyles.boldLabel,
						GUILayout.Width(90f));

					GUI.color = previous;

					EditorGUILayout.LabelField(
						Path.GetFileName(snapshot.DestinationPath),
						EditorStyles.label);

					GUILayout.FlexibleSpace();

					EditorGUILayout.LabelField(
						snapshot.Mode.ToString(),
						EditorStyles.miniLabel,
						GUILayout.Width(110f));
				}

				EditorGUILayout.LabelField(
					snapshot.Url, EditorStyles.miniLabel);

				// Progress bar (indeterminate for Stream / pre-terminator
				// RangeDiscovery).
				Rect barRect = EditorGUILayout.GetControlRect(
					false, 18f, GUILayout.ExpandWidth(true));

				float progress = snapshot.Progress >= 0f
					? Mathf.Clamp01(snapshot.Progress)
					: 0f;

				string barText = snapshot.Progress >= 0f
					? $"{snapshot.Progress * 100f:0.0}%  " +
						$"{TransferFormatting.FormatBytes(snapshot.BytesDownloaded)} / " +
						$"{TransferFormatting.FormatBytes(snapshot.TotalBytes)}"
					: $"{TransferFormatting.FormatBytes(snapshot.BytesDownloaded)} " +
						"downloaded (size unknown)";

				EditorGUI.ProgressBar(barRect, progress, barText);

				using (new EditorGUILayout.HorizontalScope())
				{
					EditorGUILayout.LabelField(
						$"Speed: {TransferFormatting.FormatSpeed(snapshot.BytesPerSecond)}",
						EditorStyles.miniLabel,
						GUILayout.Width(140f));

					EditorGUILayout.LabelField(
						$"ETA: {TransferFormatting.FormatEta(snapshot)}",
						EditorStyles.miniLabel,
						GUILayout.Width(90f));

					if (snapshot.ChunksTotal > 0)
					{
						EditorGUILayout.LabelField(
							$"Chunks: {snapshot.ChunksWritten}/{snapshot.ChunksTotal}",
							EditorStyles.miniLabel,
							GUILayout.Width(110f));
					}

					GUILayout.FlexibleSpace();

					DrawJobControls(snapshot);
				}

				DrawChunkMap(snapshot);

				if (!string.IsNullOrEmpty(snapshot.Error))
				{
					EditorGUILayout.HelpBox(
						snapshot.Error, MessageType.Error);
				}
			}
		}

		private void DrawJobControls(TransferSnapshot snapshot)
		{
			bool terminal = TransferFormatting.IsTerminal(snapshot.Status);

			using (new EditorGUI.DisabledGroupScope(
				terminal || snapshot.Status != ETransferStatus.Downloading))
			{
				if (GUILayout.Button("Pause", GUILayout.Width(52f)))
					_ = client.PauseAsync(snapshot.JobId);
			}

			using (new EditorGUI.DisabledGroupScope(
				terminal || snapshot.Status != ETransferStatus.Paused))
			{
				if (GUILayout.Button("Resume", GUILayout.Width(56f)))
					_ = client.ResumeAsync(snapshot.JobId);
			}

			using (new EditorGUI.DisabledGroupScope(terminal))
			{
				if (GUILayout.Button("Cancel", GUILayout.Width(52f)))
					_ = client.CancelAsync(snapshot.JobId);
			}
		}

		private void DrawChunkMap(TransferSnapshot snapshot)
		{
			IReadOnlyList<EChunkState> map = snapshot.ChunkMap;

			if (map == null || map.Count == 0)
				return;

			Rect mapRect = EditorGUILayout.GetControlRect(
				false, 14f, GUILayout.ExpandWidth(true));

			// Sample the (potentially huge) chunk map down to MaxChunkCells
			// cells; a cell's color is the highest-priority state present in
			// its bucket (Failed > InFlight > Pending > Written).
			int cellCount = System.Math.Min(map.Count, MaxChunkCells);

			float cellWidth = mapRect.width / cellCount;

			for (int cell = 0; cell < cellCount; cell++)
			{
				int first = (int)((long)cell * map.Count / cellCount);

				int last = (int)((long)(cell + 1) * map.Count / cellCount);

				EChunkState state = AggregateChunkState(map, first, last);

				var cellRect = new Rect(
					mapRect.x + cell * cellWidth,
					mapRect.y,
					Mathf.Max(1f, cellWidth - 1f),
					mapRect.height);

				EditorGUI.DrawRect(
					cellRect, TransferFormatting.ChunkStateColor(state));
			}
		}

		private static EChunkState AggregateChunkState(
			IReadOnlyList<EChunkState> map,
			int firstInclusive,
			int lastExclusive)
		{
			bool pending = false;
			bool inFlight = false;
			bool failed = false;

			for (int i = firstInclusive; i < lastExclusive && i < map.Count; i++)
			{
				switch (map[i])
				{
					case EChunkState.Failed:
						failed = true;
						break;

					case EChunkState.InFlight:
						inFlight = true;
						break;

					case EChunkState.Pending:
						pending = true;
						break;
				}
			}

			if (failed)
				return EChunkState.Failed;

			if (inFlight)
				return EChunkState.InFlight;

			if (pending)
				return EChunkState.Pending;

			return EChunkState.Written;
		}

		private void DrawPersistedSection()
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				persistedFoldout = EditorGUILayout.Foldout(
					persistedFoldout,
					$"Persisted downloads ({persisted.Count})");

				if (GUILayout.Button("Refresh", GUILayout.Width(60f)))
					RefreshPersisted();
			}

			if (!persistedFoldout)
				return;

			if (persisted.Count == 0)
			{
				EditorGUILayout.LabelField(
					"No .ftxmeta checkpoints under the destination directory.",
					EditorStyles.miniLabel);

				return;
			}

			foreach (PersistedTransferDescriptor descriptor in persisted)
				DrawPersistedRow(descriptor);
		}

		private void DrawPersistedRow(PersistedTransferDescriptor descriptor)
		{
			using (new EditorGUILayout.VerticalScope(GUI.skin.box))
			{
				EditorGUILayout.LabelField(
					Path.GetFileName(descriptor.DestinationPath),
					EditorStyles.label);

				string progressText = descriptor.Progress >= 0f
					? $"{descriptor.Progress * 100f:0.0}%"
					: "indeterminate";

				EditorGUILayout.LabelField(
					$"{descriptor.Mode} · {progressText} · " +
					$"{TransferFormatting.FormatBytes(descriptor.BytesWritten)}" +
					(descriptor.TotalBytes >= 0
						? $" / {TransferFormatting.FormatBytes(descriptor.TotalBytes)}"
						: string.Empty),
					EditorStyles.miniLabel);

				EditorGUILayout.LabelField(
					descriptor.Url, EditorStyles.miniLabel);

				using (new EditorGUILayout.HorizontalScope())
				{
					if (GUILayout.Button("Resume", GUILayout.Width(60f)))
						ResumePersisted(descriptor);

					if (GUILayout.Button("Forget", GUILayout.Width(60f)))
						ForgetPersisted(descriptor);
				}
			}
		}

		// ----------------------------------------------------------
		// Actions
		// ----------------------------------------------------------

		private async void StartDownload()
		{
			message = string.Empty;

			string destination = ResolveDestinationPath(url, destinationPath);

			try
			{
				string directory = Path.GetDirectoryName(destination);

				if (!string.IsNullOrEmpty(directory))
					Directory.CreateDirectory(directory);

				var request = new TransferRequest
				{
					Url = url,
					DestinationPath = destination,
					ChecksumType = EChecksumType.None,
					AllowStreamFallback = workingSettings?.AllowStreamFallback ?? true
				};

				await client.BeginAsync(request, CancellationToken.None);

				message = $"Started: {destination}";

				RefreshPersisted();
			}
			catch (Exception exception)
			{
				message = $"Start failed: {exception.Message}";
			}
		}

		private async void ResumePersisted(PersistedTransferDescriptor descriptor)
		{
			message = string.Empty;

			try
			{
				await client.ResumePersistedAsync(
					descriptor, CancellationToken.None);

				message =
					$"Resumed: {Path.GetFileName(descriptor.DestinationPath)}";

				RefreshPersisted();
			}
			catch (Exception exception)
			{
				message = $"Resume failed: {exception.Message}";
			}
		}

		private void ForgetPersisted(PersistedTransferDescriptor descriptor)
		{
			try
			{
				if (File.Exists(descriptor.CheckpointPath))
					File.Delete(descriptor.CheckpointPath);

				message =
					$"Forgot checkpoint for " +
					$"{Path.GetFileName(descriptor.DestinationPath)} " +
					"(partial file kept).";
			}
			catch (Exception exception)
			{
				message = $"Forget failed: {exception.Message}";
			}

			RefreshPersisted();
		}

		private void RefreshPersisted()
		{
			persisted.Clear();

			if (client == null || string.IsNullOrEmpty(destinationPath))
				return;

			string directory = Directory.Exists(destinationPath)
				? destinationPath
				: Path.GetDirectoryName(destinationPath);

			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
				return;

			persisted.AddRange(client.DiscoverPersisted(directory));
		}

		private void RebuildClient()
		{
			forwarder?.Dispose();

			client?.Dispose();

			snapshotsByJobId.Clear();
			orderedSnapshots.Clear();

			client = FileTransferUnityComposition.CreateClient(
				persistSettings: true);

			forwarder = new SnapshotMarshallingForwarder(client, dispatcher);

			forwarder.SnapshotDispatched += OnSnapshotOnMainThread;
		}

		private bool HasActiveJobs()
		{
			foreach (TransferSnapshot snapshot in orderedSnapshots)
			{
				if (!TransferFormatting.IsTerminal(snapshot.Status))
					return true;
			}

			return false;
		}

		private static string ResolveDestinationPath(string url, string rawPath)
		{
			if (string.IsNullOrEmpty(rawPath))
				throw new InvalidOperationException("Destination path is empty.");

			if (Directory.Exists(rawPath))
				return Path.Combine(rawPath, ExtractFilenameFromUrl(url));

			// A trailing separator denotes a directory that may not exist yet.
			if (rawPath.EndsWith("/", StringComparison.Ordinal)
				|| rawPath.EndsWith("\\", StringComparison.Ordinal))
			{
				return Path.Combine(rawPath, ExtractFilenameFromUrl(url));
			}

			return rawPath;
		}

		private static string ExtractFilenameFromUrl(string url)
		{
			try
			{
				string fileName = Path.GetFileName(new Uri(url).LocalPath);

				if (!string.IsNullOrEmpty(fileName))
					return fileName;
			}
			catch (UriFormatException)
			{
			}

			return "download.bin";
		}
	}
}
