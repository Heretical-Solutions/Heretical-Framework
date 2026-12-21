using System;
using System.Numerics;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the outward-facing brush plane: normalization,
	/// signed distance, projection, flip, the orthonormal UV basis, and the
	/// counter-clockwise (.map convention) three-point construction.
	/// </summary>
	[TestFixture]
	public sealed class BrushPlaneTests
	{
		private const float Tolerance = 0.0001f;

		private static BrushPlane UpPlane(float distance) =>
			new BrushPlane(new Vector3(0f, 1f, 0f), distance);

		[Test]
		public void ConstructorNormalizesTheNormalAndKeepsTheDistance()
		{
			BrushPlane plane = new BrushPlane(new Vector3(0f, 5f, 0f), 3f);

			Assert.That(plane.Normal, Is.EqualTo(new Vector3(0f, 1f, 0f)));
			Assert.That(plane.Distance, Is.EqualTo(3f));
		}

		[Test]
		public void SignedDistanceToIsPositiveOutsideNegativeInsideAndZeroOnThePlane()
		{
			BrushPlane plane = UpPlane(2f);

			Assert.That(
				Math.Abs(plane.SignedDistanceTo(new Vector3(0f, 3f, 0f)) - 1f),
				Is.LessThan(Tolerance));
			Assert.That(
				Math.Abs(plane.SignedDistanceTo(new Vector3(0f, 1f, 0f)) + 1f),
				Is.LessThan(Tolerance));
			Assert.That(
				Math.Abs(plane.SignedDistanceTo(new Vector3(7f, 2f, -4f))),
				Is.LessThan(Tolerance));
		}

		[Test]
		public void ProjectMovesAPointOntoThePlaneAlongTheNormal()
		{
			BrushPlane plane = UpPlane(2f);
			Vector3 point = new Vector3(1f, 5f, 1f);

			Vector3 projected = plane.Project(point);

			Assert.That(projected, Is.EqualTo(new Vector3(1f, 2f, 1f)));
			Assert.That(
				Math.Abs(plane.SignedDistanceTo(projected)),
				Is.LessThan(Tolerance));

			Vector3 displacement = projected - point;

			Assert.That(
				Vector3.Cross(displacement, plane.Normal),
				Is.EqualTo(Vector3.Zero));
		}

		[Test]
		public void FlippedReversesNormalAndDistanceAndIsAnInvolution()
		{
			BrushPlane plane = UpPlane(2f);
			BrushPlane flipped = plane.Flipped();

			Assert.That(flipped.Normal, Is.EqualTo(-plane.Normal));
			Assert.That(flipped.Distance, Is.EqualTo(-plane.Distance));

			BrushPlane twice = flipped.Flipped();

			Assert.That(twice.Normal, Is.EqualTo(plane.Normal));
			Assert.That(twice.Distance, Is.EqualTo(plane.Distance));
		}

		[Test]
		public void ComputeBasisProducesAnOrthonormalStableBasis()
		{
			// Both reference-axis branches: |Normal.Y| >= 0.9 selects UnitX,
			// otherwise UnitY. The 45-degree normal exercises the UnitY branch
			// with a non-axis-aligned normal.
			BrushPlane[] planes =
			{
				UpPlane(1f),
				new BrushPlane(new Vector3(1f, 0f, 0f), 0f),
				new BrushPlane(new Vector3(0.5f, 0.8660254f, 0f), 0f),
			};

			foreach (BrushPlane plane in planes)
			{
				plane.ComputeBasis(out Vector3 u, out Vector3 v);

				Assert.That(Math.Abs(u.Length() - 1f), Is.LessThan(Tolerance));
				Assert.That(Math.Abs(v.Length() - 1f), Is.LessThan(Tolerance));
				Assert.That(
					Math.Abs(Vector3.Dot(u, v)),
					Is.LessThan(Tolerance));
				Assert.That(
					Math.Abs(Vector3.Dot(u, plane.Normal)),
					Is.LessThan(Tolerance));
				Assert.That(
					Math.Abs(Vector3.Dot(v, plane.Normal)),
					Is.LessThan(Tolerance));
				Assert.That(
					v,
					Is.EqualTo(Vector3.Cross(plane.Normal, u)));

				plane.ComputeBasis(out Vector3 uAgain, out Vector3 vAgain);

				Assert.That(uAgain, Is.EqualTo(u));
				Assert.That(vAgain, Is.EqualTo(v));
			}
		}

		[Test]
		public void FromPointsBuildsThePlaneThroughAllThreePointsWithTheCcwNormal()
		{
			// Counter-clockwise seen from outside (.map convention): the normal
			// is Cross(b - a, c - a); for a=(0,0,0), b=(1,0,0), c=(0,0,1) that
			// is (0,-1,0).
			BrushPlane plane = BrushPlane.FromPoints(
				new Vector3(0f, 0f, 0f),
				new Vector3(1f, 0f, 0f),
				new Vector3(0f, 0f, 1f));

			Assert.That(plane.Normal, Is.EqualTo(new Vector3(0f, -1f, 0f)));
			Assert.That(plane.Distance, Is.EqualTo(0f));
			Assert.That(
				Math.Abs(plane.SignedDistanceTo(new Vector3(0f, -1f, 0f)) - 1f),
				Is.LessThan(Tolerance));

			// An off-origin triangle with the same winding keeps the normal and
			// records the plane offset Dot(normal, a).
			BrushPlane offset = BrushPlane.FromPoints(
				new Vector3(2f, 1f, 3f),
				new Vector3(3f, 1f, 3f),
				new Vector3(2f, 1f, 4f));

			Assert.That(offset.Normal, Is.EqualTo(new Vector3(0f, -1f, 0f)));
			Assert.That(
				Math.Abs(offset.Distance + 1f),
				Is.LessThan(Tolerance));
			Assert.That(
				Math.Abs(offset.SignedDistanceTo(new Vector3(2f, 1f, 3f))),
				Is.LessThan(Tolerance));
			Assert.That(
				Math.Abs(offset.SignedDistanceTo(new Vector3(3f, 1f, 3f))),
				Is.LessThan(Tolerance));
			Assert.That(
				Math.Abs(offset.SignedDistanceTo(new Vector3(2f, 1f, 4f))),
				Is.LessThan(Tolerance));
		}
	}
}