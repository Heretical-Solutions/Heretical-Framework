using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Profiling.Memory;

using ImGuiNET;

namespace HereticalSolutions.Profiling.Unity.Visualization
{
	/// <summary>
	/// Dear ImGui content for memory profiling visualization.
	/// Displays memory stats, GC counters, type statistics, and snapshot
	/// management.
	/// </summary>
	public sealed class MemoryProfilingContent
		: IImGuiDrawable
	{
		private readonly IMemoryProfiler memoryProfiler;

		private ViewTab currentTab = ViewTab.Overview;

		private List<TypeStatistic> cachedTypeStats = new List<TypeStatistic>();
		private TypeSortColumn typeSort = TypeSortColumn.TotalSize;
		private bool typeSortDescending = true;

		private readonly Queue<float> memoryHistory = new Queue<float>(120);
		private readonly Queue<float> monoHistory = new Queue<float>(120);

		private static readonly Vector4 HeaderColor = new Vector4(0.9f, 0.5f, 0.2f, 1.0f);
		private static readonly Vector4 WarningColor = new Vector4(0.9f, 0.9f, 0.3f, 1.0f);
		private static readonly Vector4 ActiveTabColor = new Vector4(0.3f, 0.6f, 0.9f, 1.0f);
		private static readonly Vector4 InactiveTabColor = new Vector4(0.5f, 0.5f, 0.5f, 1.0f);

		private enum ViewTab
		{
			Overview,
			Types,
			Snapshots,
		}

		private enum TypeSortColumn
		{
			Name,
			Count,
			TotalSize,
			AverageSize,
		}

		/// <summary>
		/// Initializes a new memory profiling content view.
		/// </summary>
		public MemoryProfilingContent(
			IMemoryProfiler memoryProfiler)
		{
			this.memoryProfiler = memoryProfiler
				?? throw new ArgumentNullException(nameof(memoryProfiler));
		}

		/// <inheritdoc/>
		public void Draw()
		{
			DrawTabBar();
			ImGui.Separator();

			switch (currentTab)
			{
				case ViewTab.Overview:
					DrawOverviewTab();
					break;
				case ViewTab.Types:
					DrawTypesTab();
					break;
				case ViewTab.Snapshots:
					DrawSnapshotsTab();
					break;
			}
		}

		/// <summary>
		/// Call every frame to update memory history graphs.
		/// </summary>
		public void Update(
			float deltaTime)
		{
			var stats = memoryProfiler.CurrentStats;

			memoryHistory.Enqueue(stats.TotalAllocatedBytes / (1024f * 1024f));
			monoHistory.Enqueue(stats.MonoHeapBytes / (1024f * 1024f));

			if (memoryHistory.Count > 120)
			{
				memoryHistory.Dequeue();
				monoHistory.Dequeue();
			}
		}

		private void DrawTabBar()
		{
			DrawTabButton("Overview", ViewTab.Overview);
			ImGui.SameLine();
			DrawTabButton("Types", ViewTab.Types);
			ImGui.SameLine();
			DrawTabButton("Snapshots", ViewTab.Snapshots);
		}

		private void DrawTabButton(
			string label,
			ViewTab tab)
		{
			bool isActive = currentTab == tab;

			ImGui.PushStyleColor(
				ImGuiCol.Button,
				isActive ? ActiveTabColor : InactiveTabColor);

			if (ImGui.Button(label))
				currentTab = tab;

			ImGui.PopStyleColor();
		}

		private void DrawOverviewTab()
		{
			var stats = memoryProfiler.CurrentStats;

			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);
			ImGui.Text("Memory Statistics");
			ImGui.PopStyleColor();

			ImGui.Text($"Total Allocated: {FormatBytes(stats.TotalAllocatedBytes)}");
			ImGui.Text($"Reserved:        {FormatBytes(stats.TotalReservedBytes)}");
			ImGui.Text($"Mono Heap:       {FormatBytes(stats.MonoHeapBytes)}");

			ImGui.Separator();

			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);
			ImGui.Text("Garbage Collector");
			ImGui.PopStyleColor();

			ImGui.Text($"Gen 0: {stats.Gen0Collections} collections");
			ImGui.Text($"Gen 1: {stats.Gen1Collections} collections");
			ImGui.Text($"Gen 2: {stats.Gen2Collections} collections");

			ImGui.Separator();

			DrawMemoryGraphs();

			ImGui.Separator();

