using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Deterministic binary serializer for the versioned DTO schemas. Payload
	/// layout:
	/// <code>
	/// [magic "APD3" (4 bytes)][kind tag: uint32][schema version: int32][body]
	/// </code>
	/// Bodies are written little-endian, fixed field order, length-prefixed UTF-8
	/// strings (no BOM), IEEE floats — identical content produces byte-identical
	/// payloads.
	///
	/// <para><b>Versioning convention:</b> each kind registers a
	/// versioned reader table and an optional migration chain. Reading looks up
	/// the reader for the stored version (older and current versions both read),
	/// then walks migrations forward to the current version. Reading a version
	/// newer than the current one throws <see cref="DtoFormatException"/> — never
	/// a silent wrong-shape read.</para>
	///
	/// <para>This hand-rolled serializer is the documented seam: an alternative
	/// serializer implementation can replace the payload bodies behind the stable
	/// format tags (the DTO kind / type-tag surface) without touching callers;
	/// the version envelope already isolates such a swap.</para>
	/// </summary>
	public static class DtoBinarySerializer
	{
		private static readonly byte[] Magic = { (byte)'A', (byte)'P', (byte)'D', (byte)'3' };

		private delegate IDto BodyReader(BinaryReader reader, int version);

		private sealed class KindReaders
		{
			public readonly Dictionary<int, BodyReader> ReadersByVersion = new Dictionary<int, BodyReader>();

			public readonly Dictionary<int, Func<IDto, IDto>> MigrationsByVersion = new Dictionary<int, Func<IDto, IDto>>();

			public int CurrentVersion;
		}

		private static readonly Dictionary<EDtoKind, KindReaders> Registry = CreateRegistry();

		/// <summary>Type tag of a DTO kind as stored in products and archive entries.</summary>
		public static string TypeTagFor(EDtoKind kind)
		{
			switch (kind)
			{
				case EDtoKind.Raw: return "Raw";
				case EDtoKind.Mesh: return "Mesh";
				case EDtoKind.Material: return "Material";
				case EDtoKind.Texture: return "Texture";
				case EDtoKind.Animation: return "Animation";
				case EDtoKind.Skeleton: return "Skeleton";
				case EDtoKind.Scene: return "Scene";
				case EDtoKind.ManifestFragment: return "ManifestFragment";
				default:
					throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown DTO kind.");
			}
		}

		/// <summary>
		/// Tries to parse a stored type tag back into a DTO kind. Returns false for
		/// unrecognized tags — callers must fail explicitly.
		/// </summary>
		public static bool TryParseTypeTag(string typeTag, out EDtoKind kind)
		{
			switch (typeTag)
			{
				case "Raw": kind = EDtoKind.Raw; return true;
				case "Mesh": kind = EDtoKind.Mesh; return true;
				case "Material": kind = EDtoKind.Material; return true;
				case "Texture": kind = EDtoKind.Texture; return true;
				case "Animation": kind = EDtoKind.Animation; return true;
				case "Skeleton": kind = EDtoKind.Skeleton; return true;
				case "Scene": kind = EDtoKind.Scene; return true;
				case "ManifestFragment": kind = EDtoKind.ManifestFragment; return true;
				default: kind = EDtoKind.Raw; return false;
			}
		}

		/// <summary>
		/// Serializes a DTO to a deterministic byte payload. Raw payloads
		/// (<see cref="EDtoKind.Raw"/>) are not serialized here — their bytes are
		/// already the payload; this method throws for them.
		/// </summary>
		public static byte[] Serialize(IDto dto)
		{
			if (dto == null)
				throw new ArgumentNullException(nameof(dto));

			using (MemoryStream stream = new MemoryStream())
			{
				using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true))
				{
					writer.Write(Magic);
					writer.Write((uint)dto.Kind);
					writer.Write(dto.SchemaVersion);

					switch (dto.Kind)
					{
						case EDtoKind.Mesh:
							WriteMesh(writer, (IMeshDto)dto);
							break;

						case EDtoKind.Material:
							WriteMaterial(writer, (IMaterialDto)dto);
							break;

						case EDtoKind.Texture:
							WriteTexture(writer, (ITextureDto)dto);
							break;

						case EDtoKind.Animation:
							WriteAnimation(writer, (IAnimationDto)dto);
							break;

						case EDtoKind.Skeleton:
							WriteSkeleton(writer, (ISkeletonDto)dto);
							break;

						case EDtoKind.Scene:
							WriteScene(writer, (ISceneDto)dto);
							break;

						case EDtoKind.ManifestFragment:
							WriteManifestFragment(writer, (IManifestFragmentDto)dto);
							break;

						default:
							throw new DtoFormatException(
								"DTO kind '" + dto.Kind + "' is not serializable (Raw payloads pass through as-is).");
					}
				}

				return stream.ToArray();
			}
		}

		/// <summary>
		/// Deserializes a DTO payload. The stored version is read with its matching
		/// reader, then migrated forward to the current version. Throws
		/// <see cref="DtoFormatException"/> on bad magic, unknown kind, unknown or
		/// newer-than-current version, or truncated bodies.
		/// </summary>
		public static IDto Deserialize(byte[] payload)
		{
			if (payload == null)
				throw new ArgumentNullException(nameof(payload));

			using (MemoryStream stream = new MemoryStream(payload, false))
			using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, true))
			{
				byte[] magic = reader.ReadBytes(4);

				if (magic.Length != 4
					|| magic[0] != Magic[0]
					|| magic[1] != Magic[1]
					|| magic[2] != Magic[2]
					|| magic[3] != Magic[3])
				{
					throw new DtoFormatException("DTO payload magic mismatch (expected 'APD3').");
				}

				uint kindRaw;

				try
				{
					kindRaw = reader.ReadUInt32();
				}
				catch (EndOfStreamException exception)
				{
					throw new DtoFormatException("DTO payload truncated at kind tag.", exception);
				}

				if (!Enum.IsDefined(typeof(EDtoKind), (int)kindRaw))
					throw new DtoFormatException("Unknown DTO kind tag: " + kindRaw + ".");

				EDtoKind kind = (EDtoKind)(int)kindRaw;

				if (kind == EDtoKind.Raw)
					throw new DtoFormatException("Raw payloads are not serialized DTOs.");

				int version;

				try
				{
					version = reader.ReadInt32();
				}
				catch (EndOfStreamException exception)
				{
					throw new DtoFormatException("DTO payload truncated at schema version.", exception);
				}

				KindReaders readers = Registry[kind];

				if (version > readers.CurrentVersion)
				{
					throw new DtoFormatException(string.Format(
						CultureInfo.InvariantCulture,
						"DTO kind '{0}' payload version {1} is newer than the supported version {2}.",
						kind,
						version,
						readers.CurrentVersion));
				}

				BodyReader bodyReader;

				if (!readers.ReadersByVersion.TryGetValue(version, out bodyReader))
				{
					throw new DtoFormatException(string.Format(
						CultureInfo.InvariantCulture,
						"DTO kind '{0}' has no reader for version {1}.",
						kind,
						version));
				}

				IDto dto;

				try
				{
					dto = bodyReader(reader, version);
				}
				catch (EndOfStreamException exception)
				{
					throw new DtoFormatException(
						"DTO payload truncated inside the body (kind '" + kind + "').",
						exception);
				}

				// Walk the migration chain forward to the current version.
				while (dto.SchemaVersion < readers.CurrentVersion)
				{
					Func<IDto, IDto> migration;

					if (!readers.MigrationsByVersion.TryGetValue(dto.SchemaVersion, out migration))
					{
						throw new DtoFormatException(string.Format(
							CultureInfo.InvariantCulture,
							"DTO kind '{0}' has no migration from version {1}.",
							kind,
							dto.SchemaVersion));
					}

					dto = migration(dto);
				}

				return dto;
			}
		}

		// ------------------------------------------------------------------
		// Reader / migration registry
		// ------------------------------------------------------------------

		private static Dictionary<EDtoKind, KindReaders> CreateRegistry()
		{
			var registry = new Dictionary<EDtoKind, KindReaders>();

			Register(registry, EDtoKind.Mesh, MeshDto.CurrentSchemaVersion, ReadMeshV2);
			Register(registry, EDtoKind.Material, MaterialDto.CurrentSchemaVersion, ReadMaterialV1);
			Register(registry, EDtoKind.Texture, TextureDto.CurrentSchemaVersion, ReadTextureV1);
			Register(registry, EDtoKind.Animation, AnimationDto.CurrentSchemaVersion, ReadAnimationV1);
			Register(registry, EDtoKind.Skeleton, SkeletonDto.CurrentSchemaVersion, ReadSkeletonV1);
			Register(registry, EDtoKind.Scene, SceneDto.CurrentSchemaVersion, ReadSceneV1);
			Register(registry, EDtoKind.ManifestFragment, ManifestFragmentDto.CurrentSchemaVersion, ReadManifestFragmentV1);

			RegisterTextureLegacyReaders(registry[EDtoKind.Texture]);

			RegisterMeshLegacyReaders(registry[EDtoKind.Mesh]);

			return registry;
		}

		// ------------------------------------------------------------------
		// Mesh legacy readers (the versioned reader-table convention)
		// ------------------------------------------------------------------

		// v1 predates the vertex-color block; the migration to v2 marks the
		// mesh as having no vertex-color layer (empty array, never invented
		// colors). Registered alongside the texture legacy readers.
		private static void RegisterMeshLegacyReaders(KindReaders readers)
		{
			readers.ReadersByVersion[1] = ReadMeshV1;

			readers.MigrationsByVersion[1] = MigrateMeshV1ToV2;
		}

		// ------------------------------------------------------------------
		// Texture legacy readers (the versioned reader-table convention)
		// ------------------------------------------------------------------

		// v0 predates the codec field (pre-versioning era shape); the migration
		// to v1 marks the payload as uncompressed. The reader and migration are
		// registered so the versioning machinery (read-old → migrate-forward) is
		// exercised by a real entry, not only promised by docs.
		private static void RegisterTextureLegacyReaders(KindReaders readers)
		{
			readers.ReadersByVersion[0] = ReadTextureV0;

			readers.MigrationsByVersion[0] = dto =>
			{
				TextureDto legacy = (TextureDto)dto;

				return new TextureDto(
					legacy.Name,
					legacy.Width,
					legacy.Height,
					legacy.Channels,
					TextureDto.UncompressedCodecId,
					legacy.Pixels);
			};
		}

		private static IDto ReadTextureV0(BinaryReader reader, int version)
		{
			// v0 body: name, width, height, channels, pixels (no codec).
			return new TextureDto(
				0,
				ReadString(reader),
				reader.ReadInt32(),
				reader.ReadInt32(),
				reader.ReadInt32(),
				null,
				ReadByteArray(reader));
		}

		private static void Register(
			Dictionary<EDtoKind, KindReaders> registry,
			EDtoKind kind,
			int currentVersion,
			BodyReader currentReader)
		{
			var readers = new KindReaders { CurrentVersion = currentVersion };

			readers.ReadersByVersion[currentVersion] = currentReader;

			registry.Add(kind, readers);
		}

		// ------------------------------------------------------------------
		// Primitive writers / readers (deterministic, culture-invariant)
		// ------------------------------------------------------------------

		private static void WriteString(BinaryWriter writer, string value)
		{
			if (value == null)
			{
				writer.Write(-1);
				return;
			}

			byte[] bytes = Encoding.UTF8.GetBytes(value);

			writer.Write(bytes.Length);
			writer.Write(bytes);
		}

		private static string ReadString(BinaryReader reader)
		{
			int length = reader.ReadInt32();

			if (length < 0)
				return null;

			byte[] bytes = reader.ReadBytes(length);

			if (bytes.Length != length)
				throw new EndOfStreamException("String body truncated.");

			return Encoding.UTF8.GetString(bytes);
		}

		private static void WriteVector2(BinaryWriter writer, System.Numerics.Vector2 value)
		{
			writer.Write(value.X);
			writer.Write(value.Y);
		}

		private static System.Numerics.Vector2 ReadVector2(BinaryReader reader)
		{
			return new System.Numerics.Vector2(reader.ReadSingle(), reader.ReadSingle());
		}

		private static void WriteVector3(BinaryWriter writer, System.Numerics.Vector3 value)
		{
			writer.Write(value.X);
			writer.Write(value.Y);
			writer.Write(value.Z);
		}

		private static System.Numerics.Vector3 ReadVector3(BinaryReader reader)
		{
			return new System.Numerics.Vector3(
				reader.ReadSingle(),
				reader.ReadSingle(),
				reader.ReadSingle());
		}

		private static void WriteVector4(BinaryWriter writer, System.Numerics.Vector4 value)
		{
			writer.Write(value.X);
			writer.Write(value.Y);
			writer.Write(value.Z);
			writer.Write(value.W);
		}

		private static System.Numerics.Vector4 ReadVector4(BinaryReader reader)
		{
			return new System.Numerics.Vector4(
				reader.ReadSingle(),
				reader.ReadSingle(),
				reader.ReadSingle(),
				reader.ReadSingle());
		}

		private static void WriteQuaternion(BinaryWriter writer, System.Numerics.Quaternion value)
		{
			writer.Write(value.X);
			writer.Write(value.Y);
			writer.Write(value.Z);
			writer.Write(value.W);
		}

		private static System.Numerics.Quaternion ReadQuaternion(BinaryReader reader)
		{
			return new System.Numerics.Quaternion(
				reader.ReadSingle(),
				reader.ReadSingle(),
				reader.ReadSingle(),
				reader.ReadSingle());
		}

		private static void WriteMatrix(BinaryWriter writer, System.Numerics.Matrix4x4 value)
		{
			writer.Write(value.M11);
			writer.Write(value.M12);
			writer.Write(value.M13);
			writer.Write(value.M14);
			writer.Write(value.M21);
			writer.Write(value.M22);
			writer.Write(value.M23);
			writer.Write(value.M24);
			writer.Write(value.M31);
			writer.Write(value.M32);
			writer.Write(value.M33);
			writer.Write(value.M34);
			writer.Write(value.M41);
			writer.Write(value.M42);
			writer.Write(value.M43);
			writer.Write(value.M44);
		}

		private static System.Numerics.Matrix4x4 ReadMatrix(BinaryReader reader)
		{
			return new System.Numerics.Matrix4x4(
				reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
				reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
				reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
				reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
		}

		private static void WriteGuid(BinaryWriter writer, Guid value)
		{
			writer.Write(value.ToByteArray());
		}

		private static Guid ReadGuid(BinaryReader reader)
		{
			byte[] bytes = reader.ReadBytes(16);

			if (bytes.Length != 16)
				throw new EndOfStreamException("Guid body truncated.");

			return new Guid(bytes);
		}

		private static void WriteStringArray(BinaryWriter writer, string[] values)
		{
			writer.Write(values.Length);

			for (int i = 0; i < values.Length; i++)
				WriteString(writer, values[i]);
		}

		private static string[] ReadStringArray(BinaryReader reader)
		{
			int count = reader.ReadInt32();

			if (count < 0)
				throw new DtoFormatException("Negative array length: " + count + ".");

			string[] result = new string[count];

			for (int i = 0; i < count; i++)
				result[i] = ReadString(reader);

			return result;
		}

		private static void WriteIntArray(BinaryWriter writer, int[] values)
		{
			writer.Write(values.Length);

			for (int i = 0; i < values.Length; i++)
				writer.Write(values[i]);
		}

		private static int[] ReadIntArray(BinaryReader reader)
		{
			int count = reader.ReadInt32();

			if (count < 0)
				throw new DtoFormatException("Negative array length: " + count + ".");

			int[] result = new int[count];

			for (int i = 0; i < count; i++)
				result[i] = reader.ReadInt32();

			return result;
		}

		private static void WriteByteArray(BinaryWriter writer, byte[] values)
		{
			writer.Write(values.Length);
			writer.Write(values);
		}

		private static byte[] ReadByteArray(BinaryReader reader)
		{
			int count = reader.ReadInt32();

			if (count < 0)
				throw new DtoFormatException("Negative array length: " + count + ".");

			byte[] result = reader.ReadBytes(count);

			if (result.Length != count)
				throw new EndOfStreamException("Byte array body truncated.");

			return result;
		}

		// ------------------------------------------------------------------
		// Mesh (v1)
		// ------------------------------------------------------------------

		private static void WriteMesh(BinaryWriter writer, IMeshDto dto)
		{
			WriteString(writer, dto.Name);
			WriteString(writer, dto.MaterialName);

			Vector3[] vertices = dto.Vertices;
			writer.Write(vertices.Length);
			for (int i = 0; i < vertices.Length; i++)
				WriteVector3(writer, vertices[i]);

			Vector3[] normals = dto.Normals;
			writer.Write(normals.Length);
			for (int i = 0; i < normals.Length; i++)
				WriteVector3(writer, normals[i]);

			System.Numerics.Vector2[] uvs = dto.UVs;
			writer.Write(uvs.Length);
			for (int i = 0; i < uvs.Length; i++)
				WriteVector2(writer, uvs[i]);

			// Vertex colors (schema v2; appended here so v1 payloads keep their
			// original byte layout — the v1 reader stops at bone weights).
			System.Numerics.Vector4[] colors = dto.Colors;
			writer.Write(colors.Length);
			for (int i = 0; i < colors.Length; i++)
				WriteVector4(writer, colors[i]);

			WriteIntArray(writer, dto.Indices);

			BoneWeightDto[] weights = dto.BoneWeights;
			writer.Write(weights.Length);
			for (int i = 0; i < weights.Length; i++)
			{
				WriteIntArray(writer, weights[i].BoneIndices ?? new int[0]);

				float[] weightValues = weights[i].Weights ?? new float[0];
				writer.Write(weightValues.Length);
				for (int w = 0; w < weightValues.Length; w++)
					writer.Write(weightValues[w]);
			}
		}

		// Mesh schema v2: adds the vertex-color block (RGBA float4 per vertex,
		// possibly empty) after the UV block and before the index buffer.
		private static IDto ReadMeshV2(BinaryReader reader, int version)
		{
			string name = ReadString(reader);
			string materialName = ReadString(reader);

			int vertexCount = reader.ReadInt32();
			Vector3[] vertices = new Vector3[vertexCount];
			for (int i = 0; i < vertexCount; i++)
				vertices[i] = ReadVector3(reader);

			int normalCount = reader.ReadInt32();
			Vector3[] normals = new Vector3[normalCount];
			for (int i = 0; i < normalCount; i++)
				normals[i] = ReadVector3(reader);

			int uvCount = reader.ReadInt32();
			System.Numerics.Vector2[] uvs = new System.Numerics.Vector2[uvCount];
			for (int i = 0; i < uvCount; i++)
				uvs[i] = ReadVector2(reader);

			int colorCount = reader.ReadInt32();
			System.Numerics.Vector4[] colors = new System.Numerics.Vector4[colorCount];
			for (int i = 0; i < colorCount; i++)
				colors[i] = ReadVector4(reader);

			int[] indices = ReadIntArray(reader);

			int weightCount = reader.ReadInt32();
			BoneWeightDto[] weights = new BoneWeightDto[weightCount];
			for (int i = 0; i < weightCount; i++)
			{
				int[] boneIndices = ReadIntArray(reader);

				int valueCount = reader.ReadInt32();
				float[] values = new float[valueCount];
				for (int w = 0; w < valueCount; w++)
					values[w] = reader.ReadSingle();

				weights[i] = new BoneWeightDto(boneIndices, values);
			}

			return new MeshDto(
				version,
				name,
				materialName,
				vertices,
				normals,
				uvs,
				colors,
				indices,
				weights);
		}

		// Mesh schema v1: no vertex-color block.
		private static IDto ReadMeshV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);
			string materialName = ReadString(reader);

			int vertexCount = reader.ReadInt32();
			Vector3[] vertices = new Vector3[vertexCount];
			for (int i = 0; i < vertexCount; i++)
				vertices[i] = ReadVector3(reader);

			int normalCount = reader.ReadInt32();
			Vector3[] normals = new Vector3[normalCount];
			for (int i = 0; i < normalCount; i++)
				normals[i] = ReadVector3(reader);

			int uvCount = reader.ReadInt32();
			System.Numerics.Vector2[] uvs = new System.Numerics.Vector2[uvCount];
			for (int i = 0; i < uvCount; i++)
				uvs[i] = ReadVector2(reader);

			int[] indices = ReadIntArray(reader);

			int weightCount = reader.ReadInt32();
			BoneWeightDto[] weights = new BoneWeightDto[weightCount];
			for (int i = 0; i < weightCount; i++)
			{
				int[] boneIndices = ReadIntArray(reader);

				int valueCount = reader.ReadInt32();
				float[] values = new float[valueCount];
				for (int w = 0; w < valueCount; w++)
					values[w] = reader.ReadSingle();

				weights[i] = new BoneWeightDto(boneIndices, values);
			}

			return new MeshDto(
				version,
				name,
				materialName,
				vertices,
				normals,
				uvs,
				indices,
				weights);
		}

		// v1 → v2 migration: legacy meshes simply have no vertex-color layer
		// (an empty Colors array — never invented colors).
		private static IDto MigrateMeshV1ToV2(IDto dto)
		{
			MeshDto legacy = (MeshDto)dto;

			return new MeshDto(
				legacy.Name,
				legacy.MaterialName,
				legacy.Vertices,
				legacy.Normals,
				legacy.UVs,
				null,
				legacy.Indices,
				legacy.BoneWeights);
		}

		// ------------------------------------------------------------------
		// Material (v1)
		// ------------------------------------------------------------------

		private static void WriteMaterial(BinaryWriter writer, IMaterialDto dto)
		{
			WriteString(writer, dto.Name);

			MaterialPropertyDto[] properties = dto.Properties;
			writer.Write(properties.Length);
			for (int i = 0; i < properties.Length; i++)
			{
				WriteString(writer, properties[i].Name);
				writer.Write((int)properties[i].Type);
				writer.Write(properties[i].Scalar);
				writer.Write(properties[i].X);
				writer.Write(properties[i].Y);
				writer.Write(properties[i].Z);
				writer.Write(properties[i].W);
				WriteString(writer, properties[i].Text);
			}

			TextureSlotDto[] slots = dto.TextureSlots;
			writer.Write(slots.Length);
			for (int i = 0; i < slots.Length; i++)
			{
				WriteString(writer, slots[i].Slot);
				WriteString(writer, slots[i].TextureName);
			}
		}

		private static IDto ReadMaterialV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);

			int propertyCount = reader.ReadInt32();
			MaterialPropertyDto[] properties = new MaterialPropertyDto[propertyCount];
			for (int i = 0; i < propertyCount; i++)
			{
				string propertyName = ReadString(reader);
				int typeRaw = reader.ReadInt32();
				float scalar = reader.ReadSingle();
				float x = reader.ReadSingle();
				float y = reader.ReadSingle();
				float z = reader.ReadSingle();
				float w = reader.ReadSingle();
				string text = ReadString(reader);

				EMaterialPropertyType type = (EMaterialPropertyType)typeRaw;

				switch (type)
				{
					case EMaterialPropertyType.Scalar:
						properties[i] = MaterialPropertyDto.CreateScalar(propertyName, scalar);
						break;

					case EMaterialPropertyType.Color:
						properties[i] = MaterialPropertyDto.CreateColor(propertyName, x, y, z, w);
						break;

					case EMaterialPropertyType.Vector:
						properties[i] = MaterialPropertyDto.CreateVector(propertyName, x, y, z, w);
						break;

					case EMaterialPropertyType.Text:
						properties[i] = MaterialPropertyDto.CreateText(propertyName, text);
						break;

					default:
						throw new DtoFormatException("Unknown material property type tag: " + typeRaw + ".");
				}
			}

			int slotCount = reader.ReadInt32();
			TextureSlotDto[] slots = new TextureSlotDto[slotCount];
			for (int i = 0; i < slotCount; i++)
				slots[i] = new TextureSlotDto(ReadString(reader), ReadString(reader));

			return new MaterialDto(version, name, properties, slots);
		}

		// ------------------------------------------------------------------
		// Texture (v1)
		// ------------------------------------------------------------------

		private static void WriteTexture(BinaryWriter writer, ITextureDto dto)
		{
			WriteString(writer, dto.Name);
			writer.Write(dto.Width);
			writer.Write(dto.Height);
			writer.Write(dto.Channels);
			WriteString(writer, dto.Codec);
			WriteByteArray(writer, dto.Pixels);
		}

		private static IDto ReadTextureV1(BinaryReader reader, int version)
		{
			return new TextureDto(
				version,
				ReadString(reader),
				reader.ReadInt32(),
				reader.ReadInt32(),
				reader.ReadInt32(),
				ReadString(reader),
				ReadByteArray(reader));
		}

		// ------------------------------------------------------------------
		// Animation (v1)
		// ------------------------------------------------------------------

		private static void WriteAnimation(BinaryWriter writer, IAnimationDto dto)
		{
			WriteString(writer, dto.Name);
			WriteString(writer, dto.SkeletonName);
			writer.Write(dto.Duration);
			writer.Write(dto.TicksPerSecond);

			AnimationChannelDto[] channels = dto.Channels;
			writer.Write(channels.Length);

			for (int i = 0; i < channels.Length; i++)
			{
				AnimationChannelDto channel = channels[i];

				WriteString(writer, channel.NodeName);

				double[] positionTimes = channel.PositionKeyTimes ?? new double[0];
				Vector3[] positionKeys = channel.PositionKeys ?? new Vector3[0];
				writer.Write(positionKeys.Length);
				for (int k = 0; k < positionKeys.Length; k++)
				{
					writer.Write(k < positionTimes.Length ? positionTimes[k] : 0d);
					WriteVector3(writer, positionKeys[k]);
				}

				double[] rotationTimes = channel.RotationKeyTimes ?? new double[0];
				System.Numerics.Quaternion[] rotationKeys =
					channel.RotationKeys ?? new System.Numerics.Quaternion[0];
				writer.Write(rotationKeys.Length);
				for (int k = 0; k < rotationKeys.Length; k++)
				{
					writer.Write(k < rotationTimes.Length ? rotationTimes[k] : 0d);
					WriteQuaternion(writer, rotationKeys[k]);
				}

				double[] scaleTimes = channel.ScaleKeyTimes ?? new double[0];
				Vector3[] scaleKeys = channel.ScaleKeys ?? new Vector3[0];
				writer.Write(scaleKeys.Length);
				for (int k = 0; k < scaleKeys.Length; k++)
				{
					writer.Write(k < scaleTimes.Length ? scaleTimes[k] : 0d);
					WriteVector3(writer, scaleKeys[k]);
				}
			}
		}

		private static IDto ReadAnimationV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);
			string skeletonName = ReadString(reader);
			double duration = reader.ReadDouble();
			double ticksPerSecond = reader.ReadDouble();

			int channelCount = reader.ReadInt32();
			AnimationChannelDto[] channels = new AnimationChannelDto[channelCount];

			for (int i = 0; i < channelCount; i++)
			{
				string nodeName = ReadString(reader);

				int positionCount = reader.ReadInt32();
				double[] positionTimes = new double[positionCount];
				Vector3[] positionKeys = new Vector3[positionCount];
				for (int k = 0; k < positionCount; k++)
				{
					positionTimes[k] = reader.ReadDouble();
					positionKeys[k] = ReadVector3(reader);
				}

				int rotationCount = reader.ReadInt32();
				double[] rotationTimes = new double[rotationCount];
				System.Numerics.Quaternion[] rotationKeys = new System.Numerics.Quaternion[rotationCount];
				for (int k = 0; k < rotationCount; k++)
				{
					rotationTimes[k] = reader.ReadDouble();
					rotationKeys[k] = ReadQuaternion(reader);
				}

				int scaleCount = reader.ReadInt32();
				double[] scaleTimes = new double[scaleCount];
				Vector3[] scaleKeys = new Vector3[scaleCount];
				for (int k = 0; k < scaleCount; k++)
				{
					scaleTimes[k] = reader.ReadDouble();
					scaleKeys[k] = ReadVector3(reader);
				}

				channels[i] = new AnimationChannelDto(
					nodeName,
					positionTimes,
					positionKeys,
					rotationTimes,
					rotationKeys,
					scaleTimes,
					scaleKeys);
			}

			return new AnimationDto(
				version,
				name,
				skeletonName,
				duration,
				ticksPerSecond,
				channels);
		}

		// ------------------------------------------------------------------
		// Skeleton (v1)
		// ------------------------------------------------------------------

		private static void WriteSkeleton(BinaryWriter writer, ISkeletonDto dto)
		{
			WriteString(writer, dto.Name);

			BoneDto[] bones = dto.Bones;
			writer.Write(bones.Length);

			for (int i = 0; i < bones.Length; i++)
			{
				WriteString(writer, bones[i].Name);
				writer.Write(bones[i].ParentIndex);
				WriteMatrix(writer, bones[i].InverseBindPose);
			}
		}

		private static IDto ReadSkeletonV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);

			int boneCount = reader.ReadInt32();
			BoneDto[] bones = new BoneDto[boneCount];

			for (int i = 0; i < boneCount; i++)
			{
				string boneName = ReadString(reader);
				int parentIndex = reader.ReadInt32();
				System.Numerics.Matrix4x4 inverseBindPose = ReadMatrix(reader);

				bones[i] = new BoneDto(boneName, parentIndex, inverseBindPose);
			}

			return new SkeletonDto(version, name, bones);
		}

		// ------------------------------------------------------------------
		// Scene (v1)
		// ------------------------------------------------------------------

		private static void WriteScene(BinaryWriter writer, ISceneDto dto)
		{
			WriteString(writer, dto.Name);

			SceneNodeDto[] nodes = dto.Nodes;
			writer.Write(nodes.Length);

			for (int i = 0; i < nodes.Length; i++)
			{
				WriteString(writer, nodes[i].Name);
				WriteMatrix(writer, nodes[i].LocalTransform);
				WriteIntArray(writer, nodes[i].MeshIndices ?? new int[0]);
				WriteStringArray(writer, nodes[i].Children ?? new string[0]);
			}

			WriteStringArray(writer, dto.MeshNames);
			WriteStringArray(writer, dto.MaterialNames);
			WriteStringArray(writer, dto.AnimationNames);
			WriteString(writer, dto.SkeletonName);
		}

		private static IDto ReadSceneV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);

			int nodeCount = reader.ReadInt32();
			SceneNodeDto[] nodes = new SceneNodeDto[nodeCount];

			for (int i = 0; i < nodeCount; i++)
			{
				string nodeName = ReadString(reader);
				System.Numerics.Matrix4x4 transform = ReadMatrix(reader);
				int[] meshIndices = ReadIntArray(reader);
				string[] children = ReadStringArray(reader);

				nodes[i] = new SceneNodeDto(nodeName, transform, meshIndices, children);
			}

			string[] meshNames = ReadStringArray(reader);
			string[] materialNames = ReadStringArray(reader);
			string[] animationNames = ReadStringArray(reader);
			string skeletonName = ReadString(reader);

			return new SceneDto(
				version,
				name,
				nodes,
				meshNames,
				materialNames,
				animationNames,
				skeletonName);
		}

		// ------------------------------------------------------------------
		// Manifest fragment (v1)
		// ------------------------------------------------------------------

		private static void WriteManifestFragment(BinaryWriter writer, IManifestFragmentDto dto)
		{
			WriteString(writer, dto.Name);

			ManifestFragmentEntryDto[] entries = dto.Entries;
			writer.Write(entries.Length);
			for (int i = 0; i < entries.Length; i++)
			{
				WriteGuid(writer, entries[i].Guid);
				WriteString(writer, entries[i].Name);
				WriteString(writer, entries[i].TypeTag);
				WriteString(writer, entries[i].Path);
				writer.Write(entries[i].EstimatedBytes);
			}

			ManifestFragmentDependencyDto[] dependencies = dto.Dependencies;
			writer.Write(dependencies.Length);
			for (int i = 0; i < dependencies.Length; i++)
			{
				WriteGuid(writer, dependencies[i].From);
				WriteGuid(writer, dependencies[i].To);
			}

			ManifestFragmentChainlinkDto[] chainlinks = dto.Chainlinks;
			writer.Write(chainlinks.Length);
			for (int i = 0; i < chainlinks.Length; i++)
			{
				WriteString(writer, chainlinks[i].Name);
				writer.Write(chainlinks[i].Priority);
				WriteGuid(writer, chainlinks[i].Guid);
			}
		}

		private static IDto ReadManifestFragmentV1(BinaryReader reader, int version)
		{
			string name = ReadString(reader);

			int entryCount = reader.ReadInt32();
			ManifestFragmentEntryDto[] entries = new ManifestFragmentEntryDto[entryCount];
			for (int i = 0; i < entryCount; i++)
			{
				Guid guid = ReadGuid(reader);
				string entryName = ReadString(reader);
				string typeTag = ReadString(reader);
				string path = ReadString(reader);
				int estimatedBytes = reader.ReadInt32();

				entries[i] = new ManifestFragmentEntryDto(guid, entryName, typeTag, path, estimatedBytes);
			}

			int dependencyCount = reader.ReadInt32();
			ManifestFragmentDependencyDto[] dependencies = new ManifestFragmentDependencyDto[dependencyCount];
			for (int i = 0; i < dependencyCount; i++)
				dependencies[i] = new ManifestFragmentDependencyDto(ReadGuid(reader), ReadGuid(reader));

			int chainlinkCount = reader.ReadInt32();
			ManifestFragmentChainlinkDto[] chainlinks = new ManifestFragmentChainlinkDto[chainlinkCount];
			for (int i = 0; i < chainlinkCount; i++)
			{
				string chainlinkName = ReadString(reader);
				int priority = reader.ReadInt32();
				Guid guid = ReadGuid(reader);

				chainlinks[i] = new ManifestFragmentChainlinkDto(chainlinkName, priority, guid);
			}

			return new ManifestFragmentDto(version, name, entries, dependencies, chainlinks);
		}
	}
}
