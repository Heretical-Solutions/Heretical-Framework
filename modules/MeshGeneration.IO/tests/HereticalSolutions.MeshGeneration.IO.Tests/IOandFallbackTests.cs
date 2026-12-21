using System.IO;
using System.Numerics;

using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.IO;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.IO.Tests
{
	[TestFixture]
	public class FallbackExporterTests
	{
		private string _tempDir;

		[SetUp]
		public void SetUp()
		{
			_tempDir = Path.Combine(
				Path.GetTempPath(),
				"mgio_tests_" + System.Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(_tempDir))
			{
				Directory.Delete(_tempDir, true);
			}
		}

		[Test]
		public void WriteObj_ProducesValidVertices()
		{
			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box.obj");

			new FallbackMeshExporter().Export(box, path, EMeshFormat.Obj);

			Assert.IsTrue(File.Exists(path));

			string content = File.ReadAllText(path);

			Assert.IsTrue(content.Contains("v "), "OBJ should contain vertices");
			Assert.IsTrue(content.Contains("f "), "OBJ should contain faces");
		}

		[Test]
		public void WriteStlBinary_ProducesValidHeader()
		{
			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box.stl");

			new FallbackMeshExporter().Export(box, path, EMeshFormat.StlBinary);

			var bytes = File.ReadAllBytes(path);

			// 80 header + 4 count + 12 tris × 50 bytes each.
			Assert.AreEqual(80 + 4 + 12 * 50, bytes.Length);
		}

		[Test]
		public void WritePly_ProducesHeader()
		{
			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box.ply");

			new FallbackMeshExporter().Export(box, path, EMeshFormat.Ply);

			string content = File.ReadAllText(path);

			Assert.IsTrue(content.StartsWith("ply"));
			Assert.IsTrue(content.Contains("element vertex 24"));
			Assert.IsTrue(content.Contains("element face 12"));
		}

		[Test]
		public void WriteObj_NormalsAndUV_Included()
		{
			var sphere = new MeshFactory().Generate(EPrimitive.UVSphere);

			string path = Path.Combine(_tempDir, "sphere.obj");

			new FallbackMeshExporter().Export(sphere, path, EMeshFormat.Obj);

			string content = File.ReadAllText(path);

			Assert.IsTrue(content.Contains("vn "), "OBJ should contain normals");
			Assert.IsTrue(content.Contains("vt "), "OBJ should contain UVs");
		}
	}

	[TestFixture]
	public class AssimpImporterTests
	{
		private string _tempDir;

		[SetUp]
		public void SetUp()
		{
			_tempDir = Path.Combine(
				Path.GetTempPath(),
				"mgio_tests_" + System.Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(_tempDir))
			{
				Directory.Delete(_tempDir, true);
			}
		}

		[Test]
		public void Import_ObjFile_RoundTrips()
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				Assert.Ignore("Assimp native not available");
			}

			// Write a box via the fallback, import it back via assimp.
			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box.obj");

			new FallbackMeshExporter().Export(box, path, EMeshFormat.Obj);

			var imported = new AssimpMeshImporter().Import(path);

			Assert.AreEqual(1, imported.Length);
			Assert.Greater(imported[0].VertexCount, 0);
			Assert.Greater(imported[0].TriangleCount, 0);
		}
	}

	[TestFixture]
	public class AssimpExporterTests
	{
		private string _tempDir;

		[SetUp]
		public void SetUp()
		{
			_tempDir = Path.Combine(
				Path.GetTempPath(),
				"mgio_tests_" + System.Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(_tempDir))
			{
				Directory.Delete(_tempDir, true);
			}
		}

		[Test]
		public void ExportObj_PreservesGeometryAndNormals()
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				Assert.Ignore("Assimp native not available");
			}

			// Regression: a value-initialized root-node MTransformation is a
			// zero matrix, which made assimp collapse every vertex to the
			// origin ("1 vertex positions", "vn 0 0 0"). The root node must
			// carry the identity transform.
			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box.obj");

			new AssimpMeshExporter().Export(box, path, EMeshFormat.Obj);

			string content = File.ReadAllText(path);

			Assert.IsTrue(
				CountLines(content, "v ") > 1,
				"OBJ must contain more than one collapsed vertex");

			Assert.IsTrue(
				CountLines(content, "vn ") > 0,
				"OBJ must contain normals");

			Assert.IsFalse(
				content.Contains("vn 0 0 0"),
				"Normals were zeroed by a zero root transformation");

			Assert.IsTrue(
				CountLines(content, "f ") > 0,
				"OBJ must contain faces");
		}

		[Test]
		public void ExportObj_AssimpRoundTrip_PreservesBounds()
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				Assert.Ignore("Assimp native not available");
			}

			var box = new MeshFactory().Generate(EPrimitive.Box);

			string path = Path.Combine(_tempDir, "box_rt.obj");

			new AssimpMeshExporter().Export(box, path, EMeshFormat.Obj);

			var imported = new AssimpMeshImporter().Import(path);

			Assert.AreEqual(1, imported.Length);

			var expected = box.Bounds;
			var actual = imported[0].Bounds;

			Assert.AreEqual(expected.Min.X, actual.Min.X, 1e-4f);
			Assert.AreEqual(expected.Min.Y, actual.Min.Y, 1e-4f);
			Assert.AreEqual(expected.Min.Z, actual.Min.Z, 1e-4f);
			Assert.AreEqual(expected.Max.X, actual.Max.X, 1e-4f);
			Assert.AreEqual(expected.Max.Y, actual.Max.Y, 1e-4f);
			Assert.AreEqual(expected.Max.Z, actual.Max.Z, 1e-4f);
		}

		private static int CountLines(string text, string prefix)
		{
			int count = 0;

			foreach (var line in text.Split('\n'))
			{
				if (line.StartsWith(prefix))
				{
					count++;
				}
			}

			return count;
		}
	}
}
