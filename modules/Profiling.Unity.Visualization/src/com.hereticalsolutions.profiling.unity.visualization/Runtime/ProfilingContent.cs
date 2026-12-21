using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using HereticalSolutions.DearImGui.Unity;

using ImGuiNET;

namespace HereticalSolutions.Profiling.Unity.Visualization
{
	/// <summary>
	/// Dear ImGui content for CPU profiling visualization.
	/// Displays marker table with sorting, filtering, frame time graph,
	/// and backend status.
	/// </summary>
	public sealed class ProfilingContent
		: IImGuiDrawable
	{
		private readonly IProfilerSession session;

		private float updateInterval = 0.1f;
		private float timeSinceLastUpdate;
		private bool autoRefresh = true;
		private float slowThresholdMs = 5.0f;
		private string categoryFilter = "";

		private List<MarkerSnapshot> cachedMarkers = new List<MarkerSnapshot>();

		private SortColumn currentSort = SortColumn.Time;
		private bool sortDescending = true;

		// Colors
		private static readonly Vector4 HeaderColor = new Vector4(0.2f, 0.6f, 0.9f, 1.0f);
		private static readonly Vector4 SlowColor = new Vector4(1.0f, 0.3f, 0.3f, 1.0f);
		private static readonly Vector4 NormalColor = new Vector4(0.9f, 0.9f, 0.9f, 1.0f);
		private static readonly Vector4 GcAllocColor = new Vector4(0.9f, 0.5f, 0.2f, 1.0f);
		private static readonly Vector4 ActiveColor = new Vector4(0.3f, 0.9f, 0.3f, 1.0f);
		private static readonly Vector4 InactiveColor = new Vector4(0.5f, 0.5f, 0.5f, 1.0f);

		private enum SortColumn
		{
			Name,
			Category,
			Time,
			Calls,
			Average,
			GcAlloc,
		}

		/// <summary>
		/// Initializes a new profiling content view bound to the given session.
		/// </summary>
		public ProfilingContent(
			IProfilerSession session)
		{
			this.session = session ?? throw new ArgumentNullException(nameof(session));
		}

		/// <inheritdoc/>
		public void Draw()
		{
			DrawHeader();
			ImGui.Separator();
			DrawFrameTimeGraph();
			ImGui.Separator();
			DrawMarkerTable();
		}

		/// <summary>
		/// Call every frame to update timing and refresh data.
		/// </summary>
		public void Update(
			float deltaTime)
		{
			if (!autoRefresh)
				return;

			timeSinceLastUpdate += deltaTime;

			if (timeSinceLastUpdate >= updateInterval)
			{
				RefreshData();
				timeSinceLastUpdate = 0f;
			}
		}

		private void DrawHeader()
		{
			// Backend status
			foreach (var backend in session.Backends)
			{
				var color = backend.IsAvailable ? ActiveColor : InactiveColor;
				string status = backend.IsAvailable ? "Active" : "Unavailable";

				ImGui.PushStyleColor(ImGuiCol.Text, color);
				ImGui.Text($"{backend.BackendName}: {status}");
				ImGui.PopStyleColor();

				ImGui.SameLine();
				ImGui.Dummy(new Vector2(10, 0));
				ImGui.SameLine();
			}

			ImGui.Text($"Markers: {session.Markers.Count}");

			// Controls
			ImGui.SameLine();
			if (ImGui.SmallButton("Refresh"))
				RefreshData();

			ImGui.SameLine();
			ImGui.Checkbox("Auto Refresh", ref autoRefresh);

			ImGui.SameLine();
			ImGui.SetNextItemWidth(120);
			ImGui.InputFloat("Slow (ms)", ref slowThresholdMs);

			ImGui.SameLine();
			ImGui.SetNextItemWidth(150);
			if (ImGui.InputText("Category", ref categoryFilter, 64))
				RefreshData();

			ImGui.SameLine();
			if (ImGui.SmallButton("Reset All"))
				session.Reset();
		}

		private void DrawFrameTimeGraph()
		{
			var history = session.FrameHistory;

			if (history.Count == 0)
			{
				ImGui.Text("No frame data yet. Play the game to collect data.");
				return;
			}

			int count = history.Count;
			float[] frameTimes = new float[count];

			for (int i = 0; i < count; i++)
			{
				frameTimes[i] = (float)history.GetFrame(i).FrameTimeMs;
			}

			float min = frameTimes.Min();
			float max = frameTimes.Max();
			float avg = frameTimes.Average();
			float fps = avg > 0 ? 1000f / avg : 0f;

			ImGui.Text(
				$"Frame: {avg:F2}ms avg | {min:F2}ms min | {max:F2}ms max | {fps:F1} FPS");

			ImGui.PlotLines(
				"##FrameTime",
				ref frameTimes[0],
				frameTimes.Length,
				0,
				string.Empty,
				0,
				max * 1.2f,
				new Vector2(ImGui.GetContentRegionAvail().X, 60));
		}

		private void DrawMarkerTable()
		{
			if (cachedMarkers.Count == 0)
			{
				ImGui.Text("No profiling data. Press Refresh or enable Auto Refresh.");
				return;
			}

			// Column headers
			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);

			DrawSortableHeader("Name", SortColumn.Name, 250);
			DrawSortableHeader("Category", SortColumn.Category, 350);
			DrawSortableHeader("Time (ms)", SortColumn.Time, 440);
			DrawSortableHeader("Calls", SortColumn.Calls, 510);
			DrawSortableHeader("Avg (ms)", SortColumn.Average, 580);
			DrawSortableHeader("GC Alloc", SortColumn.GcAlloc, 680);

			ImGui.PopStyleColor();
			ImGui.Separator();

			// Scrollable content
			ImGui.BeginChild("MarkerTable", Vector2.Zero, ImGuiChildFlags.None);

			foreach (var marker in cachedMarkers)
			{
				bool isSlow = marker.CurrentFrameElapsedMs > slowThresholdMs;
				bool hasAlloc = marker.CurrentFrameAllocatedBytes > 0;

				var color = isSlow ? SlowColor : NormalColor;

				ImGui.PushStyleColor(ImGuiCol.Text, color);

				ImGui.Text(marker.Name);
				ImGui.SameLine(350);
				ImGui.Text(marker.Category);
				ImGui.SameLine(440);
				ImGui.Text($"{marker.CurrentFrameElapsedMs:F3}");
				ImGui.SameLine(510);
				ImGui.Text($"{marker.CurrentFrameCalls}");
				ImGui.SameLine(580);
				ImGui.Text($"{(marker.CurrentFrameCalls > 0 ? marker.CurrentFrameElapsedMs / marker.CurrentFrameCalls : 0):F3}");

				ImGui.PopStyleColor();

				// GC alloc in separate color
				ImGui.SameLine(680);
				if (hasAlloc)
				{
					ImGui.PushStyleColor(ImGuiCol.Text, GcAllocColor);
					ImGui.Text(FormatBytes(marker.CurrentFrameAllocatedBytes));
					ImGui.PopStyleColor();
				}
				else
				{
					ImGui.Text("0");
				}
			}

			ImGui.EndChild();
		}

