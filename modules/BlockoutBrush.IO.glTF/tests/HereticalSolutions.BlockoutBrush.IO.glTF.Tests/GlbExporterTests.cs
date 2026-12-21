using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.IO.Tests
{
    /// <summary>Fixtures for the glTF binary (.glb) exporter: exporter identity,
    /// registration through the plugin registry, and structural assertions over
    /// the actually exported GLB container (header + JSON chunk).</summary>
    public class GlbExporterTests
    {
        [Test]
        public void GlbExporter_Identity_MatchesTheDocumentPluginContract()
        {
            var exporter = new GlbExporter();
            Assert.IsInstanceOf<IDocumentExporter>(exporter);
            Assert.AreEqual("glb", exporter.Id);
            Assert.AreEqual(".glb", exporter.FileExtension);
        }

        [Test]
        public void GlbExporter_Registers_InTheExporterRegistry_FindsByExtension()
        {
            var registry = new ExporterRegistry();
            registry.Register(new GlbExporter());

            var found = registry.FindExporter(".glb");
            Assert.NotNull(found);
            Assert.AreEqual("glb", found.Id);
            Assert.AreEqual(".glb", found.FileExtension);
            Assert.IsNull(registry.FindExporter(".map-valve220"));
        }

        [Test]
        public void Export_SingleBrush_WritesGlb2ContainerWithOneMeshAndPrimitive()
        {
            var document = new BrushDocument();
            document.Root.Children.Add(new BrushNode
            {
                Name = "Wall",
                Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2f, 2f, 2f)),
                Parent = document.Root,
            });

            var gltf = ExportToGltfJson(document);
            Assert.AreEqual("2.0", gltf.GetProperty("asset").GetProperty("version").GetString());

            var meshes = gltf.GetProperty("meshes");
            Assert.AreEqual(1, meshes.GetArrayLength());
            Assert.AreEqual("Wall", meshes[0].GetProperty("name").GetString());

            var primitives = meshes[0].GetProperty("primitives");
            Assert.AreEqual(1, primitives.GetArrayLength());
            var attributes = primitives[0].GetProperty("attributes");
            Assert.IsTrue(attributes.TryGetProperty("POSITION", out var position));
            Assert.IsTrue(attributes.TryGetProperty("NORMAL", out var normal));
            var accessors = gltf.GetProperty("accessors");
            Assert.AreEqual(accessors[position.GetInt32()].GetProperty("count").GetInt32(),
                            accessors[normal.GetInt32()].GetProperty("count").GetInt32());
            var vertexCount = accessors[position.GetInt32()].GetProperty("count").GetInt32();
            Assert.Greater(vertexCount, 0);
            Assert.AreEqual(0, vertexCount % 3);

            // The single default-material group exports one material.
            var materials = gltf.GetProperty("materials");
            Assert.AreEqual(1, materials.GetArrayLength());
            Assert.AreEqual("dev/grid_default", materials[0].GetProperty("name").GetString());
        }

        [Test]
        public void Export_TwoBrushes_WritesOneMeshPerBrushAndReusesTheSharedMaterial()
        {
            var document = new BrushDocument();
            document.Root.Children.Add(new BrushNode
            {
                Name = "Alpha",
                Brush = BrushFactory.Box(new Vector3(-2f, 0f, 0f), new Vector3(2f, 2f, 2f)),
                Parent = document.Root,
            });
            document.Root.Children.Add(new BrushNode
            {
                Name = "Beta",
                Brush = BrushFactory.Box(new Vector3(2f, 0f, 0f), new Vector3(2f, 2f, 2f)),
                Parent = document.Root,
            });

            var gltf = ExportToGltfJson(document);
            var meshes = gltf.GetProperty("meshes");
            Assert.AreEqual(2, meshes.GetArrayLength());
            var names = new List<string>();
            foreach (var mesh in meshes.EnumerateArray())
                names.Add(mesh.GetProperty("name").GetString());
            Assert.IsTrue(names.Contains("Alpha") && names.Contains("Beta"));

            // Both brushes use the default material; the export-wide material
            // cache deduplicates it into a single glTF material.
            Assert.AreEqual(1, gltf.GetProperty("materials").GetArrayLength());
        }

        [Test]
        public void Export_BrushWithTwoMaterialGroups_WritesOnePrimitivePerMaterial()
        {
            var document = new BrushDocument();
            document.Root.Children.Add(new BrushNode
            {
                Name = "SplitBox",
                Brush = BoxWithMaterials("mat/top", "mat/bottom"),
                Parent = document.Root,
            });

            var gltf = ExportToGltfJson(document);
            var mesh = gltf.GetProperty("meshes")[0];
            var primitives = mesh.GetProperty("primitives");
            Assert.AreEqual(2, primitives.GetArrayLength());

            var materialNames = new List<string>();
            foreach (var primitive in primitives.EnumerateArray())
            {
                var materialIndex = primitive.GetProperty("material").GetInt32();
                materialNames.Add(gltf.GetProperty("materials")[materialIndex]
                    .GetProperty("name").GetString());
            }
            Assert.IsTrue(materialNames.Contains("mat/top"));
            Assert.IsTrue(materialNames.Contains("mat/bottom"));
            Assert.AreEqual(2, gltf.GetProperty("materials").GetArrayLength());
        }

        [Test]
        public void Export_FacesWithoutMaterial_FallsBackToTheDevelopmentMaterial()
        {
            // The three top faces carry no material id: the exporter groups
            // them under the development material instead of dropping them.
            var document = new BrushDocument();
            document.Root.Children.Add(new BrushNode
            {
                Name = "UntaggedBox",
                Brush = BoxWithMaterials(null, "mat/bottom"),
                Parent = document.Root,
            });

            var gltf = ExportToGltfJson(document);
            var mesh = gltf.GetProperty("meshes")[0];
            Assert.AreEqual(2, mesh.GetProperty("primitives").GetArrayLength());

            var materialNames = new List<string>();
            foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                var materialIndex = primitive.GetProperty("material").GetInt32();
                materialNames.Add(gltf.GetProperty("materials")[materialIndex]
                    .GetProperty("name").GetString());
            }
            Assert.IsTrue(materialNames.Contains("dev/grid_default"));
            Assert.IsTrue(materialNames.Contains("mat/bottom"));
        }

        [Test]
        public void Export_DocumentWithoutBrushes_WritesAContainerWithoutMeshes()
        {
            var document = new BrushDocument();
            document.Root.Children.Add(new GroupNode { Name = "Empty", IsLayer = true, Parent = document.Root });

            var gltf = ExportToGltfJson(document);
            Assert.AreEqual("2.0", gltf.GetProperty("asset").GetProperty("version").GetString());
            Assert.IsFalse(gltf.TryGetProperty("meshes", out var meshes) && meshes.GetArrayLength() > 0);
        }

        /// <summary>A 2x2x2 box centered at the origin (BrushFactory's plane
        /// pattern) with the top three planes tagged <paramref name="top"/> and
        /// the bottom three tagged <paramref name="bottom"/> (either may be
        /// null to exercise the development-material fallback).</summary>
        private static Brush BoxWithMaterials(string top, string bottom)
        {
            return new Brush(new[]
            {
                new BrushFace(new BrushPlane(Vector3.UnitX, 1f), top, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitY, 1f), top, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitZ, 1f), top, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitX, 1f), bottom, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitY, 1f), bottom, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitZ, 1f), bottom, UvAxes.Default),
            });
        }

        /// <summary>Exports the document and validates the GLB container: the
        /// "glTF" magic, version 2, the declared total length, and the JSON
        /// chunk — returned as a detached element for structural assertions.</summary>
        private static JsonElement ExportToGltfJson(BrushDocument document)
        {
            var stream = new MemoryStream();
            new GlbExporter().Export(document, stream);
            var bytes = stream.ToArray();

            Assert.AreEqual((byte)'g', bytes[0]);
            Assert.AreEqual((byte)'l', bytes[1]);
            Assert.AreEqual((byte)'T', bytes[2]);
            Assert.AreEqual((byte)'F', bytes[3]);
            Assert.AreEqual(2u, BitConverter.ToUInt32(bytes, 4));
            Assert.AreEqual((uint)bytes.Length, BitConverter.ToUInt32(bytes, 8));

            Assert.AreEqual((byte)'J', bytes[12 + 4]);
            Assert.AreEqual((byte)'S', bytes[12 + 5]);
            Assert.AreEqual((byte)'O', bytes[12 + 6]);
            Assert.AreEqual((byte)'N', bytes[12 + 7]);
            var jsonLength = BitConverter.ToUInt32(bytes, 12);
            var jsonText = Encoding.UTF8.GetString(bytes, 20, (int)jsonLength);
            return JsonDocument.Parse(jsonText).RootElement.Clone();
        }
    }
}