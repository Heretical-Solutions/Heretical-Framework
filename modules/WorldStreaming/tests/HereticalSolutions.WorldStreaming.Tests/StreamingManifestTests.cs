using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// In-memory manifest and validation tests (Stage 2).
	/// </summary>
	[TestFixture]
	public class StreamingManifestTests
	{
		[Test]
		public void Manifest_TryGet_RoundTrips()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(20f, 0f, 0f), 5f));

			Assert.AreEqual(2, manifest.CellCount);

			Assert.IsTrue(manifest.TryGet(new StreamingCellId(2), out StreamingCellDescriptor descriptor));
			Assert.AreEqual(2, descriptor.Id.Ordinal);

			Assert.IsFalse(manifest.TryGet(new StreamingCellId(99), out _));
		}

		[Test]
		public void Manifest_DuplicateIds_Throw()
		{
			Assert.Throws<System.ArgumentException>(() =>
				StreamingTestHelpers.Manifest(
					StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
					StreamingTestHelpers.Cell(1, new Vector3(20f, 0f, 0f), 5f)));
		}

		[Test]
		public void Manifest_BuildRegionIndex_FindsIntersectingCells()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(20f, 0f, 0f), 5f),
				StreamingTestHelpers.Cell(3, new Vector3(-40f, 0f, 0f), 5f));

			ISpatialIndex<StreamingCellId, AABB3, Vector3> index =
				manifest.BuildRegionIndex();

			Assert.AreEqual(3, index.Count);

			var query = new AABB3(new Vector3(-7f), new Vector3(7f));

			var results = new StreamingCellId[8];

			int found = index.Query(in query, results);

			Assert.AreEqual(1, found);
			Assert.AreEqual(1, results[0].Ordinal);
		}

		[Test]
		public void Manifest_Level_Filters()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(20f, 0f, 0f), 5f));

			int level0 = 0;

			foreach (StreamingCellDescriptor _ in manifest.Level(0))
				level0++;

			Assert.AreEqual(2, level0);

			int level1 = 0;

			foreach (StreamingCellDescriptor _ in manifest.Level(1))
				level1++;

			Assert.AreEqual(0, level1);
		}

		[Test]
		public void Builder_InternsIdsDeterministically()
		{
			var builder = new StreamingManifestBuilder();

			StreamingCellId a = builder.Intern("a");
			StreamingCellId b = builder.Intern("b");
			StreamingCellId a2 = builder.Intern("a");

			Assert.AreEqual(1, a.Ordinal);
			Assert.AreEqual(2, b.Ordinal);
			Assert.AreEqual(a.Ordinal, a2.Ordinal);

			builder.Add(new StreamingCellDescriptor
			{
				// Unassigned id (ordinal <= 0) is interned at build time.
				Id = new StreamingCellId(0, "auto"),
				Bounds = AABB3.FromCenterRadius(Vector3.Zero, 5f),
			});

			StreamingManifest manifest = builder.Build();

			Assert.IsTrue(manifest.TryGet(new StreamingCellId(3, "auto"), out _));
		}

		[Test]
		public void Validation_ValidManifest_NoIssues()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(20f, 0f, 0f), 5f));

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			Assert.IsTrue(result.IsValid);
			Assert.AreEqual(0, result.Issues.Count);
		}

		[Test]
		public void Validation_OverlappingSameLevelCells_Flagged()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(5f, 0f, 0f), 5f)); // overlaps cell 1

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			Assert.IsFalse(result.IsValid);

			bool found = false;

			for (int i = 0; i < result.Issues.Count; i++)
				if (result.Issues[i].Code == ManifestIssueCode.DuplicateCoverage)
					found = true;

			Assert.IsTrue(found);
		}

		[Test]
		public void Validation_OrphanCell_Flagged()
		{
			var orphan = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(9, "orphan"),
				ParentId = new StreamingCellId(77, "missing"),
				LodLevel = 0,
				Bounds = AABB3.FromCenterRadius(Vector3.Zero, 5f),
				Assets = new StreamingAssetEntry[0],
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(orphan);

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			Assert.IsFalse(result.IsValid);

			bool found = false;

			for (int i = 0; i < result.Issues.Count; i++)
				if (result.Issues[i].Code == ManifestIssueCode.OrphanCell)
					found = true;

			Assert.IsTrue(found);
		}

		[Test]
		public void Validation_ParentCycle_Flagged()
		{
			var a = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(1, "a"),
				ParentId = new StreamingCellId(2, "b"),
				LodLevel = 0,
				Bounds = AABB3.FromCenterRadius(new Vector3(-20f, 0f, 0f), 5f),
				Assets = new StreamingAssetEntry[0],
			};

			var b = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(2, "b"),
				ParentId = new StreamingCellId(1, "a"),
				LodLevel = 1,
				Bounds = AABB3.FromCenterRadius(new Vector3(20f, 0f, 0f), 5f),
				Assets = new StreamingAssetEntry[0],
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(a, b);

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			Assert.IsFalse(result.IsValid);

			bool found = false;

			for (int i = 0; i < result.Issues.Count; i++)
				if (result.Issues[i].Code == ManifestIssueCode.ParentCycle)
					found = true;

			Assert.IsTrue(found);
		}

		[Test]
		public void Validation_ParentChildOverlap_Legal()
		{
			var child = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(1, "child"),
				ParentId = new StreamingCellId(2, "parent"),
				LodLevel = 0,
				Bounds = AABB3.FromCenterRadius(Vector3.Zero, 5f),
				Assets = new StreamingAssetEntry[0],
			};

			var parent = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(2, "parent"),
				ParentId = StreamingCellId.Null,
				LodLevel = 1,
				Bounds = AABB3.FromCenterRadius(Vector3.Zero, 10f),
				Assets = new StreamingAssetEntry[0],
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(child, parent);

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			// The parent covers the child (HLOD tile coverage, spec §2.1) —
			// this must NOT be flagged as duplicate coverage.
			bool duplicateCoverage = false;

			for (int i = 0; i < result.Issues.Count; i++)
				if (result.Issues[i].Code == ManifestIssueCode.DuplicateCoverage)
					duplicateCoverage = true;

			Assert.IsFalse(duplicateCoverage);
		}

		[Test]
		public void Validation_NegativeEstimate_Warned()
		{
			var bad = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(1, "neg"),
				LodLevel = 0,
				Bounds = AABB3.FromCenterRadius(Vector3.Zero, 5f),
				EstimatedBytes = -100,
				Assets = new StreamingAssetEntry[0],
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(bad);

			ManifestValidationResult result = StreamingManifestValidator.Validate(manifest);

			bool found = false;

			for (int i = 0; i < result.Issues.Count; i++)
				if (result.Issues[i].Code == ManifestIssueCode.NegativeEstimate)
					found = true;

			Assert.IsTrue(found);
		}
	}
}
