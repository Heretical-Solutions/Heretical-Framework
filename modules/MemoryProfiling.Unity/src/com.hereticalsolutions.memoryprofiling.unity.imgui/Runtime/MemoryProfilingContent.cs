using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using ImGuiNET;
using ILogger = HereticalSolutions.Logging.ILogger;

#if CLRMD_ENABLED
using Microsoft.Diagnostics.Runtime;
#endif

namespace HereticalSolutions.MemoryProfiling
{
	/// <summary>
	/// ImGui UI content for memory profiling visualization using ClrMD.
	/// </summary>
	public class MemoryProfilingContent
		: IImGuiDrawable
	{
		private enum ViewTab
		{
			Overview,
			Types,
			Snapshots,
		}

		private ViewTab currentTab = ViewTab.Overview;

		// Memory stats
		private long totalMemory = 0;

		private long reservedMemory = 0;

		private long monoMemory = 0;

		private int gen0Collections = 0;

		private int gen1Collections = 0;

		private int gen2Collections = 0;

		// Memory history for graph
		private Queue<float> memoryHistory = new Queue<float>(120); // 2 seconds at 60fps

		private Queue<float> monoHistory = new Queue<float>(120);

		// Type statistics
		private List<TypeStatistic> typeStats = new List<TypeStatistic>();

		private TypeSortColumn typeSortColumn = TypeSortColumn.TotalSize;

		private bool typeSortDescending = true;

		// Snapshot data
		private List<SnapshotInfo> snapshots = new List<SnapshotInfo>();

		private bool isCapturingSnapshot = false;

		// Colors
		private readonly Vector4 headerColor = new Vector4(
			0.9f,
			0.5f,
			0.2f,
			1.0f); // Orange

		private readonly Vector4 memoryGoodColor = new Vector4(
			0.3f,
			0.9f,
			0.3f,
			1.0f); // Green

		private readonly Vector4 memoryWarningColor = new Vector4(
			0.9f,
			0.9f,
			0.3f,
			1.0f); // Yellow

		private readonly Vector4 memoryBadColor = new Vector4(
			0.9f,
			0.3f,
			0.3f,
			1.0f); // Red

		private readonly Vector4 tabActiveColor = new Vector4(
			0.3f,
			0.6f,
			0.9f,
			1.0f); // Blue

		private readonly Vector4 tabInactiveColor = new Vector4(
			0.5f,
			0.5f,
			0.5f,
			1.0f); // Gray

		private enum TypeSortColumn
		{
			Name,
			Count,
			TotalSize,
			AverageSize,
		}

		private struct TypeStatistic
		{
			public string TypeName;

			public int Count;

			public long TotalSize;

			public readonly long AverageSize => Count > 0
				? TotalSize / Count
				: 0;
		}

		private struct SnapshotInfo
		{
			public DateTime Timestamp;

			public long TotalMemory;

			public int ObjectCount;

			public string Name;
		}

		private ILogger logger;

		public MemoryProfilingContent(
			ILogger logger)
		{
			this.logger = logger;
		}

		#region IImGuiDrawable

		public void Draw()
		{
			DrawMemoryProfiler();
		}

		#endregion

		public void Update(float deltaTime)
		{
			// Update basic memory stats
			UpdateMemoryStats();

			// Update memory history
			memoryHistory.Enqueue(totalMemory / (1024f * 1024f)); // Convert to MB

			monoHistory.Enqueue(monoMemory / (1024f * 1024f));

			if (memoryHistory.Count > 120)
			{
				memoryHistory.Dequeue();

				monoHistory.Dequeue();
			}
		}

		private void DrawMemoryProfiler()
		{
			// Tab bar
			DrawTabBar();

			ImGui.Separator();

			// Draw current tab content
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

		private void DrawTabBar()
		{
			ImGui.PushStyleColor(
				ImGuiCol.Button,
				currentTab == ViewTab.Overview ? tabActiveColor : tabInactiveColor);

			if (ImGui.Button("Overview"))
			{
				currentTab = ViewTab.Overview;
			}

			ImGui.PopStyleColor();

			ImGui.SameLine();

			ImGui.PushStyleColor(
				ImGuiCol.Button,
				currentTab == ViewTab.Types ? tabActiveColor : tabInactiveColor);

			if (ImGui.Button("Types"))
			{
				currentTab = ViewTab.Types;
			}

			ImGui.PopStyleColor();

			ImGui.SameLine();

			ImGui.PushStyleColor(
				ImGuiCol.Button,
				currentTab == ViewTab.Snapshots ? tabActiveColor : tabInactiveColor);

			if (ImGui.Button("Snapshots"))
			{
				currentTab = ViewTab.Snapshots;
			}

			ImGui.PopStyleColor();
		}

		private void DrawOverviewTab()
		{
			// Memory stats
			ImGui.PushStyleColor(
				ImGuiCol.Text,
				headerColor);

			ImGui.Text("Memory Statistics");

			ImGui.PopStyleColor();

			ImGui.Text($"Total Allocated: {FormatBytes(totalMemory)}");

			ImGui.Text($"Reserved: {FormatBytes(reservedMemory)}");

			ImGui.Text($"Mono Heap: {FormatBytes(monoMemory)}");

			ImGui.Separator();

			// GC stats
			ImGui.PushStyleColor(
				ImGuiCol.Text,
				headerColor);

			ImGui.Text("Garbage Collector");

			ImGui.PopStyleColor();

			ImGui.Text($"Gen 0 Collections: {gen0Collections}");

			ImGui.Text($"Gen 1 Collections: {gen1Collections}");

			ImGui.Text($"Gen 2 Collections: {gen2Collections}");

			ImGui.Separator();

			// Memory graphs
			DrawMemoryGraph();

			ImGui.Separator();

			// Actions
			if (ImGui.Button("Force GC.Collect()"))
			{
				GC.Collect();

				GC.WaitForPendingFinalizers();

				GC.Collect();
			}

			ImGui.SameLine();

#if CLRMD_ENABLED
			if (ImGui.Button("Capture Snapshot"))
			{
				CaptureSnapshot();
			}
			
			if (isCapturingSnapshot)
			{
				ImGui.SameLine();
				ImGui.Text("Capturing...");
			}
#else
			ImGui.TextColored(
				memoryWarningColor,
				"ClrMD not enabled. Define CLRMD_ENABLED.");
#endif
		}

		private void DrawTypesTab()
		{
#if CLRMD_ENABLED
			ImGui.PushStyleColor(ImGuiCol.Text, headerColor);
			ImGui.Text("Type Statistics");
			ImGui.PopStyleColor();
			
			if (ImGui.Button("Refresh Type Stats"))
			{
				RefreshTypeStats();
			}
			
			ImGui.SameLine();
			ImGui.Text($"Total Types: {typeStats.Count}");
			
			ImGui.Separator();
			
			// Table header
			ImGui.PushStyleColor(ImGuiCol.Text, headerColor);
			
			if (ImGui.Selectable($"Type Name{GetSortArrow(TypeSortColumn.Name)}", typeSortColumn == TypeSortColumn.Name))
			{
				ToggleTypeSort(TypeSortColumn.Name);
			}
			
			ImGui.SameLine(350);
			if (ImGui.Selectable($"Count{GetSortArrow(TypeSortColumn.Count)}", typeSortColumn == TypeSortColumn.Count))
			{
				ToggleTypeSort(TypeSortColumn.Count);
			}
			
			ImGui.SameLine(420);
			if (ImGui.Selectable($"Total Size{GetSortArrow(TypeSortColumn.TotalSize)}", typeSortColumn == TypeSortColumn.TotalSize))
			{
				ToggleTypeSort(TypeSortColumn.TotalSize);
			}
			
			ImGui.SameLine(520);
			if (ImGui.Selectable($"Avg Size{GetSortArrow(TypeSortColumn.AverageSize)}", typeSortColumn == TypeSortColumn.AverageSize))
			{
				ToggleTypeSort(TypeSortColumn.AverageSize);
			}
			
			ImGui.PopStyleColor();
			
			ImGui.Separator();
			
			// Scrollable table
			ImGui.BeginChild("TypeStatsTable", new Vector2(0, 0), ImGuiChildFlags.None);
			
			foreach (var stat in typeStats.Take(100)) // Limit to top 100
			{
				ImGui.Text(stat.TypeName);
				ImGui.SameLine(350);
				ImGui.Text($"{stat.Count}");
				ImGui.SameLine(420);
				ImGui.Text($"{FormatBytes(stat.TotalSize)}");
				ImGui.SameLine(520);
				ImGui.Text($"{FormatBytes(stat.AverageSize)}");
			}
			
			ImGui.EndChild();
#else
			ImGui.TextColored(
				memoryWarningColor,
				"ClrMD not enabled.");

			ImGui.Text("To enable type analysis:");

			ImGui.BulletText("Add CLRMD_ENABLED to Scripting Define Symbols");

			ImGui.BulletText("Install Microsoft.Diagnostics.Runtime NuGet package");
#endif
		}

		private void DrawSnapshotsTab()
		{
#if CLRMD_ENABLED
			ImGui.PushStyleColor(ImGuiCol.Text, headerColor);
			ImGui.Text("Memory Snapshots");
			ImGui.PopStyleColor();
			
			if (ImGui.Button("Take Snapshot"))
			{
				CaptureSnapshot();
			}
			
			ImGui.SameLine();
			
			if (ImGui.Button("Clear All"))
			{
				snapshots.Clear();
			}
			
			ImGui.SameLine();
			ImGui.Text($"Total Snapshots: {snapshots.Count}");
			
			ImGui.Separator();
			
			// Snapshot list
			ImGui.BeginChild("SnapshotList", new Vector2(0, 0), ImGuiChildFlags.None);
			
			for (int i = 0; i < snapshots.Count; i++)
			{
				var snapshot = snapshots[i];
				
				ImGui.PushID(i);
				
				ImGui.Text($"[{i}] {snapshot.Name}");
				ImGui.SameLine(250);
				ImGui.Text($"{snapshot.Timestamp:HH:mm:ss}");
				ImGui.SameLine(350);
				ImGui.Text($"{FormatBytes(snapshot.TotalMemory)}");
				ImGui.SameLine(450);
				ImGui.Text($"{snapshot.ObjectCount} objects");
				
				ImGui.SameLine(580);
				if (ImGui.SmallButton("Delete"))
				{
					snapshots.RemoveAt(i);
					i--;
				}
				
				ImGui.PopID();
			}
			
			ImGui.EndChild();
#else
			ImGui.TextColored(
				memoryWarningColor,
				"ClrMD not enabled.");
#endif
		}

		private void DrawMemoryGraph()
		{
			if (memoryHistory.Count == 0)
			{
				return;
			}

			float[] totalArray = memoryHistory.ToArray();

			float[] monoArray = monoHistory.ToArray();

			float totalMin = totalArray.Length > 0
				? totalArray.Min()
				: 0;

			float totalMax = totalArray.Length > 0
				? totalArray.Max()
				: 100;

			float monoMin = monoArray.Length > 0
				? monoArray.Min()
				: 0;

			float monoMax = monoArray.Length > 0
				? monoArray.Max()
				: 100;

			ImGui.Text($"Total Memory (Last 2s) | Min: {totalMin:F1}MB | Max: {totalMax:F1}MB");

			ImGui.PlotLines(
				"##TotalMemory",
				ref totalArray[0],
				totalArray.Length,
				0,
				string.Empty,
				0,
				totalMax * 1.2f,
				new Vector2(
					ImGui
						.GetContentRegionAvail()
						.X,
					60));

			ImGui.Text($"Mono Heap (Last 2s) | Min: {monoMin:F1}MB | Max: {monoMax:F1}MB");

			ImGui.PlotLines(
				"##MonoMemory",
				ref monoArray[0],
				monoArray.Length,
				0,
				string.Empty,
				0,
				monoMax * 1.2f,
				new Vector2(
					ImGui
						.GetContentRegionAvail()
						.X,
					60));
		}

		private void UpdateMemoryStats()
		{
			totalMemory = UnityEngine
				.Profiling
				.Profiler
				.GetTotalAllocatedMemoryLong();

			reservedMemory = UnityEngine
				.Profiling
				.Profiler
				.GetTotalReservedMemoryLong();

			monoMemory = UnityEngine
				.Profiling
				.Profiler
				.GetMonoUsedSizeLong();

			gen0Collections = GC.CollectionCount(0);

			gen1Collections = GC.CollectionCount(1);

			gen2Collections = GC.CollectionCount(2);
		}

#if CLRMD_ENABLED
		private void CaptureSnapshot()
		{
			if (isCapturingSnapshot)
				return;
			
			isCapturingSnapshot = true;
			
			try
			{
				// Attach to current process
				int processId = Process.GetCurrentProcess().Id;
				using DataTarget dataTarget = DataTarget.CreateSnapshotAndAttach(processId);
				
				if (dataTarget.ClrVersions.Length == 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.WARNING)
						.LogWarning("No CLR versions found");

					return;
				}
				
				using ClrRuntime runtime = dataTarget.ClrVersions[0].CreateRuntime();
				
				// Count objects
				int objectCount = 0;
				long totalSize = 0;
				
				foreach (ClrObject obj in runtime.Heap.EnumerateObjects())
				{
					objectCount++;
					totalSize += (long)obj.Size;
				}
				
				// Create snapshot
				snapshots.Add(new SnapshotInfo
				{
					Timestamp = DateTime.Now,
					TotalMemory = totalSize,
					ObjectCount = objectCount,
					Name = $"Snapshot {snapshots.Count + 1}"
				});
				
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Snapshot captured: {objectCount} objects, {FormatBytes(totalSize)}");
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Failed to capture snapshot: {ex.Message}");
			}
			finally
			{
				isCapturingSnapshot = false;
			}
		}
		
		private void RefreshTypeStats()
		{
			typeStats.Clear();
			
			try
			{
				int processId = Process.GetCurrentProcess().Id;
				using DataTarget dataTarget = DataTarget.CreateSnapshotAndAttach(processId);
				
				if (dataTarget.ClrVersions.Length == 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.WARNING)
						.LogWarning("No CLR versions found");
					
					return;
				}
				
				using ClrRuntime runtime = dataTarget.ClrVersions[0].CreateRuntime();
				
				// Group by type
				var typeDictionary = new Dictionary<string, (int count, long size)>();
				
				foreach (ClrObject obj in runtime.Heap.EnumerateObjects())
				{
					if (obj.Type == null)
						continue;
					
					string typeName = obj.Type.Name ?? "Unknown";
					long size = (long)obj.Size;
					
					if (typeDictionary.TryGetValue(typeName, out var existing))
					{
						typeDictionary[typeName] = (existing.count + 1, existing.size + size);
					}
					else
					{
						typeDictionary[typeName] = (1, size);
					}
				}
				
				// Convert to list
				foreach (var kvp in typeDictionary)
				{
					typeStats.Add(new TypeStatistic
					{
						TypeName = kvp.Key,
						Count = kvp.Value.count,
						TotalSize = kvp.Value.size
					});
				}
				
				SortTypeStats();
				
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Type stats refreshed: {typeStats.Count} types");
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Failed to refresh type stats: {ex.Message}");
			}
		}
#else
		private void CaptureSnapshot()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning("ClrMD not enabled. Define CLRMD_ENABLED to use snapshots.");
		}

		private void RefreshTypeStats()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning("ClrMD not enabled. Define CLRMD_ENABLED to use type analysis.");
		}
