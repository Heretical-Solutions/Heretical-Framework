using NUnit.Framework;

using HereticalSolutions.BlockoutBrush;

namespace HereticalSolutions.BlockoutBrush.Tests
{
    /// <summary>Stage 8 panel commands: material set/replace, UV align,
    /// rename, visibility/lock — do/undo round trips on the command stack.</summary>
    public sealed class PanelCommandTests
    {
        private static BrushNode MakeNode(string name = "box")
        {
            return new BrushNode
            {
                Name = name,
                Brush = BrushFactory.Box(
                    System.Numerics.Vector3.Zero, new System.Numerics.Vector3(1f, 1f, 1f)),
            };
        }

        private static BrushDocument MakeDoc(BrushNode node)
        {
            var doc = new BrushDocument();
            doc.Root.Children.Add(node);
            node.Parent = doc.Root;
            return doc;
        }

        [Test]
        public void SetMaterial_DoUndo()
        {
            var node = MakeNode();
            var cmd = new SetMaterialCommand(
                new[] { new SetMaterialCommand.FaceTarget(node, 0),
                        new SetMaterialCommand.FaceTarget(node, 1) },
                "dev/grid_orange");

            cmd.Do();
            Assert.AreEqual("dev/grid_orange", node.Brush.Faces[0].MaterialId);
            Assert.AreEqual("dev/grid_orange", node.Brush.Faces[1].MaterialId);
            Assert.AreNotEqual("dev/grid_orange", node.Brush.Faces[2].MaterialId);

            cmd.Undo();
            Assert.AreEqual(node.Brush.Faces[2].MaterialId, node.Brush.Faces[0].MaterialId);
        }

        [Test]
        public void SetFaceUv_DoUndo()
        {
            var node = MakeNode();
            var uv = node.Brush.Faces[0].Uv;
            var rotated = uv;
            rotated.Rotation = 45f;

            var cmd = new SetFaceUvCommand(
                new[] { new SetFaceUvCommand.UvTarget(node, 0, rotated) }, "Rotate");
            cmd.Do();
            Assert.AreEqual(45f, node.Brush.Faces[0].Uv.Rotation);
            cmd.Undo();
            Assert.AreEqual(uv.Rotation, node.Brush.Faces[0].Uv.Rotation);
        }

        [Test]
        public void ReplaceMaterial_OnlyMatching()
        {
            var node = MakeNode();
            node.Brush.Faces[0].MaterialId = "a";
            node.Brush.Faces[1].MaterialId = "b";
            var doc = MakeDoc(node);

            var cmd = new ReplaceMaterialCommand(doc, "a", "c");
            cmd.Do();
            Assert.AreEqual("c", node.Brush.Faces[0].MaterialId);
            Assert.AreEqual("b", node.Brush.Faces[1].MaterialId);
            cmd.Undo();
            Assert.AreEqual("a", node.Brush.Faces[0].MaterialId);
        }

        [Test]
        public void Rename_Visibility_Lock_RoundTrip()
        {
            var node = MakeNode();

            var stack = new CommandStack();
            stack.Push(new CompositeCommand("meta", new IDocumentCommand[]
            {
                new RenameNodeCommand(node, "hall"),
                new SetVisibilityCommand(new DocumentNode[] { node }, false),
                new SetLockedCommand(new DocumentNode[] { node }, true),
            }));

            Assert.AreEqual("hall", node.Name);
            Assert.IsFalse(node.Visible);
            Assert.IsTrue(node.Locked);

            stack.Undo();
            Assert.AreEqual("box", node.Name);
            Assert.IsTrue(node.Visible);
            Assert.IsFalse(node.Locked);
        }

        [Test]
        public void Stack_Changed_Fires_On_Push()
        {
            var stack = new CommandStack();
            int fired = 0;
            stack.Changed += () => fired++;
            var node = MakeNode();
            stack.Push(new RenameNodeCommand(node, "x"));
            Assert.AreEqual(1, fired);
        }
    }
}
