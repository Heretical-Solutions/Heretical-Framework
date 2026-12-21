using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Memory.Tests
{
	/// <summary>
	/// Behavior tests for the engine-independent memory profiler. The garbage
	/// collection counters, snapshot capture, snapshot comparison, and the
	/// documented heap-walk degradations are exercised against real .NET 10 GC
	/// behavior.
	/// </summary>
	[TestFixture]
	public class MemoryProfilerTests
	{
		[Test]
		public void CurrentStats_AllocationCounterIsTheGcCounterValue()
		{
			var profiler = new MemoryProfiler();

			long directBefore = GC.GetTotalAllocatedBytes();
			long reported = profiler.CurrentStats.TotalAllocatedBytes;
			long directAfter = GC.GetTotalAllocatedBytes();

			Assert.GreaterOrEqual(reported, directBefore, "The reported value must be the live GC counter, never below it.");
			Assert.LessOrEqual(reported, directAfter, "The reported value must be the live GC counter, never above it.");
		}

		[Test]
		public void CurrentStats_AllocationCounterGrowsWithAllocations()
		{
			var profiler = new MemoryProfiler();

			long before = profiler.CurrentStats.TotalAllocatedBytes;
			var payload = new byte[16 * 1024 * 1024];
			long after = profiler.CurrentStats.TotalAllocatedBytes;

			Assert.Greater(after, before, "The allocation counter must grow with real allocations.");

			GC.KeepAlive(payload);
		}

		[Test]
		public void CurrentStats_CollectionCountersAdvanceOnFullCollect()
		{
			var profiler = new MemoryProfiler();

			MemoryStats before = profiler.CurrentStats;
			GC.Collect();
			GC.WaitForPendingFinalizers();
			MemoryStats after = profiler.CurrentStats;

			Assert.GreaterOrEqual(after.Gen0Collections, before.Gen0Collections + 1);
			Assert.GreaterOrEqual(after.Gen1Collections, before.Gen1Collections + 1);
			Assert.GreaterOrEqual(after.Gen2Collections, before.Gen2Collections + 1);
		}

		[Test]
		public void CurrentStats_Gen0CounterAdvancesUnderAllocationChurn()
		{
			var profiler = new MemoryProfiler();

			int before = profiler.CurrentStats.Gen0Collections;
			var retained = new List<byte[]>();
			for (int i = 0; i < 4096; i++)
				retained.Add(new byte[4096]);
			int after = profiler.CurrentStats.Gen0Collections;

			Assert.Greater(after, before, "Sustained allocation churn must trigger at least one Gen 0 collection.");

			GC.KeepAlive(retained);
		}

		[Test]
		public void CurrentStats_ReservedBytesReportsZeroWithoutABclSource()
		{
			var profiler = new MemoryProfiler();

			Assert.AreEqual(0, profiler.CurrentStats.TotalReservedBytes);
		}

		[Test]
		public void CurrentStats_MonoHeapBytesReportsManagedHeapBytes()
		{
			var profiler = new MemoryProfiler();

			Assert.Greater(profiler.CurrentStats.MonoHeapBytes, 0L);
		}

		[Test]
		public void CaptureSnapshot_WithoutName_UsesSequentialDefaultNames()
		{
			var profiler = new MemoryProfiler();

			MemorySnapshot first = profiler.CaptureSnapshot();
			MemorySnapshot second = profiler.CaptureSnapshot();

			Assert.AreEqual("Snapshot 1", first.Name);
			Assert.AreEqual("Snapshot 2", second.Name);
		}

		[Test]
		public void CaptureSnapshot_WithName_PreservesNameAndUtcTimestamp()
		{
			var profiler = new MemoryProfiler();

			MemorySnapshot snapshot = profiler.CaptureSnapshot("before-work");

			Assert.AreEqual("before-work", snapshot.Name);
			Assert.AreEqual(DateTimeKind.Utc, snapshot.Timestamp.Kind);
			Assert.LessOrEqual(snapshot.Timestamp, DateTime.UtcNow);
		}

		[Test]
		public void CaptureSnapshot_RecordsStatsAndHeapBytesWithZeroObjectCount()
		{
			var profiler = new MemoryProfiler();

			long allocatedBefore = profiler.CurrentStats.TotalAllocatedBytes;
			MemorySnapshot snapshot = profiler.CaptureSnapshot();

			Assert.GreaterOrEqual(snapshot.Stats.TotalAllocatedBytes, allocatedBefore);
			Assert.Greater(snapshot.TotalHeapBytes, 0L);
			Assert.AreEqual(snapshot.Stats.MonoHeapBytes, snapshot.TotalHeapBytes);
			Assert.AreEqual(0, snapshot.ObjectCount);
		}

		[Test]
		public void Snapshots_AccumulatesInCaptureOrder()
		{
			var profiler = new MemoryProfiler();

			profiler.CaptureSnapshot("a");
			profiler.CaptureSnapshot("b");
			profiler.CaptureSnapshot("c");

			IReadOnlyList<MemorySnapshot> snapshots = profiler.Snapshots;

			Assert.AreEqual(3, snapshots.Count);
			Assert.AreEqual("a", snapshots[0].Name);
			Assert.AreEqual("b", snapshots[1].Name);
			Assert.AreEqual("c", snapshots[2].Name);
			Assert.LessOrEqual(snapshots[0].Timestamp, snapshots[1].Timestamp);
			Assert.LessOrEqual(snapshots[1].Timestamp, snapshots[2].Timestamp);
		}

		[Test]
		public void Snapshots_ReturnsAnIndependentCopy()
		{
			var profiler = new MemoryProfiler();

			profiler.CaptureSnapshot("first");
			IReadOnlyList<MemorySnapshot> captured = profiler.Snapshots;

			profiler.CaptureSnapshot("second");
			profiler.CaptureSnapshot("third");

			Assert.AreEqual(1, captured.Count, "A previously returned list must not grow with later captures.");
			Assert.AreEqual(3, profiler.Snapshots.Count);
		}

		[Test]
		public void CompareSnapshots_ComputesExactFieldDeltasAndElapsed()
		{
			var profiler = new MemoryProfiler();
			DateTime start = new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);

			var baseline = new MemorySnapshot
			{
				Name = "baseline",
				Timestamp = start,
				TotalHeapBytes = 1000,
				ObjectCount = 10,
				Stats = new MemoryStats
				{
					TotalAllocatedBytes = 2000,
					TotalReservedBytes = 0,
					MonoHeapBytes = 500,
					Gen0Collections = 1,
					Gen1Collections = 0,
					Gen2Collections = 0,
				},
			};

			var compared = new MemorySnapshot
			{
				Name = "compared",
				Timestamp = start.AddSeconds(3),
				TotalHeapBytes = 1500,
				ObjectCount = 7,
				Stats = new MemoryStats
				{
					TotalAllocatedBytes = 4000,
					TotalReservedBytes = 0,
					MonoHeapBytes = 400,
					Gen0Collections = 3,
					Gen1Collections = 1,
					Gen2Collections = 0,
				},
			};

			MemorySnapshotDiff diff = profiler.CompareSnapshots(baseline, compared);

			Assert.AreEqual(500, diff.HeapBytesDelta);
			Assert.AreEqual(-3, diff.ObjectCountDelta);
			Assert.AreEqual(-100, diff.MonoHeapBytesDelta);
			Assert.AreEqual(TimeSpan.FromSeconds(3), diff.Elapsed);

			MemorySnapshotDiff zero = profiler.CompareSnapshots(baseline, baseline);

			Assert.AreEqual(0, zero.HeapBytesDelta);
			Assert.AreEqual(0, zero.ObjectCountDelta);
			Assert.AreEqual(0, zero.MonoHeapBytesDelta);
			Assert.AreEqual(TimeSpan.Zero, zero.Elapsed);
		}

		[Test]
		public void CompareSnapshots_OnCapturedSnapshots_MatchesFieldArithmetic()
		{
			var profiler = new MemoryProfiler();

			MemorySnapshot baseline = profiler.CaptureSnapshot("baseline");
			var payload = new byte[4 * 1024 * 1024];
			MemorySnapshot compared = profiler.CaptureSnapshot("compared");

			MemorySnapshotDiff diff = profiler.CompareSnapshots(baseline, compared);

			Assert.AreEqual(
				compared.TotalHeapBytes - baseline.TotalHeapBytes,
				diff.HeapBytesDelta);
			Assert.AreEqual(
				compared.ObjectCount - baseline.ObjectCount,
				diff.ObjectCountDelta);
			Assert.AreEqual(
				compared.Stats.MonoHeapBytes - baseline.Stats.MonoHeapBytes,
				diff.MonoHeapBytesDelta);
			Assert.GreaterOrEqual(diff.Elapsed, TimeSpan.Zero);

			GC.KeepAlive(payload);
		}

		[Test]
		public void GetTypeStatistics_DegradesToEmptyWithoutAHeapWalk()
		{
			var profiler = new MemoryProfiler();

			IReadOnlyList<TypeStatistic> statistics = profiler.GetTypeStatistics();

			Assert.IsNotNull(statistics);
			Assert.AreEqual(0, statistics.Count);
		}

		[Test]
		public void CaptureSnapshot_FromConcurrentThreads_CapturesEverySnapshot()
		{
			var profiler = new MemoryProfiler();

			Parallel.For(
				0,
				8,
				_ =>
				{
					for (int i = 0; i < 5; i++)
						profiler.CaptureSnapshot();
				});

			IReadOnlyList<MemorySnapshot> snapshots = profiler.Snapshots;

			Assert.AreEqual(40, snapshots.Count);

			var names = new HashSet<string>();
			foreach (MemorySnapshot snapshot in snapshots)
			{
				Assert.IsTrue(names.Add(snapshot.Name), "Every capture must receive a unique default name.");
				Assert.AreEqual(DateTimeKind.Utc, snapshot.Timestamp.Kind);
			}
		}
	}
}