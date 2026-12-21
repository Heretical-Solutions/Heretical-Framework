using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using HereticalSolutions.BlockoutBrush;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>
    /// Valve 220 .map export + Valve 220 / Standard .map import.
    ///
    /// Valve 220 face record:
    ///   ( p1 ) ( p2 ) ( p3 ) material [ux uy uz ushift] [vx vy vz vshift] rot sx sy
    /// Standard (classic/Quake) face record:
    ///   ( p1 ) ( p2 ) ( p3 ) material xshift yshift rot xscale yscale
    ///
    /// Standard import converts to UvAxes by projecting onto the dominant
    /// plane axes (lossy approximation); Valve 220 round-trips losslessly.
    /// Compatibility target: exports must open in TrenchBroom.
    /// </summary>
    public static class ValveMapFormat
    {
        public static void WriteValve220(BrushDocument doc, TextWriter w)
        {
            w.WriteLine("// entity 0");
            w.WriteLine("{");
            w.WriteLine("\"classname\" \"worldspawn\"");
            int solid = 0;
            foreach (var node in doc.AllNodes())
            {
                if (node is BrushNode b)
                {
                    w.WriteLine("// solid " + solid++);
                    w.WriteLine("{");
                    foreach (var f in b.Brush.Faces)
                    {
                        var p1 = f.Plane.Normal * f.Plane.Distance;
                        // Two more points spanning the plane. Emit (p1, p2, p3)
                        // CCW seen from outside (cross(p2-p1, p3-p1) = +n) per
                        // the .map convention — TrenchBroom compatibility.
                        f.Plane.ComputeBasis(out var u, out var v);
                        var p2 = p1 + u;
                        var p3 = p1 + v;
                        w.WriteLine(
                            $"{P(p1)} {P(p2)} {P(p3)} {f.MaterialId} " +
                            $"[ {F(f.Uv.UAxis.X)} {F(f.Uv.UAxis.Y)} {F(f.Uv.UAxis.Z)} {F(f.Uv.UAxis.W)} ] " +
                            $"[ {F(f.Uv.VAxis.X)} {F(f.Uv.VAxis.Y)} {F(f.Uv.VAxis.Z)} {F(f.Uv.VAxis.W)} ] " +
                            $"{F(f.Uv.Rotation)} {F(f.Uv.Scale.X)} {F(f.Uv.Scale.Y)}");
                    }
                    w.WriteLine("}");
                }
            }
            w.WriteLine("}");
        }

        public static BrushDocument Read(TextReader r)
        {
            var doc = new BrushDocument();
            string line;
            int lineNo = 0;
            BrushNode current = null;
            List<BrushFace> faces = null;

            while ((line = r.ReadLine()) != null)
            {
                lineNo++;
                line = line.Trim();
                if (line.Length == 0 || line.StartsWith("//")) continue;

                if (line == "{")
                {
                    current = null; // entity-level block; a following "{" at entity depth starts a solid
                    continue;
                }
                if (line == "}")
                {
                    if (current != null)
                    {
                        var brush = BrushFactory.TryCreate(faces);
                        if (brush != null)
                        {
                            current.Brush = brush;
                            doc.Root.Children.Add(current);
                            current.Parent = doc.Root;
                        }
                        current = null; faces = null;
                    }
                    continue;
                }
                if (line.StartsWith("\"")) continue; // entity keyvalues — entity records are not imported
                if (line.StartsWith("("))
                {
                    if (current == null)
                    {
                        current = new BrushNode { Name = $"solid_{doc.Root.Children.Count}" };
                        faces = new List<BrushFace>();
                    }
                    var face = ParseFace(line, lineNo);
                    if (face != null) faces.Add(face);
                }
            }
            return doc;
        }

        private static BrushFace ParseFace(string line, int lineNo)
        {
            // Normalize: ( a b c ) -> tokens; brackets retained to detect 220 vs Standard.
            var cleaned = line.Replace("(", " ( ").Replace(")", " ) ")
                              .Replace("[", " [ ").Replace("]", " ] ");
            var t = BmapFormat.Tokenize(cleaned);
            // tokens: ( x y z ) ( x y z ) ( x y z ) material ...tail
            if (t.Count < 16) throw new IOException($"Malformed face line {lineNo}: {line}");
            var p1 = V(t, 1); var p2 = V(t, 6); var p3 = V(t, 11);
            string material = t[15];
            var tail = t.GetRange(16, t.Count - 16);

            var plane = BrushPlane.FromPoints(p1, p2, p3); // .map winding: p1,p2,p3 CCW from outside
            UvAxes uv;
            if (tail.Count > 0 && tail[0] == "[")
            {
                // Valve 220: [ ux uy uz us ] [ vx vy vz vs ] rot sx sy
                if (tail.Count < 15 || tail[5] != "]" || tail[6] != "[" || tail[11] != "]")
                    throw new IOException($"Malformed Valve 220 UV block (line {lineNo})");
                uv = new UvAxes
                {
                    UAxis = new Vector4(N(tail[1]), N(tail[2]), N(tail[3]), N(tail[4])),
                    VAxis = new Vector4(N(tail[7]), N(tail[8]), N(tail[9]), N(tail[10])),
                    Rotation = N(tail[12]),
                    Scale = new Vector2(N(tail[13]), N(tail[14])),
                };
            }
            else if (tail.Count >= 5)
            {
                // Standard: xshift yshift rot xscale yscale — approximate via
                // dominant-axis projection (documented lossy import path).
                uv = StandardProjection(plane.Normal);
                uv.UAxis = new Vector4(uv.UAxis.X, uv.UAxis.Y, uv.UAxis.Z, N(tail[0]));
                uv.VAxis = new Vector4(uv.VAxis.X, uv.VAxis.Y, uv.VAxis.Z, N(tail[1]));
                uv.Rotation = N(tail[2]);
                uv.Scale = new Vector2(N(tail[3]), N(tail[4]));
            }
            else
            {
                uv = StandardProjection(plane.Normal);
            }
            return new BrushFace(plane, material, uv);
        }

        /// <summary>Classic Quake dominant-axis texture projection.</summary>
        public static UvAxes StandardProjection(Vector3 n)
        {
            var abs = new Vector3(System.Math.Abs(n.X), System.Math.Abs(n.Y), System.Math.Abs(n.Z));
            Vector4 u, v;
            if (abs.Z >= abs.X && abs.Z >= abs.Y) { u = new Vector4(1, 0, 0, 0); v = new Vector4(0, -1, 0, 0); }
            else if (abs.X >= abs.Y)              { u = new Vector4(0, 1, 0, 0); v = new Vector4(0, 0, -1, 0); }
            else                                   { u = new Vector4(1, 0, 0, 0); v = new Vector4(0, 0, -1, 0); }
            return new UvAxes { UAxis = u, VAxis = v, Rotation = 0f, Scale = Vector2.One };
        }

        private static Vector3 V(List<string> t, int i) => new Vector3(N(t[i]), N(t[i + 1]), N(t[i + 2]));
        private static string P(Vector3 p) => $"( {F(p.X)} {F(p.Y)} {F(p.Z)} )";
        private static string F(float v) => Formatting.F(v);
        private static float N(string s) => Formatting.N(s);
    }

    public sealed class Valve220Exporter : IDocumentExporter
    {
        public string Id => "map-valve220";
        public string FileExtension => ".map";
        public void Export(BrushDocument document, Stream destination)
        {
            using var w = new StreamWriter(destination, System.Text.Encoding.UTF8, 4096, leaveOpen: true);
            ValveMapFormat.WriteValve220(document, w);
        }
    }

    public sealed class MapImporter : IDocumentImporter
    {
        public string Id => "map";
        public string FileExtension => ".map";
        public BrushDocument Import(Stream source)
        {
            using var r = new StreamReader(source, System.Text.Encoding.UTF8, true, 4096, leaveOpen: true);
            return ValveMapFormat.Read(r);
        }
    }
}
