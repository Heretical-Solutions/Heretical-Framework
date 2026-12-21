using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using HereticalSolutions.BlockoutBrush;

namespace HereticalSolutions.BlockoutBrush.Tests
{
    /// <summary>Stage 9: voxel leak detector, backup rotation, bookmark round-trip.</summary>
    public class Stage9Tests
    {
        // Interior 8x8x8 room at the origin, wall thickness 2, walls overlapping
        // at the corners. Grid power 0 => cell 1.
        private static BrushDocument SealedRoom(out LeakOriginNode origin)
        {
            var doc = new BrushDocument();
            const float size = 12f;  // each wall spans the full outer extent
            void Wall(float x, float y, float z, float ex, float ey, float ez, bool sealing = true)
                => doc.Root.Children.Add(new BrushNode
                {
                    Name = "Wall",
                    Brush = BrushFactory.Box(new Vector3(x, y, z), new Vector3(ex, ey, ez)),
                    Sealing = sealing,
                    Parent = doc.Root,
                });
            Wall(+5, 0, 0, 2, size, size);
            Wall(-5, 0, 0, 2, size, size);
            Wall(0, +5, 0, size, 2, size);
            Wall(0, -5, 0, size, 2, size);
            Wall(0, 0, +5, size, size, 2);
            Wall(0, 0, -5, size, size, 2);
            origin = new LeakOriginNode { Name = "Origin", Position = Vector3.Zero, Parent = doc.Root };
            doc.Root.Children.Add(origin);
            return doc;
        }

        private static GridSettings CellGrid(int power = 0) => new GridSettings { Power = power };

        [Test]
        public void SealedRoom_HasNoLeak()
        {
            var doc = SealedRoom(out var origin);
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsFalse(result.Issues.Any(i => i.Code == "LEAK"),
                string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Message}")));
            Assert.IsEmpty(origin.LastLeakPath);
        }

        [Test]
        public void MissingWall_Leaks_WithPointfilePath()
        {
            var doc = SealedRoom(out var origin);
            doc.Root.Children.RemoveAt(0); // remove the +X wall
            var result = LeakDetector.Check(doc, CellGrid());
            var leaks = result.Issues.Where(i => i.Code == "LEAK").ToList();
            Assert.AreEqual(1, leaks.Count);
            Assert.AreEqual(origin.Id, leaks[0].NodeId);
            Assert.Greater(origin.LastLeakPath.Count, 2, "Pointfile path must be non-empty");
            Assert.AreEqual(Vector3.Zero, origin.LastLeakPath[0]);
        }

