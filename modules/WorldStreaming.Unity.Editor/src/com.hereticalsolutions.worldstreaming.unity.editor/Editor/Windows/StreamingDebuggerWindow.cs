using System;
using System.Collections.Generic;

using UnityEngine;

using UnityEditor;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming.Unity;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Play-mode live streaming debugger (spec §6 StreamingDebuggerWindow,
	/// plain IMGUI): top-down residency map tinted by cell state, queue and
	/// in-flight gauges, budget gauges with a governor trip log, a per-cell
	/// inspector and the stats readout. Reads from the active
	/// <see cref="WorldStreamerBehaviour"/>.
	/// </summary>
	public sealed class StreamingDebuggerWindow : EditorWindow
	{
		/// <summary>Capacity of the rolling governor/budget trip log.</summary>
		private const int TripLogCapacity = 32;

		private static readonly Color[] StateColors =
		{
			new Color(0.45f, 0.45f, 0.45f, 0.6f),  // Unloaded
			new Color(0.20f, 0.60f, 1.00f, 0.8f),  // Queued
			new Color(1.00f, 0.85f, 0.20f, 0.9f),  // Loading
			new Color(0.40f, 1.00f, 0.50f, 0.8f),  // Loaded
			new Color(0.30f, 1.00f, 0.80f, 0.9f),  // Activating
			new Color(0.20f, 0.90f, 0.30f, 0.9f),  // Resident
			new Color(1.00f, 0.40f, 0.20f, 0.9f),  // Evicting
		};

		private WorldStreamerBehaviour streamer;

		private Vector2 scroll;

		private Vector2 mapScroll;

		private bool showOnlyTracked;

		private bool showQueueList = true;

		private StreamingCellId selectedCell;

		private readonly Queue<string> tripLog = new Queue<string>(TripLogCapacity);

		private readonly List<StreamingCellId> inFlightScratch =
			new List<StreamingCellId>(32);

		private StreamingEvents subscribedEvents;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			var window = GetWindow<StreamingDebuggerWindow>();

			window.titleContent = new GUIContent("Streaming Debugger");

			window.minSize = new Vector2(520f, 480f);

			window.Show();
		}

		private void OnEnable()
		{
			EditorApplication.playModeStateChanged += OnPlayModeChanged;
		}

		private void OnDisable()
		{
			EditorApplication.playModeStateChanged -= OnPlayModeChanged;

			Unsubscribe();
		}

		private void OnPlayModeChanged(PlayModeStateChange change)
		{
			Unsubscribe();

			tripLog.Clear();

			streamer = null;

			Repaint();
		}

		// Live repaint while playing (~10 Hz).
		private void OnInspectorUpdate()
		{
			if (Application.isPlaying)
				Repaint();
		}

		private void OnGUI()
		{
			EnsureStreamer();

			if (streamer == null || !streamer.IsConfigured)
			{
				EditorGUILayout.HelpBox(
					Application.isPlaying
						? "No configured WorldStreamerBehaviour in the scene."
						: "Enter Play mode with an active WorldStreamerBehaviour to inspect the live streamer.",
					MessageType.Info);

				return;
			}

			EnsureSubscribed();

			scroll = EditorGUILayout.BeginScrollView(scroll);

			DrawGauges();

			EditorGUILayout.Space();

			DrawResidencyMap();

			EditorGUILayout.Space();

			DrawQueue();

			EditorGUILayout.Space();

			DrawTripLog();

			EditorGUILayout.Space();

			DrawCellInspector();

			EditorGUILayout.Space();

			DrawStats();

			EditorGUILayout.EndScrollView();
		}

		// ================================================================
		// Streamer binding + trip subscription
		// ================================================================

		private void EnsureStreamer()
		{
			if (streamer != null)
				return;

			WorldStreamerBehaviour found =
				UnityEngine.Object.FindFirstObjectByType<WorldStreamerBehaviour>();

			streamer = found;
		}

		private void EnsureSubscribed()
		{
			StreamingScheduler scheduler = streamer.Scheduler;

			if (scheduler == null || ReferenceEquals(subscribedEvents, scheduler.Events))
				return;

			Unsubscribe();

			subscribedEvents = scheduler.Events;

			subscribedEvents.BudgetTripped += OnBudgetTripped;
		}

		private void Unsubscribe()
		{
			if (subscribedEvents != null)
			{
				subscribedEvents.BudgetTripped -= OnBudgetTripped;

				subscribedEvents = null;
			}
		}

		private void OnBudgetTripped(string budgetName)
		{
			StreamingScheduler scheduler =
				streamer != null ? streamer.Scheduler : null;

			string entry =
				$"pass {scheduler?.CurrentPass ?? 0}: {budgetName}";

			tripLog.Enqueue(entry);

			while (tripLog.Count > TripLogCapacity)
				tripLog.Dequeue();
		}

		// ================================================================
		// Gauges
		// ================================================================

		private void DrawGauges()
		{
			StreamingScheduler scheduler = streamer.Scheduler;

			EditorGUILayout.LabelField("Gauges", EditorStyles.boldLabel);

			StreamingBudgets budgets = scheduler.Budgets;

			DrawGauge(
				$"Queue ({scheduler.QueueDepth})",
				scheduler.QueueDepth,
				System.Math.Max(budgets.MaxOpsStartedPerPass * 4, 8),
				new Color(0.2f, 0.6f, 1f));

			DrawGauge(
				$"In flight ({scheduler.InFlightCount})",
				scheduler.InFlightCount,
				budgets.MaxInFlight,
				new Color(1f, 0.85f, 0.2f));

			DrawGauge(
				$"Resident ({scheduler.ResidentCount})",
				scheduler.ResidentCount,
				System.Math.Max(scheduler.TrackedCount, 1),
				new Color(0.2f, 0.9f, 0.3f));

			MemoryGovernor governor = scheduler.Governor;

			if (governor != null)
			{
				long ceiling = governor.CeilingBytes;

				DrawGauge(
					$"Memory {FormatBytes(governor.CurrentBytes)} / {FormatBytes(ceiling)}",
					governor.CurrentBytes,
					ceiling > 0 ? ceiling : 1,
					new Color(0.9f, 0.5f, 0.9f));

				EditorGUILayout.LabelField(
					$"Governor trips: {governor.TripCount} · headroom target {FormatBytes(governor.TargetBytes)} · drift {FormatBytes(scheduler.EstimateDriftBytes)}",
					EditorStyles.miniLabel);
			}
		}

		private static void DrawGauge(string label, long value, long max, Color color)
		{
			Rect rect = GUILayoutUtility.GetRect(18f, 18f, GUILayout.ExpandWidth(true));

			EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.35f));

			float fill = max > 0 ? Mathf.Clamp01((float)value / max) : 0f;

			Rect fillRect = new Rect(rect.x, rect.y, rect.width * fill, rect.height);

			EditorGUI.DrawRect(fillRect, color);

			EditorGUI.LabelField(
				new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height),
				$"{label} — {value} / {max}",
				EditorStyles.whiteMiniLabel);
		}

		// ================================================================
		// Residency map
		// ================================================================

		private void DrawResidencyMap()
		{
			IStreamingManifest manifest = streamer.Manifest;

			StreamingScheduler scheduler = streamer.Scheduler;

			EditorGUILayout.LabelField("Residency Map (top-down)", EditorStyles.boldLabel);

			showOnlyTracked = EditorGUILayout.ToggleLeft(
				"Show only tracked cells",
				showOnlyTracked);

			// World extent (XZ).
			System.Numerics.Vector3 min =
				new System.Numerics.Vector3(float.MaxValue);

			System.Numerics.Vector3 max =
				new System.Numerics.Vector3(float.MinValue);

			foreach (StreamingCellDescriptor descriptor in manifest.All)
			{
				min = System.Numerics.Vector3.Min(min, descriptor.Bounds.Min);

				max = System.Numerics.Vector3.Max(max, descriptor.Bounds.Max);
			}

			if (min.X > max.X)
				return;

			Rect mapRect = GUILayoutUtility.GetRect(
				10f, 300f, GUILayout.ExpandWidth(true));

			mapScroll = GUI.BeginScrollView(
				mapRect,
				mapScroll,
				new Rect(0f, 0f, mapRect.width - 16f, mapRect.height - 16f));

			Rect content = new Rect(0f, 0f, mapRect.width - 16f, mapRect.height - 16f);

			float spanX = System.Math.Max(max.X - min.X, 0.001f);
			float spanZ = System.Math.Max(max.Z - min.Z, 0.001f);

			float scale = System.Math.Min(content.width / spanX, content.height / spanZ);

			float offsetX = (content.width - spanX * scale) * 0.5f;
			float offsetY = (content.height - spanZ * scale) * 0.5f;

			Event evt = Event.current;

			foreach (StreamingCellDescriptor descriptor in manifest.All)
			{
				CellState state = scheduler.GetState(descriptor.Id);

				if (showOnlyTracked && state == CellState.Unloaded)
					continue;

				AABB3 bounds = descriptor.Bounds;

				Rect cellRect = new Rect(
					offsetX + (bounds.Min.X - min.X) * scale,
					offsetY + (bounds.Min.Z - min.Z) * scale,
					System.Math.Max((bounds.Max.X - bounds.Min.X) * scale, 2f),
					System.Math.Max((bounds.Max.Z - bounds.Min.Z) * scale, 2f));

				Color color = StateColors[(int)state];

				EditorGUI.DrawRect(cellRect, color);

				// Click-to-select.
				if (evt.type == EventType.MouseDown
					&& evt.button == 0
					&& cellRect.Contains(evt.mousePosition))
				{
					selectedCell = descriptor.Id;

					evt.Use();

					Repaint();
				}
			}

			GUI.EndScrollView();

			EditorGUILayout.LabelField(
				"gray unloaded · blue queued · yellow loading · green resident · red evicting",
				EditorStyles.miniLabel);
		}

		// ================================================================
		// Queue + in-flight
		// ================================================================

		private void DrawQueue()
		{
			StreamingScheduler scheduler = streamer.Scheduler;

			showQueueList = EditorGUILayout.Foldout(
				showQueueList,
				$"Queue ({scheduler.QueueDepth}) + in-flight ({scheduler.InFlightCount})",
				true);

			if (!showQueueList)
				return;

			IReadOnlyList<StreamingOp> pending = scheduler.PendingOps;

			int shown = System.Math.Min(pending.Count, 24);

			for (int i = pending.Count - 1; i >= pending.Count - shown; i--)
			{
				StreamingOp op = pending[i];

				EditorGUILayout.LabelField(
					$"  {op.Kind} {op.Cell.Id} · d={op.DistanceToNearestAnchor:F1} · {(op.Visible ? "vis" : "hid")} · score {op.Score:F2}",
					EditorStyles.miniLabel);
			}

			if (pending.Count > shown)
				EditorGUILayout.LabelField($"  … {pending.Count - shown} more", EditorStyles.miniLabel);

			inFlightScratch.Clear();

			scheduler.FillInFlightCells(inFlightScratch);

			for (int i = 0; i < inFlightScratch.Count; i++)
				EditorGUILayout.LabelField(
					$"  in flight: {inFlightScratch[i]}",
					EditorStyles.miniLabel);
		}

		// ================================================================
		// Trip log
		// ================================================================

		private void DrawTripLog()
		{
			EditorGUILayout.LabelField(
				$"Governor / Budget Trip Log ({tripLog.Count})",
				EditorStyles.boldLabel);

			foreach (string entry in tripLog)
				EditorGUILayout.LabelField($"  {entry}", EditorStyles.miniLabel);
		}

		// ================================================================
		// Per-cell inspector
		// ================================================================

		private void DrawCellInspector()
		{
			EditorGUILayout.LabelField("Cell Inspector", EditorStyles.boldLabel);

			if (selectedCell.IsNull)
			{
				EditorGUILayout.LabelField(
					"Click a cell in the residency map.",
					EditorStyles.miniLabel);

				return;
			}

			StreamingScheduler scheduler = streamer.Scheduler;

			if (!streamer.Manifest.TryGet(selectedCell, out StreamingCellDescriptor descriptor))
			{
				EditorGUILayout.LabelField(
					$"{selectedCell} is not in the manifest.",
					EditorStyles.miniLabel);

				return;
			}

			CellState state = scheduler.GetState(selectedCell);

			EditorGUILayout.LabelField($"Cell: {descriptor.Id}");
			EditorGUILayout.LabelField($"State: {state}");
			EditorGUILayout.LabelField($"LOD level: {descriptor.LodLevel}");
			EditorGUILayout.LabelField($"Parent: {(descriptor.ParentId.IsNull ? "—" : descriptor.ParentId.ToString())}");
			EditorGUILayout.LabelField($"Flags: {descriptor.Flags}");
			EditorGUILayout.LabelField($"Estimated: {FormatBytes(descriptor.EstimatedBytes)}");
			EditorGUILayout.LabelField($"Bounds: {descriptor.Bounds}");

			EditorGUILayout.LabelField(
				$"Assets ({(descriptor.Assets != null ? descriptor.Assets.Length : 0)}):");

			if (descriptor.Assets != null)
			{
				int shown = System.Math.Min(descriptor.Assets.Length, 16);

				for (int i = 0; i < shown; i++)
				{
					StreamingAssetEntry asset = descriptor.Assets[i];

					EditorGUILayout.LabelField(
						$"  {asset.Key} [{asset.Role}] {FormatBytes(asset.EstimatedBytes)}",
						EditorStyles.miniLabel);
				}

				if (descriptor.Assets.Length > shown)
					EditorGUILayout.LabelField(
						$"  … {descriptor.Assets.Length - shown} more",
						EditorStyles.miniLabel);
			}
		}

		// ================================================================
		// Stats readout
		// ================================================================

		private void DrawStats()
		{
			StreamingScheduler scheduler = streamer.Scheduler;

			StreamingScheduler.MutableCounters counters = scheduler.Counters;

			EditorGUILayout.LabelField("Stats", EditorStyles.boldLabel);

			EditorGUILayout.LabelField(
				$"pass {scheduler.CurrentPass} · tracked {scheduler.TrackedCount} · resident {scheduler.ResidentCount} · in flight {scheduler.InFlightCount} · queued {scheduler.QueueDepth}",
				EditorStyles.miniLabel);

			EditorGUILayout.LabelField(
				$"loads {counters.LoadsCompleted}/{counters.LoadsStarted} · unloads {counters.UnloadsCompleted}/{counters.UnloadsStarted} · promotes {counters.PromotesStarted} · demotes {counters.DemotesStarted} · cancels {counters.Cancels} · failures {counters.Failures} · trips {counters.BudgetTrips}",
				EditorStyles.miniLabel);
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes >= 1L << 20)
				return $"{bytes / (1024f * 1024f):F2} MB";

			if (bytes >= 1L << 10)
				return $"{bytes / 1024f:F1} KB";

			return $"{bytes} B";
		}
	}
}
