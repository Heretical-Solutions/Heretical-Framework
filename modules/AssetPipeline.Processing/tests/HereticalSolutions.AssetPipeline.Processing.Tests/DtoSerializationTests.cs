using System;
using System.Numerics;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// DTO schema tests: serialization round-trips, determinism, bad magic /
	/// newer version rejection, and the version-migration table.
	/// </summary>
	[TestFixture]
	public class DtoSerializationTests
	{
		[Test]
		public void Mesh_RoundTrip_PreservesAllFields()
		{
			var mesh = new MeshDto(
				"hero_mesh",
				"hero_material",
				new[] { new Vector3(1f, 2f, 3f), new Vector3(-1f, 0f, 0.5f) },
				new[] { Vector3.UnitY, Vector3.UnitX },
				new[] { new Vector2(0.25f, 0.5f), new Vector2(1f, 0f) },
				new[] { 0, 1, 2 },
				new[] { new BoneWeightDto(new[] { 0, 1 }, new[] { 0.75f, 0.25f }) });

			byte[] payload = DtoBinarySerializer.Serialize(mesh);

			var read = DtoBinarySerializer.Deserialize(payload) as MeshDto;

			Assert.IsNotNull(read);
			Assert.AreEqual(MeshDto.CurrentSchemaVersion, read.SchemaVersion);
			Assert.AreEqual("hero_mesh", read.Name);
			Assert.AreEqual("hero_material", read.MaterialName);
			Assert.AreEqual(2, read.Vertices.Length);
			Assert.AreEqual(1f, read.Vertices[0].X);
			Assert.AreEqual(0.5f, read.Vertices[1].Z);
			Assert.AreEqual(2, read.UVs.Length);
			Assert.AreEqual(3, read.Indices.Length);
			Assert.AreEqual(2, read.Indices[2]);
			Assert.AreEqual(1, read.BoneWeights.Length);
			Assert.AreEqual(0.75f, read.BoneWeights[0].Weights[0]);
		}

		[Test]
		public void Material_RoundTrip_PreservesPropertiesAndSlots()
		{
			var material = new MaterialDto(
				"hero_material",
				new[]
				{
					MaterialPropertyDto.CreateScalar("metallic", 0.5f),
					MaterialPropertyDto.CreateColor("tint", 1f, 0.5f, 0.25f, 1f),
					MaterialPropertyDto.CreateText("shader", "lit"),
				},
				new[]
				{
					new TextureSlotDto("albedo", "hero_albedo"),
					new TextureSlotDto("normal", "hero_normal"),
				});

			var read = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(material)) as MaterialDto;

			Assert.IsNotNull(read);
			Assert.AreEqual(3, read.Properties.Length);
			Assert.AreEqual(EMaterialPropertyType.Color, read.Properties[1].Type);
			Assert.AreEqual(0.25f, read.Properties[1].Z);
			Assert.AreEqual("lit", read.Properties[2].Text);
			Assert.AreEqual(2, read.TextureSlots.Length);
			Assert.AreEqual("hero_normal", read.TextureSlots[1].TextureName);

			// Dependency names are the texture slot targets (name-based refs).
			Assert.AreEqual(2, read.DependencyNames.Length);
			Assert.AreEqual("hero_albedo", read.DependencyNames[0]);
		}

		[Test]
		public void TextureAnimationSkeletonScene_RoundTrip()
		{
			var texture = new TextureDto("tex", 2, 2, 3, "none", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });

			var readTexture = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(texture)) as TextureDto;

			Assert.IsNotNull(readTexture);
			Assert.AreEqual(2, readTexture.Width);
			Assert.AreEqual(3, readTexture.Channels);
			Assert.AreEqual("none", readTexture.Codec);
			Assert.AreEqual(12, readTexture.Pixels.Length);
			Assert.AreEqual(12, readTexture.Pixels[11]);

			var animation = new AnimationDto(
				"walk",
				"hero_skeleton",
				40.0,
				25.0,
				new[]
				{
					new AnimationChannelDto(
						"hips",
						new[] { 0.0, 10.0 },
						new[] { Vector3.Zero, Vector3.One },
						new[] { 0.0 },
						new[] { Quaternion.Identity },
						new double[0],
						new Vector3[0]),
				});

			var readAnimation = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(animation)) as AnimationDto;

			Assert.IsNotNull(readAnimation);
			Assert.AreEqual(40.0, readAnimation.Duration);
			Assert.AreEqual(1, readAnimation.Channels.Length);
			Assert.AreEqual("hips", readAnimation.Channels[0].NodeName);
			Assert.AreEqual(2, readAnimation.Channels[0].PositionKeys.Length);
			Assert.AreEqual(10.0, readAnimation.Channels[0].PositionKeyTimes[1]);
			Assert.AreEqual("hero_skeleton", readAnimation.DependencyNames[0]);

			var skeleton = new SkeletonDto(
				"hero_skeleton",
				new[]
				{
					new BoneDto("hips", -1, Matrix4x4.Identity),
					new BoneDto("spine", 0, Matrix4x4.CreateTranslation(0f, 1f, 0f)),
				});

			var readSkeleton = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(skeleton)) as SkeletonDto;

			Assert.IsNotNull(readSkeleton);
			Assert.AreEqual(2, readSkeleton.Bones.Length);
			Assert.AreEqual(0, readSkeleton.Bones[1].ParentIndex);
			Assert.AreEqual(1f, readSkeleton.Bones[1].InverseBindPose.M42);

			var scene = new SceneDto(
				"hero_scene",
				new[]
				{
					new SceneNodeDto("root", Matrix4x4.Identity, new[] { 0 }, new[] { "child" }),
					new SceneNodeDto("child", Matrix4x4.CreateTranslation(1f, 2f, 3f), new int[0], new string[0]),
				},
				new[] { "hero_mesh" },
				new[] { "hero_material" },
				new[] { "walk" },
				"hero_skeleton");

			var readScene = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(scene)) as SceneDto;

			Assert.IsNotNull(readScene);
			Assert.AreEqual(2, readScene.Nodes.Length);
			Assert.AreEqual(3f, readScene.Nodes[1].LocalTransform.M43);
			Assert.AreEqual(1, readScene.Nodes[0].MeshIndices.Length);
			Assert.AreEqual(4, readScene.DependencyNames.Length);
		}

		[Test]
		public void Serialize_IsDeterministic_ByteIdentical()
		{
			var mesh = new MeshDto(
				"m",
				null,
				new[] { new Vector3(1.5f, -2.25f, 3.125f) },
				new Vector3[0],
				new Vector2[0],
				new[] { 0 },
				new BoneWeightDto[0]);

			byte[] a = DtoBinarySerializer.Serialize(mesh);
			byte[] b = DtoBinarySerializer.Serialize(mesh);

			Assert.AreEqual(a.Length, b.Length);

			for (int i = 0; i < a.Length; i++)
				Assert.AreEqual(a[i], b[i], "byte " + i);
		}

		[Test]
		public void Deserialize_BadMagic_Throws()
		{
			byte[] payload = DtoBinarySerializer.Serialize(new TextureDto("t", 1, 1, 1, "none", new byte[] { 7 }));

			payload[0] = (byte)'X';

			Assert.Throws<DtoFormatException>(() => DtoBinarySerializer.Deserialize(payload));
		}

		[Test]
		public void Deserialize_NewerVersion_Throws()
		{
			byte[] payload = DtoBinarySerializer.Serialize(new TextureDto("t", 1, 1, 1, "none", new byte[] { 7 }));

			// Patch the version field (after 4-byte magic + 4-byte kind) to +1.
			int version = BitConverter.ToInt32(payload, 8);

			byte[] patched = BitConverter.GetBytes(version + 1);

			Buffer.BlockCopy(patched, 0, payload, 8, 4);

			Assert.Throws<DtoFormatException>(() => DtoBinarySerializer.Deserialize(payload));
		}

		[Test]
		public void MigrationTable_RegisteredForAllKinds()
		{
			// The versioning convention: every kind has a reader at its current
			// version; reading an unknown (unregistered older) version throws
			// rather than silently misreading.
			byte[] payload = DtoBinarySerializer.Serialize(new TextureDto("t", 1, 1, 1, "none", new byte[] { 7 }));

			// Patch to a version that has no reader (42 never existed).
			Buffer.BlockCopy(BitConverter.GetBytes(42), 0, payload, 8, 4);

			Assert.Throws<DtoFormatException>(() => DtoBinarySerializer.Deserialize(payload));
		}

		[Test]
		public void Migration_LegacyTextureV0_MigratesToV1()
		{
			// Hand-craft a v0 texture payload (name, width, height, channels,
			// pixels — no codec field; the pre-versioning era shape).
			byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes("legacy_tex");

			using (var stream = new System.IO.MemoryStream())
			using (var writer = new System.IO.BinaryWriter(stream))
			{
				// Envelope: magic + kind(Texture=3) + version(0).
				writer.Write(new byte[] { (byte)'A', (byte)'P', (byte)'D', (byte)'3' });
				writer.Write((uint)EDtoKind.Texture);
				writer.Write(0);

				writer.Write(nameBytes.Length);
				writer.Write(nameBytes);
				writer.Write(4); // width
				writer.Write(2); // height
				writer.Write(4); // channels

				byte[] pixels = new byte[32];

				for (int i = 0; i < pixels.Length; i++)
					pixels[i] = (byte)i;

				writer.Write(pixels.Length);
				writer.Write(pixels);

				var migrated = DtoBinarySerializer.Deserialize(stream.ToArray()) as TextureDto;

				Assert.IsNotNull(migrated);
				Assert.AreEqual(TextureDto.CurrentSchemaVersion, migrated.SchemaVersion,
					"read with the v0 reader, migrated forward to current");
				Assert.AreEqual("legacy_tex", migrated.Name);
				Assert.AreEqual(4, migrated.Width);
				Assert.AreEqual(TextureDto.UncompressedCodecId, migrated.Codec,
					"v0 had no codec field; the migration marks it uncompressed");
				Assert.AreEqual(31, migrated.Pixels[31]);
			}
		}

		[Test]
		public void ManifestFragment_RoundTrip_PreservesEntriesAndChainlinks()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(101);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(102);

			var fragment = new ManifestFragmentDto(
				"hero",
				new[]
				{
					new ManifestFragmentEntryDto(guidA, "hero_mesh", "Mesh", "/hero/hero_mesh", 1234),
				},
				new[]
				{
					new ManifestFragmentDependencyDto(guidA, guidB),
				},
				new[]
				{
					new ManifestFragmentChainlinkDto("hero", 10, guidA),
					new ManifestFragmentChainlinkDto("hero", 0, guidB),
				});

			var read = DtoBinarySerializer.Deserialize(
				DtoBinarySerializer.Serialize(fragment)) as ManifestFragmentDto;

			Assert.IsNotNull(read);
			Assert.AreEqual(EDtoKind.ManifestFragment, read.Kind);
			Assert.AreEqual(1, read.Entries.Length);
			Assert.AreEqual(1234, read.Entries[0].EstimatedBytes);
			Assert.AreEqual(guidB, read.Dependencies[0].To);
			Assert.AreEqual(2, read.Chainlinks.Length);
			Assert.AreEqual(10, read.Chainlinks[0].Priority);
		}

		[Test]
		public void TypeTag_RoundTrips_AllKinds()
		{
			EDtoKind[] kinds =
			{
				EDtoKind.Mesh,
				EDtoKind.Material,
				EDtoKind.Texture,
				EDtoKind.Animation,
				EDtoKind.Skeleton,
				EDtoKind.Scene,
				EDtoKind.ManifestFragment,
				EDtoKind.Raw,
			};

			for (int i = 0; i < kinds.Length; i++)
			{
				string tag = DtoBinarySerializer.TypeTagFor(kinds[i]);

				EDtoKind parsed;

				Assert.IsTrue(DtoBinarySerializer.TryParseTypeTag(tag, out parsed), kinds[i].ToString());

				Assert.AreEqual(kinds[i], parsed);
			}

			EDtoKind unknown;

			Assert.IsFalse(DtoBinarySerializer.TryParseTypeTag("NoSuchKind", out unknown));
		}
	}
}
