using System;
using System.IO;
using System.Numerics;
using System.Text;

using HereticalSolutions.Math;
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.IO;
using HereticalSolutions.MeshGeneration.Persistence;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.Persistence.Tests
{
	[TestFixture]
	public class PersistenceMeshIOMediumRoundTripTests
	{
		private static MeshData CreateMesh(
			bool withNormals,
			bool withUV)
		{
			var mesh = new MeshData
			{
				Vertices = new[]
				{
					new Vector3(0.5f, -1.25f, 2.0f),
					new Vector3(-3.75f, 0.125f, 4.5f),
					new Vector3(1.0f, 1.0f, -2.5f),
					new Vector3(-0.5f, 6.25f, 0.75f)
				},
				Indices = new[] { 0, 1, 2, 2, 3, 0 }
			};

			if (withNormals)
			{
				mesh.Normals = new[]
				{
					new Vector3(0f, 1f, 0f),
					new Vector3(0f, 0.5f, 0.5f),
					new Vector3(-1f, 0f, 0f),
					new Vector3(0.25f, -0.75f, 0f)
				};
			}

			if (withUV)
			{
				mesh.UV = new[]
				{
					new Vector2(0.0f, 0.0f),
					new Vector2(1.0f, 0.0f),
					new Vector2(0.0f, 1.0f),
					new Vector2(0.5f, 0.5f)
				};
			}

			return mesh;
		}

		[Test]
		public void SerializeDeserialize_MeshWithNormalsAndUV_RoundTripsExactly()
		{
			var mesh = CreateMesh(
				true,
				true);

			byte[] bytes = PersistenceMeshIO.SerializeToBytes(
				mesh);

			MeshData restored = PersistenceMeshIO.DeserializeFromBytes(
				bytes);

			CollectionAssert.AreEqual(mesh.Vertices, restored.Vertices);
			CollectionAssert.AreEqual(mesh.Normals, restored.Normals);
			CollectionAssert.AreEqual(mesh.UV, restored.UV);
			CollectionAssert.AreEqual(mesh.Indices, restored.Indices);

			Assert.AreEqual(mesh.VertexCount, restored.VertexCount);
			Assert.AreEqual(mesh.TriangleCount, restored.TriangleCount);
		}

		[Test]
		public void SerializeDeserialize_PositionsOnly_PreservesNullNormalsAndUV()
		{
			var mesh = CreateMesh(
				false,
				false);

			byte[] bytes = PersistenceMeshIO.SerializeToBytes(
				mesh);

			MeshData restored = PersistenceMeshIO.DeserializeFromBytes(
				bytes);

			CollectionAssert.AreEqual(mesh.Vertices, restored.Vertices);
			CollectionAssert.AreEqual(mesh.Indices, restored.Indices);

			Assert.IsNull(restored.Normals);
			Assert.IsNull(restored.UV);
		}

		[Test]
		public void SerializeDeserialize_EmptyMesh_RoundTripsEmpty()
		{
			var mesh = new MeshData
			{
				Vertices = new Vector3[0],
				Indices = new int[0]
			};

			byte[] bytes = PersistenceMeshIO.SerializeToBytes(
				mesh);

			MeshData restored = PersistenceMeshIO.DeserializeFromBytes(
				bytes);

			Assert.AreEqual(0, restored.VertexCount);
			Assert.AreEqual(0, restored.TriangleCount);
			Assert.AreEqual(0, restored.Vertices.Length);
			Assert.AreEqual(0, restored.Indices.Length);
			Assert.IsNull(restored.Normals);
			Assert.IsNull(restored.UV);
		}

		[Test]
		public void SerializeToBytes_ProducesExactBinaryLayout()
		{
			var mesh = CreateMesh(
				true,
				true);

			byte[] bytes = PersistenceMeshIO.SerializeToBytes(
				mesh);

			// The carried wire format: two little-endian int32 counts, two
			// attribute flags, then vertices, normals, UV, and indices as raw
			// arrays (BinaryWriter writes each float as its raw 4 bytes).
			int expectedLength =
				4 + 4 + 1 + 1
				+ mesh.VertexCount * 3 * 4
				+ mesh.VertexCount * 3 * 4
				+ mesh.VertexCount * 2 * 4
				+ mesh.TriangleCount * 3 * 4;

			Assert.AreEqual(expectedLength, bytes.Length);

			CollectionAssert.AreEqual(new byte[] { 4, 0, 0, 0 }, bytes[0..4]);
			CollectionAssert.AreEqual(new byte[] { 2, 0, 0, 0 }, bytes[4..8]);
			Assert.AreEqual(1, bytes[8]);
			Assert.AreEqual(1, bytes[9]);
		}

		[Test]
		public void DeserializeFromBytes_ForgedTriangleCount_ThrowsOverflow()
		{
			// The deserializer trusts the header: a forged triangle count
			// whose triple wraps negative makes the index allocation throw
			// before any payload is read. Carried source behavior, pinned
			// rather than fixed.
			var header = new byte[10];

			header[0] = 0;
			header[1] = 0;
			header[2] = 0;
			header[3] = 0;

			header[4] = 0x00;
			header[5] = 0x00;
			header[6] = 0x00;
			header[7] = 0x40;

			header[8] = 0;
			header[9] = 0;

			Assert.Throws<OverflowException>(
				() => PersistenceMeshIO.DeserializeFromBytes(header));
		}

		[Test]
		public void DeserializeFromBytes_EmptyBytes_ThrowsEndOfStream()
		{
			Assert.Throws<EndOfStreamException>(
				() => PersistenceMeshIO.DeserializeFromBytes(new byte[0]));
		}
	}

	[TestFixture]
	public class PersistenceMeshIOAssimpTests
	{
		[Test]
		public void ImportFromBytes_ObjContent_ImportsTriangleMesh()
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				Assert.Ignore("Assimp native not available");
			}

			const string obj =
				"v 0 0 0\n" +
				"v 1 0 0\n" +
				"v 0 1 0\n" +
				"f 1 2 3\n";

			MeshData[] meshes = PersistenceMeshIO.ImportFromBytes(
				Encoding.UTF8.GetBytes(obj),
				"obj");

			Assert.AreEqual(1, meshes.Length);
			Assert.AreEqual(3, meshes[0].VertexCount);
			Assert.AreEqual(1, meshes[0].TriangleCount);
		}

		[Test]
		public void ExportToBytes_ObjBlob_ReImportsThroughAssimp()
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				Assert.Ignore("Assimp native not available");
			}

			var box = new MeshFactory().Generate(EPrimitive.Box);

			byte[] blob = PersistenceMeshIO.ExportToBytes(
				box,
				EMeshFormat.Obj);

			Assert.Greater(blob.Length, 0);

			MeshData[] imported = PersistenceMeshIO.ImportFromBytes(
				blob,
				"obj");

			Assert.AreEqual(1, imported.Length);
			Assert.Greater(imported[0].VertexCount, 0);
			Assert.Greater(imported[0].TriangleCount, 0);

			Bounds3 expected = box.Bounds;
			Bounds3 actual = imported[0].Bounds;

			Assert.AreEqual(expected.Min.X, actual.Min.X, 1e-4f);
			Assert.AreEqual(expected.Min.Y, actual.Min.Y, 1e-4f);
			Assert.AreEqual(expected.Min.Z, actual.Min.Z, 1e-4f);
			Assert.AreEqual(expected.Max.X, actual.Max.X, 1e-4f);
			Assert.AreEqual(expected.Max.Y, actual.Max.Y, 1e-4f);
			Assert.AreEqual(expected.Max.Z, actual.Max.Z, 1e-4f);
		}
	}
}