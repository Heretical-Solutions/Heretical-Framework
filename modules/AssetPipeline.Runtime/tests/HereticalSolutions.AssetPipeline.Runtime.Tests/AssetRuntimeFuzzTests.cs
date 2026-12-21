using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Differential fuzz (Stage 4): seeded random mount/acquire/release/unmount
	/// sequences (sync + async) over two self-contained archives with internal
	/// dependency DAGs, checked against a simple oracle model (expected refcounts
	/// per guid, expanded through the mounted dependency edges) and against the
	/// integrity checker, which must stay silent throughout. After every
	/// quiescence point (all async handles settled, pump drained) the runtime's
	/// per-guid refcounts must match the oracle exactly.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeFuzzTests
	{
		private const int AssetCountPerArchive = 6;
		private const int OperationsPerSeed = 1200;
		private const int CycleLength = 40;

		private static readonly int[] Seeds = { 1337, 42, 20260929 };

		private sealed class FuzzArchive
		{
			public TestArchive Archive;
			public Guid[] Guids;
			public Guid[][] Edges; // per asset index: indices of dependencies (acyclic)
			public bool Mounted;
		}

		private sealed class PendingAsync
		{
			public IAsyncAssetRef<byte[]> Handle;
			public Guid Guid;
			public bool Canceled;
		}

		[Test]
		public void Fuzz_Seed1337_StaysConsistent()
		{
			RunFuzz(Seeds[0]);
		}

		[Test]
		public void Fuzz_Seed42_StaysConsistent()
		{
			RunFuzz(Seeds[1]);
		}

		[Test]
		public void Fuzz_Seed20260929_StaysConsistent()
		{
			RunFuzz(Seeds[2]);
		}

		private static void RunFuzz(int seed)
		{
			Random random = new Random(seed);

			AssetRuntime runtime = new AssetRuntime();
			RuntimeIntegrityChecker checker = new RuntimeIntegrityChecker(runtime);

			FuzzArchive[] archives = { BuildArchive(seed, 0), BuildArchive(seed, 1) };

			// Oracle state: guids with a live lease this driver accounts for.
			Dictionary<Guid, int> expectedRoots = new Dictionary<Guid, int>();

			// Live sync leases (guids of disposed refs removed).
			List<KeyValuePair<Guid, IAssetRef<byte[]>>> syncRefs
				= new List<KeyValuePair<Guid, IAssetRef<byte[]>>>();

			List<PendingAsync> pending = new List<PendingAsync>();

			int settledSinceCheck = 0;

			for (int op = 0; op < OperationsPerSeed; op++)
			{
				int roll = random.Next(20);

				if (roll < 5)
				{
					// ---- sync acquire ----
					FuzzArchive archive = PickMounted(random, archives);

					if (archive != null)
					{
						Guid guid = archive.Guids[random.Next(archive.Guids.Length)];

						IAssetRef<byte[]> reference = runtime.Acquire<byte[]>(guid);

						Assert.IsNotNull(reference, "Acquire of a mounted asset must succeed.");

						Increment(expectedRoots, guid);

						syncRefs.Add(new KeyValuePair<Guid, IAssetRef<byte[]>>(guid, reference));
					}
				}
				else if (roll < 8)
				{
					// ---- async acquire ----
					FuzzArchive archive = PickMounted(random, archives);

					if (archive != null)
					{
						Guid guid = archive.Guids[random.Next(archive.Guids.Length)];

						IAsyncAssetRef<byte[]> handle = runtime.AcquireAsync<byte[]>(guid);

						Assert.IsNotNull(handle);

						pending.Add(new PendingAsync { Handle = handle, Guid = guid });
					}
				}
				else if (roll < 11)
				{
					// ---- release a sync ref ----
					if (syncRefs.Count > 0)
					{
						int index = random.Next(syncRefs.Count);

						syncRefs[index].Value.Dispose();

						Decrement(expectedRoots, syncRefs[index].Key);

						syncRefs.RemoveAt(index);
					}
				}
				else if (roll < 13)
				{
					// ---- cancel or dispose a pending async handle ----
					if (pending.Count > 0)
					{
						int index = random.Next(pending.Count);

						PendingAsync entry = pending[index];

						if (random.Next(2) == 0)
							entry.Handle.Cancel();
						else
							entry.Handle.Dispose();

						entry.Canceled = true;
					}
				}
				else if (roll < 15)
				{
					// ---- drain pending async handles (settle them) ----
					SettlePending(runtime, pending, expectedRoots, syncRefs);
				}
				else if (roll < 16)
				{
					// ---- unmount + remount a clean archive ----
					FuzzArchive archive = archives[random.Next(archives.Length)];

					if (archive.Mounted)
					{
						// Release everything this driver still holds on the archive.
						for (int i = syncRefs.Count - 1; i >= 0; i--)
						{
							if (IndexOfGuid(archive, syncRefs[i].Key) < 0)
								continue;

							syncRefs[i].Value.Dispose();
							Decrement(expectedRoots, syncRefs[i].Key);
							syncRefs.RemoveAt(i);
						}

						for (int i = 0; i < pending.Count; i++)
						{
							if (IndexOfGuid(archive, pending[i].Guid) >= 0 && !pending[i].Canceled)
							{
								pending[i].Handle.Cancel();
								pending[i].Canceled = true;
							}
						}

						SettlePending(runtime, pending, expectedRoots, syncRefs);

						UnmountResult result = runtime.Unmount(archive.Archive);

						Assert.IsTrue(result.Success,
							"Unmount after releasing every held ref must succeed: " + result);

						archive.Mounted = false;
					}
					else
					{
						Assert.IsTrue(runtime.Mount(archive.Archive),
							"Remount of an unmounted archive must succeed.");

						archive.Mounted = true;
					}
				}
				else
				{
					// ---- pump a few ticks ----
					runtime.TickAsyncCompletions();
				}

				// Periodic quiescence + full comparison against the oracle.
				if (++settledSinceCheck >= CycleLength)
				{
					settledSinceCheck = 0;

					SettlePending(runtime, pending, expectedRoots, syncRefs);

					AssertIntegritySilent(checker, seed, op);

					AssertOracleMatches(runtime, archives, expectedRoots, seed, op);
				}
			}

			// Final quiescence: release everything, drain, verify.
			for (int i = 0; i < pending.Count; i++)
			{
				if (!pending[i].Canceled)
				{
					pending[i].Handle.Cancel();
					pending[i].Canceled = true;
				}
			}

			SettlePending(runtime, pending, expectedRoots, syncRefs);

			for (int i = 0; i < syncRefs.Count; i++)
			{
				syncRefs[i].Value.Dispose();
				Decrement(expectedRoots, syncRefs[i].Key);
			}

			syncRefs.Clear();

			runtime.TickAsyncCompletions();

			AssertIntegritySilent(checker, seed, OperationsPerSeed);
			AssertOracleMatches(runtime, archives, expectedRoots, seed, OperationsPerSeed);

			Assert.AreEqual(0, expectedRoots.Count,
				"Every lease must be released at the end of the run.");
		}

		// ------------------------------------------------------------
		// Driver helpers
		// ------------------------------------------------------------

		private static FuzzArchive BuildArchive(int seed, int archiveIndex)
		{
			Guid[] guids = new Guid[AssetCountPerArchive];
			Dictionary<Guid, byte[]> payloads = new Dictionary<Guid, byte[]>();
			ArchiveEntry[] entries = new ArchiveEntry[AssetCountPerArchive];
			Guid[][] edges = new Guid[AssetCountPerArchive][];

			for (int i = 0; i < AssetCountPerArchive; i++)
			{
				guids[i] = ArchiveTestHelpers.DeterministicGuid(seed * 1000 + archiveIndex * 100 + i);

				byte[] payload = ArchiveTestHelpers.DeterministicBytes(
					32 + ((seed + archiveIndex * 7 + i * 13) % 96),
					(ulong)(seed + i));

				payloads[guids[i]] = payload;

				entries[i] = RuntimeTestHelpers.MakeEntry(
					guids[i],
					"fuzz-" + archiveIndex + "-" + i,
					"Raw",
					AssetLinkTags.VFSLink,
					"fuzz-" + archiveIndex + "-" + i + ".bin",
					payload);
			}

			// Acyclic DAG: asset i may depend on assets with a LOWER index.
			List<DependencyEdge> dependencyEdges = new List<DependencyEdge>();

			for (int i = 0; i < AssetCountPerArchive; i++)
			{
				List<Guid> deps = new List<Guid>();

				for (int d = 0; d < i; d++)
				{
					if (((seed >> (i + d)) & 1) == 1)
						deps.Add(guids[d]);
				}

				edges[i] = deps.ToArray();

				if (deps.Count > 0)
					dependencyEdges.Add(new DependencyEdge(guids[i], edges[i]));
			}

			TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"fuzz-archive-" + seed + "-" + archiveIndex,
				entries,
				payloads,
				null,
				dependencyEdges.ToArray());

			return new FuzzArchive
			{
				Archive = archive,
				Guids = guids,
				Edges = edges,
				Mounted = false,
			};
		}

		private static FuzzArchive PickMounted(Random random, FuzzArchive[] archives)
		{
			int mountedCount = 0;

			for (int i = 0; i < archives.Length; i++)
			{
				if (archives[i].Mounted)
					mountedCount++;
			}

			if (mountedCount == 0)
				return null;

			int pick = random.Next(mountedCount);

			for (int i = 0; i < archives.Length; i++)
			{
				if (!archives[i].Mounted)
					continue;

				if (pick-- == 0)
					return archives[i];
			}

			return null;
		}

		/// <summary>
		/// Drains every pending handle to a terminal state (pumping + waiting),
		/// then folds completed transfers into the oracle. Cancelled handles are
		/// skipped: their lease (if any) was released by the handle itself.
		/// </summary>
		private static void SettlePending(
			AssetRuntime runtime,
			List<PendingAsync> pending,
			Dictionary<Guid, int> expectedRoots,
			List<KeyValuePair<Guid, IAssetRef<byte[]>>> syncRefs)
		{
			for (int i = 0; i < pending.Count; i++)
			{
				PendingAsync entry = pending[i];

				IAsyncAssetRef<byte[]> handle = entry.Handle;

				for (int tick = 0; tick < 10000; tick++)
				{
					runtime.TickAsyncCompletions();

					if (handle.IsCompleted || handle.IsCanceled || handle.Error != null)
						break;

					System.Threading.Thread.Sleep(1);
				}

				Assert.IsTrue(
					handle.IsCompleted || handle.IsCanceled || handle.Error != null,
					"Async handle never reached a terminal state. Error: " + handle.Error);

				Assert.IsNull(handle.Error,
					"Fuzz loads must not fault (raw bytes over in-memory archives). Error: " + handle.Error);

				if (entry.Canceled)
				{
					// The cancel released any lease the completion raced in with.
					Assert.IsTrue(handle.IsCanceled);
					continue;
				}

				if (handle.IsCompleted)
				{
					IAssetRef<byte[]> transferred = handle.Result();

					Increment(expectedRoots, entry.Guid);

					syncRefs.Add(new KeyValuePair<Guid, IAssetRef<byte[]>>(entry.Guid, transferred));
				}
			}

			pending.Clear();
		}

		private static void AssertIntegritySilent(RuntimeIntegrityChecker checker, int seed, int op)
		{
			string[] violations;

			bool healthy = checker.Verify(out violations);

			Assert.IsTrue(healthy,
				"Integrity violation(s) at seed " + seed + ", op " + op + ": "
				+ string.Join(" | ", violations));
		}

		/// <summary>
		/// Oracle comparison: expected per-guid refcounts are the driver's live
		/// root leases expanded through the mounted dependency edges (visited-set
		/// semantics, mirroring the runtime's transitive acquire).
		/// </summary>
		private static void AssertOracleMatches(
			AssetRuntime runtime,
			FuzzArchive[] archives,
			Dictionary<Guid, int> expectedRoots,
			int seed,
			int op)
		{
			Dictionary<Guid, int> expected = new Dictionary<Guid, int>();

			Stack<Guid> walk = new Stack<Guid>();
			HashSet<Guid> visited = new HashSet<Guid>();

			foreach (KeyValuePair<Guid, int> root in expectedRoots)
			{
				walk.Clear();
				visited.Clear();

				walk.Push(root.Key);
				visited.Add(root.Key);

				while (walk.Count > 0)
				{
					Guid current = walk.Pop();

					for (int n = 0; n < root.Value; n++)
						Increment(expected, current);

					Guid[] edges = FindEdges(archives, current);

					if (edges == null)
						continue;

					for (int i = 0; i < edges.Length; i++)
					{
						if (visited.Add(edges[i]))
							walk.Push(edges[i]);
					}
				}
			}

			foreach (FuzzArchive archive in archives)
			{
				for (int i = 0; i < archive.Guids.Length; i++)
				{
					Guid guid = archive.Guids[i];

					IAssetRecord record;

					if (!archive.Mounted)
					{
						Assert.IsFalse(runtime.TryGet(guid, out record),
							"Unmounted guid " + guid.ToString("N") + " must not resolve (seed "
							+ seed + ", op " + op + ").");
						continue;
					}

					Assert.IsTrue(runtime.TryGet(guid, out record),
						"Mounted guid " + guid.ToString("N") + " must resolve (seed "
						+ seed + ", op " + op + ").");

					int expectedCount;

					expected.TryGetValue(guid, out expectedCount);

					Assert.AreEqual(expectedCount, record.ActiveReferenceCount,
						"Refcount mismatch for '" + record.Name + "' (" + guid.ToString("N")
						+ ") at seed " + seed + ", op " + op + ".");

					Assert.AreEqual(expectedCount > 0, record.IsLoaded,
						"Loaded-flag mismatch for '" + record.Name + "' (" + guid.ToString("N")
						+ ") at seed " + seed + ", op " + op + ".");
				}
			}
		}

		private static Guid[] FindEdges(FuzzArchive[] archives, Guid guid)
		{
			for (int a = 0; a < archives.Length; a++)
			{
				if (!archives[a].Mounted)
					continue;

				int index = IndexOfGuid(archives[a], guid);

				if (index >= 0)
					return archives[a].Edges[index];
			}

			return null;
		}

		private static int IndexOfGuid(FuzzArchive archive, Guid guid)
		{
			for (int i = 0; i < archive.Guids.Length; i++)
			{
				if (archive.Guids[i] == guid)
					return i;
			}

			return -1;
		}

		private static void Increment(Dictionary<Guid, int> map, Guid guid)
		{
			int count;

			map.TryGetValue(guid, out count);

			map[guid] = count + 1;
		}

		private static void Decrement(Dictionary<Guid, int> map, Guid guid)
		{
			int count;

			if (!map.TryGetValue(guid, out count))
				return;

			if (count <= 1)
				map.Remove(guid);
			else
				map[guid] = count - 1;
		}
	}
}
