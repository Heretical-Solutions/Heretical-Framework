using System.Numerics;
using NUnit.Framework;
using HereticalSolutions.BlockoutBrush;

namespace HereticalSolutions.BlockoutBrush.Tests
{
    /// <summary>
    /// Valve 220 UV math (FaceUvSolver, engine-free): projection, shift,
    /// scale, texture size, rotation.
    /// </summary>
    public class FaceUvSolverTests
    {
        [Test]
        public void IdentityAxes_ProjectOntoXY_DividedByTextureSize()
        {
            // U = +X, V = -Y (UvAxes.Default), no shift/scale/rotation.
            var uv = FaceUvSolver.Compute(new Vector3(128f, -64f, 0f), UvAxes.Default, 128f);

            Assert.AreEqual(1f, uv.X, 1e-6f);
            Assert.AreEqual(0.5f, uv.Y, 1e-6f);
        }

        [Test]
        public void Shift_IsAppliedInTexelSpace()
        {
            var axes = UvAxes.Default;
            axes.UAxis = new Vector4(1, 0, 0, 32f);
            axes.VAxis = new Vector4(0, -1, 0, 16f);

            var uv = FaceUvSolver.Compute(Vector3.Zero, axes, 128f);

            Assert.AreEqual(0.25f, uv.X, 1e-6f);
            Assert.AreEqual(0.125f, uv.Y, 1e-6f);
        }

        [Test]
        public void Scale_MultipliesTexelDensity()
        {
            var axes = UvAxes.Default;
            axes.Scale = new Vector2(2f, 0.5f);

            var uv = FaceUvSolver.Compute(new Vector3(128f, -128f, 0f), axes, 128f);

            // u = 128 / (2 * 128) = 0.5; v = 128 / (0.5 * 128) = 2
            Assert.AreEqual(0.5f, uv.X, 1e-6f);
            Assert.AreEqual(2f, uv.Y, 1e-6f);
        }

        [Test]
        public void Rotation_NinetyDegrees_SwapsAxes()
        {
            var axes = UvAxes.Default;
            axes.Rotation = 90f;

            var uv = FaceUvSolver.Compute(new Vector3(128f, -128f, 0f), axes, 128f);

            // (u, v) = (1, 1); rotate by +90°: (u', v') = (u·cos−v·sin, u·sin+v·cos) = (−1, 1)
            Assert.AreEqual(-1f, uv.X, 1e-5f);
            Assert.AreEqual(1f, uv.Y, 1e-5f);
        }

        [Test]
        public void ZeroScaleAndTextureSize_AreGuarded()
        {
            var axes = UvAxes.Default;
            axes.Scale = Vector2.Zero;

            Assert.DoesNotThrow(() => FaceUvSolver.Compute(new Vector3(1, 2, 3), axes, 0f));
        }
    }
}