#endif

		private void ToggleTypeSort(TypeSortColumn column)
		{
			if (typeSortColumn == column)
			{
				typeSortDescending = !typeSortDescending;
			}
			else
			{
				typeSortColumn = column;

				typeSortDescending = true;
			}

			SortTypeStats();
		}

		private void SortTypeStats()
		{
			switch (typeSortColumn)
			{
				case TypeSortColumn.Name:
					typeStats = typeSortDescending
						? typeStats.OrderByDescending(t =>
							t.TypeName).ToList()
						: typeStats.OrderBy(t =>
							t.TypeName).ToList();
					break;

				case TypeSortColumn.Count:
					typeStats = typeSortDescending
						? typeStats.OrderByDescending(t =>
							t.Count).ToList()
						: typeStats.OrderBy(t =>
							t.Count).ToList();
					break;

				case TypeSortColumn.TotalSize:
					typeStats = typeSortDescending
						? typeStats.OrderByDescending(t =>
							t.TotalSize).ToList()
						: typeStats.OrderBy(t =>
							t.TotalSize).ToList();
					break;

				case TypeSortColumn.AverageSize:
					typeStats = typeSortDescending
						? typeStats.OrderByDescending(t =>
							t.AverageSize).ToList()
						: typeStats.OrderBy(t =>
							t.AverageSize).ToList();
					break;
			}
		}

		private string GetSortArrow(TypeSortColumn column)
		{
			if (typeSortColumn != column)
			{
				return string.Empty;
			}

			return typeSortDescending
				? " v"
				: " ^";
		}

		private string FormatBytes(long bytes)
		{
			if (bytes < 1024)
			{
				return $"{bytes} B";
			}
			else if (bytes < 1024 * 1024)
			{
				return $"{bytes / 1024.0:F2} KB";
			}
			else if (bytes < 1024 * 1024 * 1024)
			{
				return $"{bytes / (1024.0 * 1024.0):F2} MB";
			}
			else
			{
				return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
			}
		}
	}
}
