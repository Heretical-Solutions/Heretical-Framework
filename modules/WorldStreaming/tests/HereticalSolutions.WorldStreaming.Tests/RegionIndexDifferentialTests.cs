using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Region-index differential tests (Stage 4): the LooseOctree and
	/// StaticBVH broadphase paths of <see cref="DesiredSetComputer"/> must
	/// agree exactly with the linear scan (broadphase consistency, spec
	/// §4.3 step 1), on seeded randomized manifests and anchors.
	/// </summary>
	[TestFixture]
	public class RegionIndexDifferentialTests
	{
		private sealed class CollectVisitor
			: ISpatialQueryVisitor<StreamingCellId, AABB3, Vector3>
		{
			public List<StreamingCellId> Results = new List<StreamingCellId>();

			public bool Visit(StreamingCellId value, in AABB3 bounds)
			{
				Results.Add(value);
				return true;
			}
		}

		private static StreamingManifest RandomManifest(Random rng, int cellCount, float extent)
		{
			var cells = new StreamingCellDescriptor[cellCount];

			for (int i = 0; i < cellCount; i++)
			{
				var center = new Vector3(
					(float)(rng.NextDouble() * 2.0 - 1.0) * extent,
					(float)(rng.NextDouble() * 2.0 - 1.0) * extent * 0.25f,
					(float)(rng.NextDouble() * 2.0 - 1.0) * extent);

				float half = 0.5f + (float)rng.NextDouble() * 8f;

				cells[i] = StreamingTestHelpers.Cell(
					i + 1,
					center,
					half,
					1024,
					// Sprinkle interior cells through the fixture.
					rng.Next(8) == 0 ? StreamingCellFlags.Interior : StreamingCellFlags.None);
			}

			return StreamingTestHelpers.Manifest(cells);
		}

		private static Vector3 RandomPoint(Random rng, float extent)
		{
			return new Vector3(
				(float)(rng.NextDouble() * 2.0 - 1.0) * extent,
				0f,
				(float)(rng.NextDouble() * 2.0 - 1.0) * extent);
		}

		private static SortedDictionary<int, StreamingCellId> QuerySet(
			ISpatialIndex<StreamingCellId, AABB3, Vector3> index,
			in AABB3 envelope)
		{
			var visitor = new CollectVisitor();

			index.Query(in envelope, ref visitor);

			var set = new SortedDictionary<int, StreamingCellId>();

			for (int i = 0; i < visitor.Results.Count; i++)
				set[visitor.Results[i].Ordinal] = visitor.Results[i];

			return set;
		}

		private static void AssertSameCandidates(
			DesiredSetResult a,
			DesiredSetResult b,
			string subject)
		{
			var byOrdinal = new SortedDictionary<int, CellInterestInfo>();

			for (int i = 0; i < a.Candidates.Count; i++)
				byOrdinal[a.Candidates[i].Descriptor.Id.Ordinal] = a.Candidates[i];

			var otherByOrdinal = new SortedDictionary<int, CellInterestInfo>();

			for (int i = 0; i < b.Candidates.Count; i++)
				otherByOrdinal[b.Candidates[i].Descriptor.Id.Ordinal] = b.Candidates[i];

			Assert.AreEqual(
				byOrdinal.Count,
				otherByOrdinal.Count,
				$"{subject}: candidate count differs");

			foreach (KeyValuePair<int, CellInterestInfo> pair in byOrdinal)
			{
				Assert.IsTrue(
					otherByOrdinal.ContainsKey(pair.Key),
					$"{subject}: candidate {pair.Key} missing");

				CellInterestInfo x = pair.Value;
				CellInterestInfo y = otherByOrdinal[pair.Key];

				Assert.AreEqual(x.Desired, y.Desired, $"{subject}: Desired differs for {pair.Value.Descriptor.Id}");
				Assert.AreEqual(x.Visible, y.Visible, $"{subject}: Visible differs for {pair.Value.Descriptor.Id}");
				Assert.AreEqual(x.MinDistance, y.MinDistance, $"{subject}: MinDistance differs for {pair.Value.Descriptor.Id}");
			}
		}

		[Test]
		public void Broadphase_Octree_And_StaticBVH_Agree_With_Linear_Scan()
		{
			var rng = new Random(0x5EED);

			StreamingManifest manifest = RandomManifest(rng, 200, 500f);

			ISpatialIndex<StreamingCellId, AABB3, Vector3> octree =
				manifest.BuildRegionIndex(StreamingRegionIndexBackend.LooseOctree);

			ISpatialIndex<StreamingCellId, AABB3, Vector3> bvh =
				manifest.BuildRegionIndex(StreamingRegionIndexBackend.StaticBVH);

			Assert.AreEqual(manifest.CellCount, octree.Count);
			Assert.AreEqual(manifest.CellCount, bvh.Count);

			for (int trial = 0; trial < 64; trial++)
			{
				Vector3 a = RandomPoint(rng, 500f);
				Vector3 b = RandomPoint(rng, 500f);

				var envelope = new AABB3(
					Vector3.Min(a, b) - new Vector3(50f),
					Vector3.Max(a, b) + new Vector3(50f));

				var linear = new SortedDictionary<int, StreamingCellId>();

				foreach (StreamingCellDescriptor descriptor in manifest.All)
					if (descriptor.Bounds.Intersects(in envelope))
						linear[descriptor.Id.Ordinal] = descriptor.Id;

				Assert.AreEqual(
					linear,
					QuerySet(octree, in envelope),
					$"LooseOctree broadphase diverges from linear scan (trial {trial})");

				Assert.AreEqual(
					linear,
					QuerySet(bvh, in envelope),
					$"StaticBVH broadphase diverges from linear scan (trial {trial})");
			}
		}

		[Test]
		public void DesiredSet_Indexed_And_Linear_Paths_Agree_Seeded()
		{
			var rng = new Random(0xC0FFEE);

			StreamingManifest manifest = RandomManifest(rng, 150, 400f);

			ISpatialIndex<StreamingCellId, AABB3, Vector3> octree =
				manifest.BuildRegionIndex(StreamingRegionIndexBackend.LooseOctree);

			ISpatialIndex<StreamingCellId, AABB3, Vector3> bvh =
				manifest.BuildRegionIndex(StreamingRegionIndexBackend.StaticBVH);

			var computer = new DesiredSetComputer();

			var linearOut = new DesiredSetResult();
			var octreeOut = new DesiredSetResult();
			var bvhOut = new DesiredSetResult();

			var offset = new ZeroWorldOffsetProvider();

			for (int trial = 0; trial < 32; trial++)
			{
				// 1-3 anchors with radius-shell volumes.
				int anchorCount = 1 + rng.Next(3);

				var anchors = new IStreamingAnchor[anchorCount];

				for (int a = 0; a < anchorCount; a++)
				{
					float loadRadius = 20f + (float)rng.NextDouble() * 80f;

					anchors[a] = StreamingTestHelpers.RadiusAnchor(
						a + 1,
						RandomPoint(rng, 400f),
						loadRadius,
						loadRadius * 1.5f);
				}

				computer.Compute(anchors, offset, manifest, null, linearOut);
				computer.Compute(anchors, offset, manifest, octree, octreeOut);
				computer.Compute(anchors, offset, manifest, bvh, bvhOut);

				AssertSameCandidates(linearOut, octreeOut, $"octree trial {trial}");
				AssertSameCandidates(linearOut, bvhOut, $"bvh trial {trial}");

				Assert.AreEqual(
					linearOut.DesiredCount,
					octreeOut.DesiredCount,
					$"octree trial {trial}: desired count differs");

				Assert.AreEqual(
					linearOut.DesiredCount,
					bvhOut.DesiredCount,
					$"bvh trial {trial}: desired count differs");
			}
		}

		[Test]
		public void BuildRegionIndex_Default_IsLooseOctree()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f));

			Assert.IsInstanceOf<LooseOctree3D<StreamingCellId>>(
				manifest.BuildRegionIndex());

			Assert.IsInstanceOf<StaticBVH<StreamingCellId, AABB3, Vector3, AABB3Ops>>(
				manifest.BuildRegionIndex(StreamingRegionIndexBackend.StaticBVH));
		}
	}
}
