using System.Numerics;

using MathHelper = HereticalSolutions.Math.NumericsHelpers;

using NUnit.Framework;

namespace HereticalSolutions.Math.Tests
{
	[TestFixture]
	public class NumericsHelpersTests
	{
		private const float TOLERANCE = 1e-5f;

		[Test]
		public void SafeNormalize_NearZero_ReturnsFallback()
		{
			var result = NumericsHelpers.SafeNormalize(
				Vector3.Zero,
				Vector3.UnitY);

			Assert.AreEqual(Vector3.UnitY, result);
		}

		[Test]
		public void SafeNormalize_NormalVector_Normalizes()
		{
			var result = NumericsHelpers.SafeNormalize(
				new Vector3(3f, 0f, 4f),
				Vector3.UnitY);

			Assert.AreEqual(1f, result.Length(), TOLERANCE);
			Assert.AreEqual(0.6f, result.X, TOLERANCE);
			Assert.AreEqual(0.8f, result.Z, TOLERANCE);
		}

		[Test]
		public void FromToRotation_ParallelVectors_Identity()
		{
			var result = NumericsHelpers.FromToRotation(
				Vector3.UnitX,
				Vector3.UnitX * 2f);

			Assert.AreEqual(Quaternion.Identity.W, result.W, TOLERANCE);
		}

		[Test]
		public void FromToRotation_Antiparallel_Rotates180Degrees()
		{
			var result = NumericsHelpers.FromToRotation(
				Vector3.UnitX,
				-Vector3.UnitX);

			var rotated = Vector3.Transform(Vector3.UnitX, result);

			Assert.AreEqual(-1f, rotated.X, TOLERANCE);
			Assert.AreEqual(0f, rotated.Y, TOLERANCE);
			Assert.AreEqual(0f, rotated.Z, TOLERANCE);
		}

		[Test]
		public void FromToRotation_Perpendicular_Rotates90Degrees()
		{
			var result = NumericsHelpers.FromToRotation(
				Vector3.UnitX,
				Vector3.UnitY);

			var rotated = Vector3.Transform(Vector3.UnitX, result);

			Assert.AreEqual(0f, rotated.X, TOLERANCE);
			Assert.AreEqual(1f, rotated.Y, TOLERANCE);
			Assert.AreEqual(0f, rotated.Z, TOLERANCE);
		}

		[Test]
		public void ToAxisAngle_RoundTrip()
		{
			var axis = NumericsHelpers.SafeNormalize(
				new Vector3(1f, 2f, 3f),
				Vector3.UnitX);
			float angle = 1.234f;

			var q = NumericsHelpers.AxisAngle(axis, angle);

			NumericsHelpers.ToAxisAngle(q, out var resultAxis, out float resultAngle);

			Assert.AreEqual(angle, resultAngle, TOLERANCE);
			Assert.AreEqual(axis.X, resultAxis.X, TOLERANCE);
			Assert.AreEqual(axis.Y, resultAxis.Y, TOLERANCE);
			Assert.AreEqual(axis.Z, resultAxis.Z, TOLERANCE);
		}

		[Test]
		public void DeltaAngle_WrapsCorrectly()
		{
			float result = NumericsHelpers.DeltaAngle(
				NumericsHelpers.DegToRad(350f),
				NumericsHelpers.DegToRad(10f));

			Assert.AreEqual(
				NumericsHelpers.DegToRad(20f),
				result,
				TOLERANCE);
		}

		[Test]
		public void Repeat_PositiveValue_StaysInRange()
		{
			Assert.AreEqual(1.5f, NumericsHelpers.Repeat(5.5f, 4f), TOLERANCE);
		}

		[Test]
		public void Repeat_NegativeValue_WrapsPositive()
		{
			Assert.AreEqual(3f, NumericsHelpers.Repeat(-1f, 4f), TOLERANCE);
		}

		[Test]
		public void SignedAngle_QuarterTurn_PositiveAroundUp()
		{
			float result = NumericsHelpers.SignedAngle(
				Vector3.UnitX,
				Vector3.UnitZ,
				Vector3.UnitY);

			// From +X to +Z around +Y in right-handed space is -90°.
			Assert.AreEqual(-System.MathF.PI / 2f, result, 1e-4f);
		}

		[Test]
		public void ProjectOnPlane_RemovesNormalComponent()
		{
			var result = NumericsHelpers.ProjectOnPlane(
				new Vector3(1f, 2f, 3f),
				Vector3.UnitY);

			Assert.AreEqual(1f, result.X, TOLERANCE);
			Assert.AreEqual(0f, result.Y, TOLERANCE);
			Assert.AreEqual(3f, result.Z, TOLERANCE);
		}

		[Test]
		public void TRS_TransformPoint_MatchesComponents()
		{
			var translation = new Vector3(10f, 0f, 0f);
			var rotation = Quaternion.CreateFromAxisAngle(
				Vector3.UnitY,
				System.MathF.PI / 2f);
			var scale = new Vector3(2f, 2f, 2f);

			var trs = NumericsHelpers.TRS(translation, rotation, scale);

			// Point (1,0,0): scale → (2,0,0), rotate 90° about Y → (0,0,-2),
			// translate → (10,0,-2).
			var result = NumericsHelpers.TransformPoint(
				trs,
				Vector3.UnitX);

			Assert.AreEqual(10f, result.X, TOLERANCE);
			Assert.AreEqual(0f, result.Y, TOLERANCE);
			Assert.AreEqual(-2f, result.Z, TOLERANCE);
		}
	}
}
