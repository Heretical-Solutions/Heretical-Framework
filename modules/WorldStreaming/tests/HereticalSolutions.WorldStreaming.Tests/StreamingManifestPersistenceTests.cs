using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Versioned JSON manifest persistence tests (Stage 4): canonical
	/// output, exact round-trip (incl. multi-cell WorldBounds asset data),
	/// schema-version rejection, malformed-input rejection.
	/// </summary>
	[TestFixture]
	public class StreamingManifestPersistenceTests
	{
		private static StreamingManifest MultiCellManifest()
		{
			var builder = new StreamingManifestBuilder();

			// LOD-0 layer: four non-overlapping cells, one of them holding a
			// wide multi-cell asset whose WorldBounds exceed its own cell
			// (spec §2.1).
			for (int i = 0; i < 4; i++)
			{
				var center = new Vector3(i * 34f, 0f, 0f);

				StreamingAssetEntry[] assets;

				if (i == 1)
				{
					assets = new[]
					{
						new StreamingAssetEntry(
							"geom_b",
							"geometry",
							StreamingAssetRole.Geometry,
							4096,
							AABB3.FromCenterRadius(center, 16f)),

						// Wide prop spanning cells 1..3 (and rotated — its
						// AABB is deliberately fatter than any single cell).
						StreamingTestHelpers.Asset(
							"monorail_track_\\wide",
							65536,
							new AABB3(
								new Vector3(-8.5f, -2f, -48.25f),
								new Vector3(119.75f, 6.5f, 48.25f))),
					};
				}
				else
				{
					assets = new[]
					{
						new StreamingAssetEntry(
							$"geom_{i}",
							"geometry",
							StreamingAssetRole.Geometry,
							1024,
							AABB3.FromCenterRadius(center, 16f)),
					};
				}

				builder.Add(
					$"cell_{i}",
					"tile_root",
					0,
					AABB3.FromCenterRadius(center, 16f),
					1f + i * 0.25f,
					2048 + i * 512,
					assets,
					i == 2
						? StreamingCellFlags.Interior
						: i == 3
							? StreamingCellFlags.Pinned | StreamingCellFlags.NoEvict
							: StreamingCellFlags.None);
			}

			// HLOD parent tile covering all four children.
			builder.Add(
				"tile_root",
				null,
				1,
				new AABB3(new Vector3(-16f, -16f, -48.25f), new Vector3(119.5f, 16f, 48.25f)),
				4f,
				4096,
				new[]
				{
					new StreamingAssetEntry(
						"proxy_root",
						"proxy",
						StreamingAssetRole.Proxy,
						4096,
						new AABB3(
							new Vector3(-16f, -16f, -48.25f),
							new Vector3(119.5f, 16f, 48.25f))),
				},
				StreamingCellFlags.None);

			return builder.Build();
		}

		// ------------------------------------------------------------
		// Canonical output
		// ------------------------------------------------------------

		[Test]
		public void Serialize_IsDeterministic_IdenticalManifestsIdenticalBytes()
		{
			StreamingManifest manifest = MultiCellManifest();

			string a = StreamingManifestSerializer.Serialize(manifest);
			string b = StreamingManifestSerializer.Serialize(manifest);

			Assert.AreEqual(a, b);

			// Byte-level determinism (not just string equality of content).
			Assert.AreEqual(
				System.Text.Encoding.UTF8.GetBytes(a),
				System.Text.Encoding.UTF8.GetBytes(b));
		}

		[Test]
		public void Serialize_IsIndependentOfInsertionOrder()
		{
			StreamingManifest manifest = MultiCellManifest();

			var shuffled = new List<StreamingCellDescriptor>();

			foreach (StreamingCellDescriptor descriptor in manifest.All)
				shuffled.Add(descriptor);

			shuffled.Reverse();

			StreamingManifest reversed = new StreamingManifest(shuffled);

			Assert.AreEqual(
				StreamingManifestSerializer.Serialize(manifest),
				StreamingManifestSerializer.Serialize(reversed));
		}

		[Test]
		public void Serialize_RejectsNonFiniteFloats()
		{
			var descriptor = StreamingTestHelpers.Cell(1, Vector3.Zero, 5f);
			descriptor.ScreenErrorMetric = float.NaN;

			Assert.Throws<StreamingManifestFormatException>(() =>
				StreamingManifestSerializer.Serialize(
					StreamingTestHelpers.Manifest(descriptor)));
		}

		// ------------------------------------------------------------
		// Round-trip
		// ------------------------------------------------------------

		[Test]
		public void RoundTrip_PreservesEverything()
		{
			StreamingManifest source = MultiCellManifest();

			string json = StreamingManifestSerializer.Serialize(source);

			StreamingManifest loaded = StreamingManifestSerializer.Deserialize(json);

			Assert.AreEqual(source.CellCount, loaded.CellCount);

			foreach (StreamingCellDescriptor expected in source.All)
			{
				Assert.IsTrue(
					loaded.TryGet(expected.Id, out StreamingCellDescriptor actual),
					$"Missing cell {expected.Id} after round-trip");

				Assert.AreEqual(expected.Id.Ordinal, actual.Id.Ordinal);
				Assert.AreEqual(expected.Id.Name, actual.Id.Name);
				Assert.AreEqual(expected.ParentId.Ordinal, actual.ParentId.Ordinal);
				Assert.AreEqual(expected.ParentId.Name, actual.ParentId.Name);
				Assert.AreEqual(expected.LodLevel, actual.LodLevel);
				Assert.AreEqual(expected.Bounds, actual.Bounds);
				Assert.AreEqual(expected.ScreenErrorMetric, actual.ScreenErrorMetric);
				Assert.AreEqual(expected.EstimatedBytes, actual.EstimatedBytes);
				Assert.AreEqual(expected.Flags, actual.Flags);

				Assert.AreEqual(expected.Assets.Length, actual.Assets.Length);

				// Compare as sets (asset order is canonicalized on write).
				var remaining = new List<StreamingAssetEntry>(actual.Assets);

				for (int i = 0; i < expected.Assets.Length; i++)
				{
					StreamingAssetEntry expectedAsset = expected.Assets[i];

					int found = -1;

					for (int j = 0; j < remaining.Count; j++)
					{
						StreamingAssetEntry candidate = remaining[j];

						if (candidate.Key == expectedAsset.Key
							&& candidate.TypeTag == expectedAsset.TypeTag
							&& candidate.Role == expectedAsset.Role
							&& candidate.EstimatedBytes == expectedAsset.EstimatedBytes
							&& candidate.WorldBounds.Equals(expectedAsset.WorldBounds))
						{
							found = j;
							break;
						}
					}

					Assert.GreaterOrEqual(
						found, 0,
						$"Asset {expectedAsset.Key} of cell {expected.Id} lost in round-trip");

					remaining.RemoveAt(found);
				}
			}
		}

		[Test]
		public void RoundTrip_IsByteStable()
		{
			StreamingManifest source = MultiCellManifest();

			string once = StreamingManifestSerializer.Serialize(source);

			string twice = StreamingManifestSerializer.Serialize(
				StreamingManifestSerializer.Deserialize(once));

			Assert.AreEqual(once, twice);
		}

		[Test]
		public void RoundTrip_EmptyManifest()
		{
			StreamingManifest empty = StreamingTestHelpers.Manifest();

			string json = StreamingManifestSerializer.Serialize(empty);

			StreamingManifest loaded = StreamingManifestSerializer.Deserialize(json);

			Assert.AreEqual(0, loaded.CellCount);
		}

		// ------------------------------------------------------------
		// Version / format rejection
		// ------------------------------------------------------------

		[Test]
		public void Deserialize_RejectsUnsupportedVersion()
		{
			string json = "{\"schema\": 99, \"cells\": []}";

			var ex = Assert.Throws<StreamingManifestVersionException>(() =>
				StreamingManifestSerializer.Deserialize(json));

			Assert.AreEqual(99, ex.Found);
			Assert.AreEqual(StreamingManifestFormat.CurrentSchemaVersion, ex.Supported);
		}

		[Test]
		public void Deserialize_RejectsNegativeAndZeroVersions()
		{
			Assert.Throws<StreamingManifestVersionException>(() =>
				StreamingManifestSerializer.Deserialize("{\"schema\": 0, \"cells\": []}"));

			Assert.Throws<StreamingManifestVersionException>(() =>
				StreamingManifestSerializer.Deserialize("{\"schema\": -1, \"cells\": []}"));
		}

		[Test]
		public void Deserialize_RejectsMalformedDocuments()
		{
			Assert.Throws<StreamingManifestFormatException>(() =>
				StreamingManifestSerializer.Deserialize("not json"));

			Assert.Throws<StreamingManifestFormatException>(() =>
				StreamingManifestSerializer.Deserialize("{\"schema\": 1, \"cells\": ["));

			// Missing schema field.
			Assert.Throws<StreamingManifestFormatException>(() =>
				StreamingManifestSerializer.Deserialize("{\"cells\": []}"));

			// Orphan parent link is a validation error.
			Assert.Throws<StreamingManifestFormatException>(() =>
				StreamingManifestSerializer.Deserialize(
					"{\"schema\": 1, \"cells\": [{"
					+ "\"id\": {\"ordinal\": 1, \"name\": \"a\"},"
					+ "\"parentId\": {\"ordinal\": 77, \"name\": \"missing\"},"
					+ "\"lod\": 0,"
					+ "\"bounds\": {\"min\": [0, 0, 0], \"max\": [1, 1, 1]},"
					+ "\"screenError\": 1, \"estimatedBytes\": 0,"
					+ "\"flags\": \"None\", \"assets\": []}]}"));
		}
	}
}