			if (ImGui.Button("Force GC.Collect()"))
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
			}

			ImGui.SameLine();

			if (ImGui.Button("Capture Snapshot"))
			{
				memoryProfiler.CaptureSnapshot();
			}
		}

		private void DrawTypesTab()
		{
			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);
			ImGui.Text("Type Statistics");
			ImGui.PopStyleColor();

			if (ImGui.Button("Refresh Type Stats"))
			{
				RefreshTypeStats();
			}

			ImGui.SameLine();
			ImGui.Text($"Total Types: {cachedTypeStats.Count}");

			ImGui.Separator();

			if (cachedTypeStats.Count == 0)
			{
				ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
				ImGui.Text("No type data. Click 'Refresh Type Stats' to capture.");
				ImGui.Text("Requires CLRMD_ENABLED define and Mono backend.");
				ImGui.PopStyleColor();
				return;
			}

			// Table header
			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);

			if (ImGui.Selectable(
				$"Type Name{GetTypeSortArrow(TypeSortColumn.Name)}",
				typeSort == TypeSortColumn.Name))
				ToggleTypeSort(TypeSortColumn.Name);

			ImGui.SameLine(350);
			if (ImGui.Selectable(
				$"Count{GetTypeSortArrow(TypeSortColumn.Count)}",
				typeSort == TypeSortColumn.Count))
				ToggleTypeSort(TypeSortColumn.Count);

			ImGui.SameLine(420);
			if (ImGui.Selectable(
				$"Total Size{GetTypeSortArrow(TypeSortColumn.TotalSize)}",
				typeSort == TypeSortColumn.TotalSize))
				ToggleTypeSort(TypeSortColumn.TotalSize);

			ImGui.SameLine(520);
			if (ImGui.Selectable(
				$"Avg Size{GetTypeSortArrow(TypeSortColumn.AverageSize)}",
				typeSort == TypeSortColumn.AverageSize))
				ToggleTypeSort(TypeSortColumn.AverageSize);

			ImGui.PopStyleColor();
			ImGui.Separator();

			ImGui.BeginChild("TypeStatsTable", Vector2.Zero, ImGuiChildFlags.None);

			foreach (var stat in cachedTypeStats.Take(100))
			{
				ImGui.Text(stat.TypeName);
				ImGui.SameLine(350);
				ImGui.Text($"{stat.Count}");
				ImGui.SameLine(420);
				ImGui.Text(FormatBytes(stat.TotalSizeBytes));
				ImGui.SameLine(520);
				ImGui.Text(FormatBytes(stat.AverageSizeBytes));
			}

			ImGui.EndChild();
		}

		private void DrawSnapshotsTab()
		{
			ImGui.PushStyleColor(ImGuiCol.Text, HeaderColor);
			ImGui.Text("Memory Snapshots");
			ImGui.PopStyleColor();

			if (ImGui.Button("Take Snapshot"))
				memoryProfiler.CaptureSnapshot();

			ImGui.SameLine();
			ImGui.Text($"Total: {memoryProfiler.Snapshots.Count}");

			ImGui.Separator();

			ImGui.BeginChild("SnapshotList", Vector2.Zero, ImGuiChildFlags.None);

			var snapshots = memoryProfiler.Snapshots;

			for (int i = 0; i < snapshots.Count; i++)
			{
				var snapshot = snapshots[i];

				ImGui.PushID(i);

				ImGui.Text($"[{i}] {snapshot.Name}");
				ImGui.SameLine(250);
				ImGui.Text($"{snapshot.Timestamp:HH:mm:ss}");
				ImGui.SameLine(350);
				ImGui.Text(FormatBytes(snapshot.TotalHeapBytes));
				ImGui.SameLine(470);

				if (snapshot.ObjectCount > 0)
					ImGui.Text($"{snapshot.ObjectCount:N0} objects");
				else
					ImGui.Text("N/A");

				ImGui.PopID();
			}

			ImGui.EndChild();
		}

		private void DrawMemoryGraphs()
		{
			if (memoryHistory.Count == 0)
				return;

			float[] totalArray = memoryHistory.ToArray();
			float[] monoArray = monoHistory.ToArray();

			float totalMax = totalArray.Length > 0 ? totalArray.Max() : 100f;
			float monoMax = monoArray.Length > 0 ? monoArray.Max() : 100f;

			ImGui.Text($"Total Memory (last 2s) — Max: {totalMax:F1} MB");
			ImGui.PlotLines(
				"##TotalMemory",
				ref totalArray[0],
				totalArray.Length,
				0,
				string.Empty,
				0,
				totalMax * 1.2f,
				new Vector2(ImGui.GetContentRegionAvail().X, 50));

			ImGui.Text($"Mono Heap (last 2s) — Max: {monoMax:F1} MB");
			ImGui.PlotLines(
				"##MonoMemory",
				ref monoArray[0],
				monoArray.Length,
				0,
				string.Empty,
				0,
				monoMax * 1.2f,
				new Vector2(ImGui.GetContentRegionAvail().X, 50));
		}

		private void RefreshTypeStats()
		{
			cachedTypeStats.Clear();
			cachedTypeStats.AddRange(memoryProfiler.GetTypeStatistics());
			SortTypeStats();
		}

		private void ToggleTypeSort(TypeSortColumn column)
		{
			if (typeSort == column)
				typeSortDescending = !typeSortDescending;
			else
			{
				typeSort = column;
				typeSortDescending = true;
			}

			SortTypeStats();
		}

		private void SortTypeStats()
		{
			cachedTypeStats = typeSort switch
			{
				TypeSortColumn.Name => typeSortDescending
					? cachedTypeStats.OrderByDescending(t => t.TypeName).ToList()
					: cachedTypeStats.OrderBy(t => t.TypeName).ToList(),
				TypeSortColumn.Count => typeSortDescending
					? cachedTypeStats.OrderByDescending(t => t.Count).ToList()
					: cachedTypeStats.OrderBy(t => t.Count).ToList(),
				TypeSortColumn.TotalSize => typeSortDescending
					? cachedTypeStats.OrderByDescending(t => t.TotalSizeBytes).ToList()
					: cachedTypeStats.OrderBy(t => t.TotalSizeBytes).ToList(),
				TypeSortColumn.AverageSize => typeSortDescending
					? cachedTypeStats.OrderByDescending(t => t.AverageSizeBytes).ToList()
					: cachedTypeStats.OrderBy(t => t.AverageSizeBytes).ToList(),
				_ => cachedTypeStats,
			};
		}

		private string GetTypeSortArrow(TypeSortColumn column)
		{
			if (typeSort != column)
				return string.Empty;

			return typeSortDescending ? " v" : " ^";
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 1024)
				return $"{bytes} B";
			if (bytes < 1024 * 1024)
				return $"{bytes / 1024.0:F2} KB";
			if (bytes < 1024 * 1024 * 1024)
				return $"{bytes / (1024.0 * 1024.0):F2} MB";
			return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
		}
	}
}