        [Test]
        public void NoOrigin_ReportsInfo_NotLeak()
        {
            var doc = new BrushDocument();
            doc.Root.Children.Add(new BrushNode
            {
                Name = "Box",
                Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2, 2, 2)),
                Parent = doc.Root,
            });
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsFalse(result.Issues.Any(i => i.Code == "LEAK"));
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK_NO_ORIGIN"));
        }

        [Test]
        public void NonSealingWall_DoesNotSeal()
        {
            var doc = SealedRoom(out _);
            ((BrushNode)doc.Root.Children[0]).Sealing = false;
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK"));
        }

        [Test]
        public void HiddenWall_DoesNotSeal()
        {
            var doc = SealedRoom(out _);
            doc.Root.Children[0].Visible = false;
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK"));
        }

        [Test]
        public void WallInHiddenLayer_DoesNotSeal()
        {
            var doc = SealedRoom(out _);
            var layer = new GroupNode
            {
                Name = "Layer",
                IsLayer = true,
                Visible = false,
                Parent = doc.Root,
            };
            var wall = doc.Root.Children[0];
            doc.Root.Children.RemoveAt(0);
            layer.Children.Add(wall);
            wall.Parent = layer;
            doc.Root.Children.Insert(0, layer);
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK"));
        }

        [Test]
        public void DisconnectedCavity_StaysSealed_WhileRoomLeaks()
        {
            // Outer room with a missing wall (leaks), plus a second, smaller
            // sealed room far away: its origin must report no leak.
            var doc = SealedRoom(out var outerOrigin);
            doc.Root.Children.RemoveAt(0); // outer room leaks

            var cavityOrigin = new LeakOriginNode
            {
                Name = "Cavity origin",
                Position = new Vector3(17, 0, 0),
                Parent = doc.Root,
            };
            // Interior 2x2x2 pocket at x=17, wall thickness 1, full-extent walls.
            const float c = 17f, span = 4f;
            void CavityWall(float x, float y, float z, float ex, float ey, float ez)
                => doc.Root.Children.Add(new BrushNode
                {
                    Name = "Cavity wall",
                    Brush = BrushFactory.Box(new Vector3(x, y, z), new Vector3(ex, ey, ez)),
                    Parent = doc.Root,
                });
            CavityWall(c + 1.5f, 0, 0, 1, span, span);
            CavityWall(c - 1.5f, 0, 0, 1, span, span);
            CavityWall(c, +1.5f, 0, span, 1, span);
            CavityWall(c, -1.5f, 0, span, 1, span);
            CavityWall(c, 0, +1.5f, span, span, 1);
            CavityWall(c, 0, -1.5f, span, span, 1);
            doc.Root.Children.Add(cavityOrigin);

            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK" && i.NodeId == outerOrigin.Id));
            Assert.IsFalse(result.Issues.Any(i => i.Code == "LEAK" && i.NodeId == cavityOrigin.Id));
            Assert.IsEmpty(cavityOrigin.LastLeakPath);
        }

        [Test]
        public void Backups_Rotate_UpToThree()
        {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "doc.bmap");
                for (int version = 1; version <= 4; version++)
                {
                    DocumentBackups.RotateBackups(file);
                    File.WriteAllText(file, $"v{version}");
                }
                Assert.AreEqual("v3", File.ReadAllText(DocumentBackups.BackupPath(file, 1)));
                Assert.AreEqual("v2", File.ReadAllText(DocumentBackups.BackupPath(file, 2)));
                Assert.AreEqual("v1", File.ReadAllText(DocumentBackups.BackupPath(file, 3)));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void HasNewerBackup_DetectsNewerBak1()
        {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "doc.bmap");
                File.WriteAllText(file, "asset");
                Assert.IsFalse(DocumentBackups.HasNewerBackup(file));
                DocumentBackups.RotateBackups(file);
                File.SetLastWriteTimeUtc(DocumentBackups.BackupPath(file, 1),
                    File.GetLastWriteTimeUtc(file).AddMinutes(1));
                Assert.IsTrue(DocumentBackups.HasNewerBackup(file));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void CameraBookmark_RoundTrips()
        {
            var bookmark = new CameraBookmark
            {
                Pivot = new Vector3(1.5f, -2.25f, 3.75f),
                Rotation = Quaternion.Normalize(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f)),
                Size = 12.5f,
            };
            Assert.IsTrue(CameraBookmark.TryParse(bookmark.Format(), out var parsed));
            Assert.AreEqual(bookmark.Pivot, parsed.Pivot);
            Assert.AreEqual(bookmark.Size, parsed.Size);
            // Quaternion components are exact floats in the format.
            Assert.AreEqual(bookmark.Rotation.X, parsed.Rotation.X, 1e-6f);
            Assert.AreEqual(bookmark.Rotation.W, parsed.Rotation.W, 1e-6f);
            Assert.IsFalse(CameraBookmark.TryParse("garbage", out _));
        }

        [Test]
        public void Coarsening_Warns_WhenVoxelCapExceeded()
        {
            // Cell clamp 0.25 over a 600-unit box => 2400³ voxels >> 4M cap,
            // forcing coarsening.
            var doc = new BrushDocument();
            doc.Root.Children.Add(new BrushNode
            {
                Name = "Big",
                Brush = BrushFactory.Box(Vector3.Zero, new Vector3(600, 600, 600)),
                Parent = doc.Root,
            });
            doc.Root.Children.Add(new LeakOriginNode
            {
                Name = "Far origin",
                Position = new Vector3(10_000, 0, 0),
                Parent = doc.Root,
            });
            var result = LeakDetector.Check(doc, CellGrid());
            Assert.IsTrue(result.Coarsened);
            Assert.IsTrue(result.Issues.Any(i => i.Code == "LEAK_COARSE"));
        }
    }
}
