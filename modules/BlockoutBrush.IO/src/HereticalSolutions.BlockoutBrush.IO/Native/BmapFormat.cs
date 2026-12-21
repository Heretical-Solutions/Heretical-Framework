using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using HereticalSolutions.BlockoutBrush;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>
    /// Native .bmap document format. Line-oriented text, stable key
    /// order — diff-friendly. Grammar:
    ///
    ///   bmap 1
    ///   meta key "value"
    ///   group "Name" id [layer] [hidden] [locked]
    ///     ...children...
    ///   end
    ///   brush "Name" id [noseal]
    ///     face nx ny nz dist "material" ux uy uz ushift vx vy vz vshift rot sx sy
    ///   end
    ///   leakorigin "Name" id x y z
    /// </summary>
    public static class BmapFormat
    {
        public const string Header = "bmap 1";

        public static void Write(BrushDocument doc, TextWriter w)
        {
            var inv = CultureInfo.InvariantCulture;
            w.WriteLine(Header);
            foreach (var kv in doc.Metadata)
                w.WriteLine($"meta {kv.Key} \"" + kv.Value + "\"");
            WriteGroup(doc.Root, w, 0);
        }

        private static void WriteGroup(GroupNode g, TextWriter w, int depth)
        {
            if (depth > 0)
            {
                var flags = $"{(g.IsLayer ? " layer" : "")}{(g.Visible ? "" : " hidden")}{(g.Locked ? " locked" : "")}";
                w.WriteLine("group \"" + g.Name + "\" " + g.Id + flags);
            }
            foreach (var child in g.Children)
            {
                switch (child)
                {
                    case GroupNode sub: WriteGroup(sub, w, depth + 1); break;
                    case BrushNode b: WriteBrush(b, w); break;
                    case LeakOriginNode l:
                        w.WriteLine($"leakorigin \"" + l.Name + $"\" {l.Id} {F(l.Position.X)} {F(l.Position.Y)} {F(l.Position.Z)}");
                        break;
                    // EntityNode: placeholder seam — entity records are not serialized.
                }
            }
            if (depth > 0) w.WriteLine("end");
        }

        private static void WriteBrush(BrushNode b, TextWriter w)
        {
            string sealFlag = b.Sealing ? "" : " noseal";
            w.WriteLine("brush \"" + b.Name + "\" " + b.Id + sealFlag);
            foreach (var f in b.Brush.Faces)
            {
                var p = f.Plane; var uv = f.Uv;
                w.WriteLine(
                    $"  face {F(p.Normal.X)} {F(p.Normal.Y)} {F(p.Normal.Z)} {F(p.Distance)} \"" + f.MaterialId + "\"" +
                    $" {F(uv.UAxis.X)} {F(uv.UAxis.Y)} {F(uv.UAxis.Z)} {F(uv.UAxis.W)}" +
                    $" {F(uv.VAxis.X)} {F(uv.VAxis.Y)} {F(uv.VAxis.Z)} {F(uv.VAxis.W)}" +
                    $" {F(uv.Rotation)} {F(uv.Scale.X)} {F(uv.Scale.Y)}");
            }
            w.WriteLine("end");
        }

        private static string F(float v) => Formatting.F(v);

        // ---------------- Reading ----------------

        /// <summary>Max group nesting / node counts — DoS guard for untrusted files.</summary>
        public const int MaxGroupDepth = 64;
        public const int MaxNodes = 1_000_000;

        public static BrushDocument Read(TextReader r)
        {
            var doc = new BrushDocument();
            int nodeCount = 0;
            var stack = new Stack<GroupNode>();
            stack.Push(doc.Root);
            BrushNode currentBrush = null;
            List<BrushFace> faces = null;

            string line;
            int lineNo = 0;
            while ((line = r.ReadLine()) != null)
            {
                lineNo++;
                line = line.Trim();
                if (line.Length == 0 || line.StartsWith("//")) continue;
                var tokens = Tokenize(line);
                if (tokens.Count == 0) continue;

                void Require(int count)
                {
                    if (tokens.Count < count)
                        throw new IOException($"Malformed '{tokens[0]}' record (line {lineNo})");
                }
                switch (tokens[0])
                {
                    case "bmap":
                        Require(2);
                        if (tokens[1] != "1") throw new IOException($"Unsupported bmap version {tokens[1]} (line {lineNo})");
                        break;
                    case "meta":
                        Require(3);
                        doc.Metadata[tokens[1]] = tokens[2];
                        break;
                    case "group":
                    {
                        Require(3);
                        if (stack.Count >= MaxGroupDepth)
                            throw new IOException($"Group nesting exceeds {MaxGroupDepth} (line {lineNo})");
                        if (++nodeCount > MaxNodes)
                            throw new IOException("Node count limit exceeded.");
                        var g = new GroupNode { Name = tokens[1], Id = tokens[2] };
                        for (int i = 3; i < tokens.Count; i++)
                        {
                            if (tokens[i] == "layer") g.IsLayer = true;
                            if (tokens[i] == "hidden") g.Visible = false;
                            if (tokens[i] == "locked") g.Locked = true;
                        }
                        stack.Peek().Children.Add(g); g.Parent = stack.Peek();
                        stack.Push(g);
                        break;
                    }
                    case "brush":
                        Require(3);
                        if (++nodeCount > MaxNodes)
                            throw new IOException("Node count limit exceeded.");
                        currentBrush = new BrushNode { Name = tokens[1], Id = tokens[2] };
                        for (int i = 3; i < tokens.Count; i++)
                            if (tokens[i] == "noseal") currentBrush.Sealing = false;
                        faces = new List<BrushFace>();
                        break;
                    case "face":
                        if (faces == null)
                            throw new IOException($"'face' record outside any brush block (line {lineNo})");
                        faces.Add(ParseFace(tokens, lineNo));
                        break;
                    case "leakorigin":
                        Require(6);
                        if (++nodeCount > MaxNodes)
                            throw new IOException("Node count limit exceeded.");
                        stack.Peek().Children.Add(new LeakOriginNode
                        {
                            Name = tokens[1], Id = tokens[2],
                            Position = new Vector3(N(tokens[3]), N(tokens[4]), N(tokens[5])),
                            Parent = stack.Peek(),
                        });
                        break;
                    case "end":
                        if (currentBrush != null)
                        {
                            var brush = BrushFactory.TryCreate(faces)
                                ?? throw new IOException($"Invalid brush '{currentBrush.Name}' (ends line {lineNo})");
                            currentBrush.Brush = brush;
                            stack.Peek().Children.Add(currentBrush);
                            currentBrush.Parent = stack.Peek();
                            currentBrush = null; faces = null;
                        }
                        else if (stack.Count > 1) stack.Pop();
                        break;
                }
            }
            if (stack.Count != 1 || currentBrush != null)
                throw new IOException("Unbalanced group/brush blocks in bmap file.");
            return doc;
        }

        private static BrushFace ParseFace(List<string> t, int lineNo)
        {
            if (t.Count != 17) throw new IOException($"face record needs 16 values (line {lineNo})");
            return new BrushFace(
                new BrushPlane(new Vector3(N(t[1]), N(t[2]), N(t[3])), N(t[4])),
                t[5],
                new UvAxes
                {
                    UAxis = new Vector4(N(t[6]), N(t[7]), N(t[8]), N(t[9])),
                    VAxis = new Vector4(N(t[10]), N(t[11]), N(t[12]), N(t[13])),
                    Rotation = N(t[14]),
                    Scale = new Vector2(N(t[15]), N(t[16])),
                });
        }

        private static float N(string s) => Formatting.N(s);

        /// <summary>Split on whitespace, keeping "quoted strings" whole.</summary>
        internal static List<string> Tokenize(string line)
        {
            var tokens = new List<string>();
            int i = 0;
            while (i < line.Length)
            {
                while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
                if (i >= line.Length) break;
                if (line[i] == '"')
                {
                    int j = line.IndexOf('"', i + 1);
                    if (j < 0)
                        throw new IOException($"Unterminated quote in line: {line}");
                    tokens.Add(line.Substring(i + 1, j - i - 1));
                    i = j + 1;
                }
                else
                {
                    int j = i;
                    while (j < line.Length && !char.IsWhiteSpace(line[j])) j++;
                    tokens.Add(line.Substring(i, j - i));
                    i = j;
                }
            }
            return tokens;
        }
    }

    /// <summary>Native format exporter/importer; autosave is a host concern.</summary>
    public sealed class BmapExporter : IDocumentExporter
    {
        public string Id => "bmap";
        public string FileExtension => ".bmap";
        public void Export(BrushDocument document, Stream destination)
        {
            using var w = new StreamWriter(destination, System.Text.Encoding.UTF8, 4096, leaveOpen: true);
            BmapFormat.Write(document, w);
        }
    }

    public sealed class BmapImporter : IDocumentImporter
    {
        public string Id => "bmap";
        public string FileExtension => ".bmap";
        public BrushDocument Import(Stream source)
        {
            using var r = new StreamReader(source, System.Text.Encoding.UTF8, true, 4096, leaveOpen: true);
            return BmapFormat.Read(r);
        }
    }
}