		private void DrawSortableHeader(
			string label,
			SortColumn column,
			float xOffset)
		{
			if (ImGui.Selectable(
				$"{label}{GetSortArrow(column)}",
				currentSort == column))
			{
				ToggleSort(column);
			}

			ImGui.SameLine(xOffset);
		}

		private void RefreshData()
		{
			var snapshot = session.Snapshot();

			cachedMarkers.Clear();

			foreach (var kvp in snapshot.Markers)
			{
				if (!string.IsNullOrEmpty(categoryFilter)
					&& !kvp.Value.Category.Equals(
						categoryFilter,
						StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				cachedMarkers.Add(kvp.Value);
			}

			SortMarkers();
		}

		private void ToggleSort(SortColumn column)
		{
			if (currentSort == column)
				sortDescending = !sortDescending;
			else
			{
				currentSort = column;
				sortDescending = true;
			}

			SortMarkers();
		}

		private void SortMarkers()
		{
			cachedMarkers = currentSort switch
			{
				SortColumn.Name => sortDescending
					? cachedMarkers.OrderByDescending(m => m.Name).ToList()
					: cachedMarkers.OrderBy(m => m.Name).ToList(),
				SortColumn.Category => sortDescending
					? cachedMarkers.OrderByDescending(m => m.Category).ToList()
					: cachedMarkers.OrderBy(m => m.Category).ToList(),
				SortColumn.Time => sortDescending
					? cachedMarkers.OrderByDescending(m => m.CurrentFrameElapsedMs).ToList()
					: cachedMarkers.OrderBy(m => m.CurrentFrameElapsedMs).ToList(),
				SortColumn.Calls => sortDescending
					? cachedMarkers.OrderByDescending(m => m.CurrentFrameCalls).ToList()
					: cachedMarkers.OrderBy(m => m.CurrentFrameCalls).ToList(),
				SortColumn.Average => sortDescending
					? cachedMarkers.OrderByDescending(m =>
						m.CurrentFrameCalls > 0
							? m.CurrentFrameElapsedMs / m.CurrentFrameCalls
							: 0).ToList()
					: cachedMarkers.OrderBy(m =>
						m.CurrentFrameCalls > 0
							? m.CurrentFrameElapsedMs / m.CurrentFrameCalls
							: 0).ToList(),
				SortColumn.GcAlloc => sortDescending
					? cachedMarkers.OrderByDescending(m => m.CurrentFrameAllocatedBytes).ToList()
					: cachedMarkers.OrderBy(m => m.CurrentFrameAllocatedBytes).ToList(),
				_ => cachedMarkers,
			};
		}

		private string GetSortArrow(SortColumn column)
		{
			if (currentSort != column)
				return string.Empty;

			return sortDescending ? " v" : " ^";
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 1024)
				return $"{bytes} B";
			if (bytes < 1024 * 1024)
				return $"{bytes / 1024.0:F1} KB";
			return $"{bytes / (1024.0 * 1024.0):F2} MB";
		}
	}
}
