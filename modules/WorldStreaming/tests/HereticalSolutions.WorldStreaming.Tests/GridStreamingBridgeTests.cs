using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Grid;
using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// GridStreamingBridge tests (Stage 4, spec §7/Q9): ChunkedGridMap
	/// residency follows the streamer's desired set (driven by a camera
	/// anchor) instead of GridWorldStreamer's radius logic. Chunks shared
	/// by several resident cells are refcounted.
	/// </summary>
	[TestFixture]
	public class GridStreamingBridgeTests
	{
		// Chunks are 16×16 world units (map chunk size 16 on unit tiles).
		private const float ChunkWorldSize = 16f;

		private sealed class Fixture
		{
			public StreamingManifest Manifest;
			public ChunkedGridMap<int> Map;
			public StreamingScheduler Scheduler;
			public StreamingEvents Events;
			public DesiredSetComputer Computer;
			public DesiredSetResult Output;
			public GridStreamingBridge<int> Bridge;
			public IGridChunkCoverage Coverage;

			/// <summary>Chunks expected resident: union of coverage over all desired cells.</summary>
			public HashSet<ChunkCoordinates> ExpectedChunks(params IStreamingAnchor[] anchors)
			{
				Computer.Compute(
					anchors,
					new ZeroWorldOffsetProvider(),
					Manifest,
					null,
					Output);

				var expected = new HashSet<ChunkCoordinates>();

				var chunkBuffer = new List<ChunkCoordinates>();

				for (int i = 0; i < Output.Candidates.Count; i++)
				{
					CellInterestInfo info = Output.Candidates[i];

					if (!info.Desired)
						continue;

					StreamingCellDescriptor descriptor = info.Descriptor;

					chunkBuffer.Clear();

					Coverage.GetCoveredChunks(in descriptor, chunkBuffer);

					for (int c = 0; c < chunkBuffer.Count; c++)
						expected.Add(chunkBuffer[c]);
				}

				return expected;
			}

			public HashSet<ChunkCoordinates> ResidentChunks()
			{
				var resident = new HashSet<ChunkCoordinates>();

				foreach (ChunkCoordinates chunk in Map.ResidentChunks)
					resident.Add(chunk);

				return resident;
			}
		}

		private static Fixture CreateFixture()
		{
			// Two rows of 16×16 LOD-0 cells over 128×32 world units
			// (exactly one chunk per cell — deterministic chunk mapping).
			var builder = new StreamingManifestBuilder();

			for (int x = 0; x < 8; x++)
			{
				for (int z = 0; z < 2; z++)
				{
					int ordinal = x * 2 + z + 1;

					builder.Add(
						$"cell_{x}_{z}",
						null,
						0,
						new AABB3(
							new Vector3(x * ChunkWorldSize, -1f, z * ChunkWorldSize),
							new Vector3((x + 1) * ChunkWorldSize, 1f, (z + 1) * ChunkWorldSize)),
						1f,
						128,
						new[]
						{
							StreamingTestHelpers.Asset(
								$"geom_{x}_{z}",
								128,
								new AABB3(
									new Vector3(x * ChunkWorldSize, -1f, z * ChunkWorldSize),
									new Vector3((x + 1) * ChunkWorldSize, 1f, (z + 1) * ChunkWorldSize))),
						},
						StreamingCellFlags.None);
				}
			}

			// A wide cell spanning a 3-chunk column band (multi-chunk asset,
			// spec §2.1 — shares chunks with the regular cells).
			builder.Add(
				"cell_wide",
				null,
				0,
				new AABB3(
					new Vector3(2 * ChunkWorldSize, -1f, -0.5f * ChunkWorldSize),
					new Vector3(5 * ChunkWorldSize, 1f, 2.5f * ChunkWorldSize)),
				1f,
				1024,
				new[]
				{
					StreamingTestHelpers.Asset(
						"geom_wide",
						1024,
						new AABB3(
							new Vector3(2 * ChunkWorldSize, -1f, -0.5f * ChunkWorldSize),
							new Vector3(5 * ChunkWorldSize, 1f, 2.5f * ChunkWorldSize))),
				},
				StreamingCellFlags.None);

			StreamingManifest manifest = builder.Build();

			var map = new ChunkedGridMap<int>(16);

			var scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out StreamingEvents events);

			var coverage = new UniformGridChunkCoverage(ChunkWorldSize);

			var bridge = new GridStreamingBridge<int>(
				map,
				manifest,
				events,
				coverage);

			return new Fixture
			{
				Manifest = manifest,
				Map = map,
				Scheduler = scheduler,
				Events = events,
				Computer = new DesiredSetComputer(),
				Output = new DesiredSetResult(),
				Bridge = bridge,
				Coverage = coverage,
			};
		}

		[Test]
		public void Chunks_Follow_CameraAnchor_Residency()
		{
			Fixture f = CreateFixture();

			using (f.Bridge)
			{
				// Camera anchor over the middle of the grid.
				PositionStreamingAnchor anchor = StreamingTestHelpers.RadiusAnchor(
					1,
					new Vector3(4.5f * ChunkWorldSize, 0f, 0.5f * ChunkWorldSize),
					20f,
					40f);

				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				// Grid chunk residency == union of covered chunks of the
				// streamer's desired set.
				CollectionAssert.AreEquivalent(
					f.ExpectedChunks(anchor),
					f.ResidentChunks());

				// Every bridged chunk is Active, not just Loaded.
				foreach (ChunkCoordinates chunk in f.Map.ResidentChunks)
					Assert.AreEqual(ChunkState.Active, f.Map.GetChunkState(chunk));

				int heldWhileNear = f.Bridge.HeldChunkCount;

				Assert.Greater(heldWhileNear, 0);

				// Move the camera anchor far outside the world (position AND
				// volume — the scheduler's hysteresis checks consult both).
				anchor.Position = new Vector3(10000f, 0f, 10000f);
				anchor.Volume = new RadiusShellStreamingVolume(anchor.Position, 20f);

				// Grace period (2 default passes) + hysteresis: nothing
				// unloads immediately.
				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);
				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				Assert.AreEqual(heldWhileNear, f.Bridge.HeldChunkCount);

				// After the grace window the streamer evicts; the bridge
				// follows and releases the chunks.
				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				Assert.AreEqual(0, f.Bridge.HeldChunkCount);
				Assert.AreEqual(0, f.ResidentChunks().Count);
			}
		}

		[Test]
		public void SharedChunks_AreRefCounted_AcrossCells()
		{
			Fixture f = CreateFixture();

			using (f.Bridge)
			{
				// Anchor inside the wide cell's band: the wide cell plus its
				// overlapped regular cells share chunks.
				PositionStreamingAnchor anchor = StreamingTestHelpers.RadiusAnchor(
					1,
					new Vector3(3.5f * ChunkWorldSize, 0f, 0.5f * ChunkWorldSize),
					8f,
					16f);

				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				// The wide cell covers chunk columns 2..4, rows -1..2; the
				// regular cells under it share those chunks → refcount > 1.
				Assert.GreaterOrEqual(
					f.Bridge.GetReferenceCount(new ChunkCoordinates(3, 0)),
					2,
					"Chunk shared by the wide cell and a regular cell must be refcounted");

				int heldBefore = f.Bridge.HeldChunkCount;

				// Narrow the anchor radius: the anchor stays inside the wide
				// cell (distance 0) but the regular cells leave the desired
				// set (anchor is at their edge distance > 8? no — use a
				// position trick instead): shrink to the wide-cell center
				// between chunks so only the wide cell stays desired.
				anchor.Position = new Vector3(3.5f * ChunkWorldSize, 0f, 0.5f * ChunkWorldSize);
				anchor.LoadRadius = 1f;

				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				// The wide cell remains desired (anchor inside its bounds,
				// distance 0 <= 1); regular cells are no longer desired but
				// stay resident through grace — shared chunks survive.
				Assert.AreEqual(heldBefore, f.Bridge.HeldChunkCount);
			}
		}

		[Test]
		public void Bridge_RespectsExistingChunkResidency()
		{
			Fixture f = CreateFixture();

			// Pre-load a chunk outside any cell coverage; the bridge must
			// never release what it does not hold.
			var foreign = new ChunkCoordinates(40, 40);

			f.Map.LoadChunk(foreign);

			using (f.Bridge)
			{
				PositionStreamingAnchor anchor = StreamingTestHelpers.RadiusAnchor(
					1,
					new Vector3(0.5f * ChunkWorldSize, 0f, 0.5f * ChunkWorldSize),
					20f,
					40f);

				StreamingTestHelpers.Pass(f.Scheduler, f.Manifest, f.Computer, f.Output, anchor);

				Assert.IsTrue(f.Map.IsChunkResident(foreign));
				Assert.AreEqual(0, f.Bridge.GetReferenceCount(foreign));
			}

			Assert.IsTrue(f.Map.IsChunkResident(foreign));
		}
	}
}
