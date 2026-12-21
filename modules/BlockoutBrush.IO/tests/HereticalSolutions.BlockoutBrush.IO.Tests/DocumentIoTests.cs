using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.IO.Tests
{
    /// <summary>Round-trip and convention fixtures for the .bmap and Valve 220
    /// .map formats — the four document-IO tests the source kernel smoke
    /// fixture deferred to the IO layer.</summary>
    public class BmapFormatTests
    {
        [Test]
        public void Bmap_RoundTrip_PreservesStructure()
        {
            var doc = new BrushDocument();
            var grp = new GroupNode { Name = "Rooms", IsLayer = true };
            doc.Root.Children.Add(grp); grp.Parent = doc.Root;
            grp.Children.Add(new BrushNode
            {
                Name = "Wall",
                Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                Parent = grp,
            });
            grp.Children.Add(new LeakOriginNode { Name = "Inside", Position = Vector3.Zero, Parent = grp });

            var stream = new MemoryStream();
            new BmapExporter().Export(doc, stream);
            stream.Position = 0;
            var read = new BmapImporter().Import(stream);

            Assert.AreEqual(1, read.Root.Children.Count);
            var g = read.Root.Children[0] as GroupNode;
            Assert.NotNull(g);
            Assert.IsTrue(g.IsLayer);
            Assert.AreEqual(2, g.Children.Count);
        }

        [Test]
        public void Bmap_MalformedInput_ThrowsIOException()
        {
            // unterminated quote
            var bad1 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("bmap 1\nmeta key \"unterminated"));
            Assert.Throws<IOException>(() => new BmapImporter().Import(bad1));
            // truncated record
            var bad2 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("bmap 1\ngroup"));
            Assert.Throws<IOException>(() => new BmapImporter().Import(bad2));
            // face outside brush
            var bad3 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("bmap 1\nface 1 0 0 1 \"m\" 1 0 0 0 0 -1 0 0 0 1 1"));
            Assert.Throws<IOException>(() => new BmapImporter().Import(bad3));
        }
    }

    public class ValveMapFormatTests
    {
        [Test]
        public void Valve220_FaceConvention_OutwardNormals()
        {
            // Exported triples must be CCW from outside: cross(p2-p1, p3-p1)
            // points along the outward normal. Parse an exported line back and
            // compare normals with the source brush.
            var doc = new BrushDocument();
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            doc.Root.Children.Add(new BrushNode { Name = "B", Brush = box, Parent = doc.Root });
            var stream = new MemoryStream();
            new Valve220Exporter().Export(doc, stream);
            stream.Position = 0;
            var read = new MapImporter().Import(stream);
            BrushNode rb = null;
            foreach (var n in read.AllNodes()) if (n is BrushNode b) rb = b;
            Assert.NotNull(rb);
            // Normals of read brush must match source brush normals (same set).
            foreach (var f in rb.Brush.Faces)
            {
                bool found = false;
                foreach (var sf in box.Faces)
                    if (Vector3.Distance(f.Plane.Normal, sf.Plane.Normal) < 1e-4 &&
                        System.Math.Abs(f.Plane.Distance - sf.Plane.Distance) < 1e-4)
                        found = true;
                Assert.IsTrue(found, $"No matching outward normal for {f.Plane.Normal}");
            }
        }

        [Test]
        public void Valve220_RoundTrip_PreservesSolidCount()
        {
            var doc = new BrushDocument();
            doc.Root.Children.Add(new BrushNode
            {
                Name = "Wall",
                Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                Parent = doc.Root,
            });

            var stream = new MemoryStream();
            new Valve220Exporter().Export(doc, stream);
            stream.Position = 0;
            var read = new MapImporter().Import(stream);

            int solids = 0;
            foreach (var n in read.AllNodes()) if (n is BrushNode) solids++;
            Assert.AreEqual(1, solids);
        }
    }
}