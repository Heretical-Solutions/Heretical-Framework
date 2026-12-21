using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Desired-set computation tests (Stage 3): volume ∪ radius queries,
	/// interior suppression (Q5), world-offset seam (§11), determinism.
	/// </summary>
	[TestFixture]
	public class DesiredSetComputerTests
	{
		private static bool IsDesired(DesiredSetResult result, int ordinal)
		{
			return result.IsDesired(new StreamingCellId(ordinal));
		}

		private static int DesiredOrdinals(DesiredSetResult result, List<int> destination)
		{
			destination.Clear();

			List<CellInterestInfo> candidates = result.Candidates;

			for (int i = 0; i < candidates.Count; i++)
				if (candidates[i].Desired)
					destination.Add(candidates[i].Descriptor.Id.Ordinal);

			destination.Sort();

			return destination.Count;
		}

		[Test]
		public void Compute_RadiusQuery_DesiresNearCells()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(30f, 0f, 0f), 5f),
				StreamingTestHelpers.Cell(3, new Vector3(200f, 0f, 0f), 5f));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 15f);

			computer.Compute(
				new IStreamingAnchor[] { anchor },
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			Assert.IsTrue(IsDesired(output, 1));
			Assert.IsFalse(IsDesired(output, 2));
			Assert.IsFalse(IsDesired(output, 3));
		}

		[Test]
		public void Compute_VolumeQuery_DesiresIntersectingCells()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(100f, 0f, 0f), 5f));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Volume-only anchor: zero radii, sphere volume.
			var anchor = new PositionStreamingAnchor(
				1,
				Vector3.Zero,
				new RadiusShellStreamingVolume(new Vector3(1f, 0f, 0f), 4f),
				0f,
				0f);

			computer.Compute(
				new IStreamingAnchor[] { anchor },
				new ZeroWorldOffsetProvider(),
				manifest,
				manifest.BuildRegionIndex(),
				output);

			Assert.IsTrue(IsDesired(output, 1));
			Assert.IsFalse(IsDesired(output, 2));
		}

		[Test]
		public void Compute_MultipleAnchors_UnionOfInterests()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(100f, 0f, 0f), 5f),
				StreamingTestHelpers.Cell(3, new Vector3(500f, 0f, 0f), 5f));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor a =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 15f);
			PositionStreamingAnchor b =
				StreamingTestHelpers.BareAnchor(2, new Vector3(100f, 0f, 0f), 10f, 15f);

			computer.Compute(
				new IStreamingAnchor[] { a, b },
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			Assert.IsTrue(IsDesired(output, 1));
			Assert.IsTrue(IsDesired(output, 2));
			Assert.IsFalse(IsDesired(output, 3));
		}

		[Test]
		public void Compute_InteriorCell_OnlyDesiredWhenAnchorInside()
		{
			var interiorCell = StreamingTestHelpers.Cell(
				1, new Vector3(50f, 0f, 0f), 10f,
				flags: StreamingCellFlags.Interior);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(interiorCell);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Exterior anchor close to the interior's bounds: suppressed.
			PositionStreamingAnchor outside =
				StreamingTestHelpers.BareAnchor(1, new Vector3(35f, 0f, 0f), 50f, 60f);

			computer.Compute(
				new IStreamingAnchor[] { outside },
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			Assert.IsFalse(IsDesired(output, 1));

			// Interior anchor: inside the interior cell's bounds.
			PositionStreamingAnchor inside =
				StreamingTestHelpers.BareAnchor(1, new Vector3(50f, 0f, 0f), 5f, 8f);

			computer.Compute(
				new IStreamingAnchor[] { inside },
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			Assert.IsTrue(IsDesired(output, 1));
		}

		[Test]
		public void Compute_IsDeterministic()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(30f, 0f, 0f), 5f),
				StreamingTestHelpers.Cell(3, new Vector3(12f, 0f, 0f), 5f));

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 15f, 20f);

			var first = new List<int>();
			var second = new List<int>();

			var computer = new DesiredSetComputer();

			var outputA = new DesiredSetResult();
			computer.Compute(new IStreamingAnchor[] { anchor }, new ZeroWorldOffsetProvider(), manifest, null, outputA);
			DesiredOrdinals(outputA, first);

			var outputB = new DesiredSetResult();
			computer.Compute(new IStreamingAnchor[] { anchor }, new ZeroWorldOffsetProvider(), manifest, null, outputB);
			DesiredOrdinals(outputB, second);

			CollectionAssert.AreEqual(first, second);
		}

		[Test]
		public void Compute_NoAnchors_EmptyDesiredSet()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			computer.Compute(
				new IStreamingAnchor[0],
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			Assert.AreEqual(0, output.DesiredCount);
			Assert.AreEqual(0, output.Candidates.Count);
		}

		[Test]
		public void Compute_WorldOffset_TranslatesQueries()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(100f, 0f, 0f), 5f));

			var offset = new TestOffsetProvider(new Vector3(100f, 0f, 0f));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Streaming-space origin maps to global (100,0,0) — inside cell 1.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 2f, 4f);

			computer.Compute(
				new IStreamingAnchor[] { anchor },
				offset,
				manifest,
				null,
				output);

			Assert.IsTrue(IsDesired(output, 1));
		}

		[Test]
		public void Compute_MinDistance_TracksNearestAnchor()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(100f, 0f, 0f), 5f));

			PositionStreamingAnchor near =
				StreamingTestHelpers.BareAnchor(1, new Vector3(90f, 0f, 0f), 50f, 60f);
			PositionStreamingAnchor far =
				StreamingTestHelpers.BareAnchor(2, new Vector3(-90f, 0f, 0f), 50f, 60f);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			computer.Compute(
				new IStreamingAnchor[] { near, far },
				new ZeroWorldOffsetProvider(),
				manifest,
				null,
				output);

			List<CellInterestInfo> candidates = output.Candidates;

			Assert.AreEqual(1, candidates.Count);

			// Near anchor: |100-90| - 5 = 5. Far anchor: |100+90| - 5 = 185.
			Assert.AreEqual(5f, candidates[0].MinDistance, 1e-4f);
		}

		private sealed class TestOffsetProvider : IWorldOffsetProvider
		{
			public TestOffsetProvider(Vector3 offset)
			{
				CurrentOffset = offset;
			}

			public Vector3 CurrentOffset { get; }

			public event System.Action<Vector3> OffsetChanged
			{
				add { }
				remove { }
			}
		}
	}
}
