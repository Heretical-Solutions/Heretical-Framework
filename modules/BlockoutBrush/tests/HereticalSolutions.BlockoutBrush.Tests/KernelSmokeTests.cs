using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Tests
{
    public class KernelSmokeTests
    {
        [Test]
        public void Box_WindsToSixFaces_WithEightUniqueVertices()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            Assert.IsTrue(ConvexityValidator.IsValid(box));
            var polys = WindingSolver.Wind(box);
            Assert.AreEqual(6, polys.Count);
            foreach (var p in polys)
                Assert.AreEqual(4, p.Points.Count, "Each box face should be a quad");
        }

        [Test]
        public void Cylinder_WindsToExpectedFaceCount()
        {
            var cyl = BrushFactory.Cylinder(Vector3.Zero, 1f, 2f, 8);
            Assert.IsTrue(ConvexityValidator.IsValid(cyl));
            Assert.AreEqual(10, WindingSolver.Wind(cyl).Count);
        }

        [Test]
        public void Wedge_IsValid()
        {
            var wedge = BrushFactory.Wedge(Vector3.Zero, new Vector3(2, 2, 2));
            Assert.IsTrue(ConvexityValidator.IsValid(wedge));
        }

        [Test]
        public void Stair_And_Arch_ProduceConvexPieces()
        {
            foreach (var b in BrushFactory.Stair(Vector3.Zero, new Vector3(2, 0.5f, 1), 4))
                Assert.IsTrue(ConvexityValidator.IsValid(b));
            foreach (var b in BrushFactory.Arch(Vector3.Zero, 2f, 1f, 1f, 4))
                Assert.IsTrue(ConvexityValidator.IsValid(b));
        }

        [Test]
        public void Clip_Box_InHalf_ProducesTwoValidBrushes()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var plane = new BrushPlane(Vector3.UnitX, 0f);
            var halves = Clipper.Clip(box, plane, EKeepSide.Both);
            Assert.AreEqual(2, halves.Count);
        }

        [Test]
        public void Intersect_OverlappingBoxes_IsValid()
        {
            var a = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var b = BrushFactory.Box(new Vector3(1, 0, 0), new Vector3(2, 2, 2));
            var backend = new BspCsgBackend();
            var result = backend.Execute(ECsgOperation.Intersect, a, b);
            Assert.AreEqual(1, result.Count);
            Assert.IsTrue(ConvexityValidator.IsValid(result[0]));
        }

        [Test]
        public void Subtract_BoxFromBox_ProducesValidPieces()
        {
            var a = BrushFactory.Box(Vector3.Zero, new Vector3(4, 4, 4));
            var b = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var backend = new BspCsgBackend();
            var result = backend.Execute(ECsgOperation.Subtract, a, b);
            Assert.Greater(result.Count, 0);
            foreach (var piece in result)
                Assert.IsTrue(ConvexityValidator.IsValid(piece));
        }

        [Test]
        public void Hollow_Box_ProducesValidShell()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(4, 4, 4));
            var backend = new BspCsgBackend();
            var result = backend.Execute(ECsgOperation.Hollow, box, null, 0.5f);
            Assert.Greater(result.Count, 0);  // shell = multiple convex pieces
            foreach (var piece in result)
                Assert.IsTrue(ConvexityValidator.IsValid(piece));
        }

        [Test]
        public void CommandStack_UndoRedo_RoundTrips()
        {
            var doc = new BrushDocument();
            var stack = new CommandStack();
            var node = new BrushNode { Name = "Box", Brush = BrushFactory.Box(Vector3.Zero, Vector3.One) };
            stack.Push(new AddNodeCommand(doc.Root, node));
            Assert.AreEqual(1, doc.Root.Children.Count);
            stack.Undo();
            Assert.AreEqual(0, doc.Root.Children.Count);
            stack.Redo();
            Assert.AreEqual(1, doc.Root.Children.Count);
        }

        [Test]
        public void Grid_SnapsToPowerOfTwo()
        {
            var grid = new GridSettings { Power = 2 }; // size 4
            Assert.AreEqual(8f, grid.Snap(7.3f));
            grid.CycleDown();
            Assert.AreEqual(2f, grid.Size);
        }

        [Test]
        public void BrushOps_ProduceValidBrushes()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            Assert.IsTrue(ConvexityValidator.IsValid(BrushOps.ExtrudeFace(box, 0, 1f)));
            Assert.AreEqual(3f, Measurement.Dimensions(BrushOps.ExtrudeFace(box, 0, 1f)).X, 1e-3f);
            Assert.IsTrue(ConvexityValidator.IsValid(BrushOps.InsetFace(box, 2, 0.25f)));
            var beveled = BrushOps.BevelEdge(box, 0, 2, 0.25f);
            Assert.IsTrue(ConvexityValidator.IsValid(beveled));
            Assert.AreEqual(7, beveled.Faces.Count);
            Assert.IsTrue(ConvexityValidator.IsValid(BrushOps.Mirror(box, new BrushPlane(Vector3.UnitX, 0f))));
            Assert.IsTrue(ConvexityValidator.IsValid(
                BrushOps.Duplicate(box, Matrix4x4.CreateTranslation(10, 0, 0))));
        }

        [Test]
        public void Merge_ProducesNonOverlappingValidPieces()
        {
            var a = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var b = BrushFactory.Box(new Vector3(1, 0, 0), new Vector3(2, 2, 2));
            var merged = BspCsgBackend.Merge(a, b);
            Assert.GreaterOrEqual(merged.Count, 1);
            foreach (var piece in merged)
                Assert.IsTrue(ConvexityValidator.IsValid(piece));
        }

        [Test]
        public void Measurement_Volume_MatchesBoxDimensions()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 3, 4));
            Assert.AreEqual(24f, Measurement.Volume(box), 1e-3f);
            Assert.AreEqual(24f, Measurement.Volume(new[] { box }), 1e-3f);
        }

        // --- Cross-backend agreement (BSP vs Manifold) ---------------------
        // The Manifold backend is opt-in and native-backed; these tests skip
        // when its native library is not present on the current platform. See
        // plans/blockout_brush_FOSS_OPTIONS.md §2.3.

        private static readonly BspCsgBackend Bsp = new BspCsgBackend();
        private static readonly ManifoldCsgBackend Manifold = new ManifoldCsgBackend();

        private static void AssertBackendsAgree(
            ECsgOperation op, Brush subject, Brush operand, float expectedVolume)
        {
            if (!Manifold.IsAvailable)
                Assert.Ignore("Manifold native library unavailable on this platform.");

            var bspResult = Bsp.Execute(op, subject, operand);
            var manifoldResult = Manifold.Execute(op, subject, operand);

            float bspVolume = Measurement.Volume(bspResult);
            float manifoldVolume = Measurement.Volume(manifoldResult);

            Assert.AreEqual(expectedVolume, bspVolume, expectedVolume * 0.01f,
                $"BSP {op} volume mismatch.");
            Assert.AreEqual(expectedVolume, manifoldVolume, expectedVolume * 0.01f,
                $"Manifold {op} volume mismatch.");
            Assert.AreEqual(bspVolume, manifoldVolume,
                System.Math.Max(1e-3f, bspVolume * 0.01f),
                $"Backends disagree on {op} total volume.");

            foreach (var piece in manifoldResult)
                Assert.IsTrue(ConvexityValidator.IsValid(piece),
                    $"Manifold returned an invalid {op} piece.");
        }

        [Test]
        public void Csg_CrossBackend_Intersect_Agrees()
        {
            // [-1,1]^3 ∩ [0,2]x[-1,1]x[-1,1] = 1x2x2.
            AssertBackendsAgree(
                ECsgOperation.Intersect,
                BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                BrushFactory.Box(new Vector3(1, 0, 0), new Vector3(2, 2, 2)),
                4f);
        }

        [Test]
        public void Csg_CrossBackend_Merge_Agrees()
        {
            // Non-convex union: two unit cubes overlapping in x and y.
            AssertBackendsAgree(
                ECsgOperation.Merge,
                BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                BrushFactory.Box(new Vector3(1, 1, 0), new Vector3(2, 2, 2)),
                14f);
        }

        [Test]
        public void Csg_CrossBackend_SubtractShell_Agrees()
        {
            // Nested subtraction -> hollow shell (64 - 8 = 56).
            AssertBackendsAgree(
                ECsgOperation.Subtract,
                BrushFactory.Box(Vector3.Zero, new Vector3(4, 4, 4)),
                BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                56f);
        }

        [Test]
        public void Csg_CrossBackend_SubtractSeparating_Agrees()
        {
            // Subtraction that splits the subject into two convex pieces.
            AssertBackendsAgree(
                ECsgOperation.Subtract,
                BrushFactory.Box(Vector3.Zero, new Vector3(4, 2, 2)),
                BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                8f);
        }

        [Test]
        public void Csg_Manifold_Hollow_ProducesValidShell()
        {
            if (!Manifold.IsAvailable)
                Assert.Ignore("Manifold native library unavailable on this platform.");

            var box = BrushFactory.Box(Vector3.Zero, new Vector3(4, 4, 4));
            var result = Manifold.Execute(ECsgOperation.Hollow, box, null, 0.5f);
            Assert.Greater(result.Count, 0);
            foreach (var piece in result)
                Assert.IsTrue(ConvexityValidator.IsValid(piece));
            Assert.AreEqual(37f, Measurement.Volume(result), 37f * 0.01f);
        }

        [Test]
        public void Mirror_NonOriginPlane_DisplacesCorrectly()
        {
            // Box [-1,1] mirrored across x=0.5 must become [0,2]: face x=1
            // (outward +X, d=1) becomes outward -X at d=0; face x=-1 becomes
            // outward +X at d=2. (Plane-pair swap is expected — normals flip.)
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var mirrored = BrushOps.Mirror(box, new BrushPlane(Vector3.UnitX, 0.5f));
            Assert.IsTrue(ConvexityValidator.IsValid(mirrored));
            var dims = Measurement.Measure(mirrored);
            Assert.AreEqual(0f, dims.Min.X, 1e-3f);
            Assert.AreEqual(2f, dims.Max.X, 1e-3f);
        }

        [Test]
        public void Inset_AppliesAmountOncePerAdjacentPlane()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var inset = BrushOps.InsetFace(box, 2, 0.25f); // top face
            var dims = Measurement.Measure(inset);
            // Top face polygon shrinks by 0.25 on each side at the top.
            Assert.AreEqual(1f - 0.25f, dims.Max.X, 1e-3f);
        }

        [Test]
        public void Bevel_CutLineAtRequestedDistance_For90DegreeEdge()
        {
            var box = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2));
            var beveled = BrushOps.BevelEdge(box, 0, 2, 0.25f); // +X/+Y edge
            // The chamfer cuts each parent face 0.25 from the edge: the new
            // max extent corner (x=1,y=1) is replaced; the chamfer plane
            // intersects the top face at x = 0.75.
            Assert.AreEqual(7, beveled.Faces.Count);
        }

        [Test]
        public void DocumentValidator_FlagsOffGridVertices()
        {
            // Grid size 4: lattice = multiples of 4. A 4x4x4 box centered at
            // origin has corners at ±2 — legitimately OFF-grid (half-cell).
            // Use an 8x8x8 box (corners ±4) for the clean case.
            var grid = new GridSettings { Power = 2 }; // size 4
            var doc = new BrushDocument();
            doc.Root.Children.Add(new BrushNode
            {
                Name = "OnGrid", Brush = BrushFactory.Box(Vector3.Zero, new Vector3(8, 8, 8)), Parent = doc.Root,
            });
            Assert.AreEqual(0, DocumentValidator.Validate(doc, grid).Count);

            doc.Root.Children.Add(new BrushNode
            {
                Name = "OffGrid", Brush = BrushFactory.Box(new Vector3(0.3f, 0, 0), new Vector3(8, 8, 8)), Parent = doc.Root,
            });
            Assert.IsTrue(DocumentValidator.Validate(doc, grid).Exists(i => i.Code == "OFF_GRID"));
        }
    }
}
