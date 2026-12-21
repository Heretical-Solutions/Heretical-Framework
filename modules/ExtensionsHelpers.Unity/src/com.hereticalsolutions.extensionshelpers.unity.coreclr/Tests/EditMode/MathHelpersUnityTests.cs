using UnityEngine;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Unity.Tests
{
	/// <summary>
	/// EditMode tests for <see cref="MathHelpersUnity"/>: the Unity-coupled
	/// helper surface of the extensions/helpers family (angle helpers, the
	/// rotated world-position helper, vector builders and the UnityEngine
	/// <-> System.Numerics conversions). Fully synchronous; trigonometric
	/// assertions carry a float tolerance because the source scales degrees
	/// through <see cref="Mathf.Deg2Rad"/>.
	/// </summary>
	[TestFixture]
	public sealed class MathHelpersUnityTests
	{
		[Test]
		public void DegreesToRadians_Zero_IsZero()
		{
			Assert.AreEqual(0f, MathHelpersUnity.DegreesToRadians(0f));
		}

		[Test]
		public void DegreesToRadians_90_EqualsHalfPi()
		{
			Assert.AreEqual(Mathf.PI * 0.5f, MathHelpersUnity.DegreesToRadians(90f), 1e-5f);
		}

		[Test]
		public void DegreesToRadians_180_EqualsPi()
		{
			Assert.AreEqual(Mathf.PI, MathHelpersUnity.DegreesToRadians(180f), 1e-5f);
		}

		[Test]
		public void TargetAngle_Right_Is90()
		{
			Assert.AreEqual(90f, MathHelpersUnity.TargetAngle(new Vector2(1f, 0f)), 1e-4f);
		}

		[Test]
		public void TargetAngle_Up_Is0()
		{
			Assert.AreEqual(0f, MathHelpersUnity.TargetAngle(new Vector2(0f, 1f)), 1e-4f);
		}

		[Test]
		public void TargetAngle_Down_Is180()
		{
			Assert.AreEqual(180f, MathHelpersUnity.TargetAngle(new Vector2(0f, -1f)), 1e-4f);
		}

		[Test]
		public void TargetAngle_Left_IsNegative90()
		{
			Assert.AreEqual(-90f, MathHelpersUnity.TargetAngle(new Vector2(-1f, 0f)), 1e-4f);
		}

		[Test]
		public void GetWorldPosition_ZeroRotation_ReturnsOriginPlusOffset()
		{
			var result = MathHelpersUnity.GetWorldPosition(
				new Vector2(10f, 20f),
				new Vector2(3f, -4f),
				0f);

			Assert.AreEqual(13f, result.x);
			Assert.AreEqual(16f, result.y);
		}

		[Test]
		public void GetWorldPosition_90Degrees_RotatesCounterClockwise()
		{
			var result = MathHelpersUnity.GetWorldPosition(
				Vector2.zero,
				new Vector2(1f, 0f),
				90f);

			Assert.AreEqual(0f, result.x, 1e-4f);
			Assert.AreEqual(1f, result.y, 1e-4f);
		}

		[Test]
		public void GetWorldPosition_180Degrees_ReturnsNegatedOffset()
		{
			var result = MathHelpersUnity.GetWorldPosition(
				new Vector2(5f, -5f),
				new Vector2(2f, 3f),
				180f);

			Assert.AreEqual(3f, result.x, 1e-4f);
			Assert.AreEqual(-8f, result.y, 1e-4f);
		}

		[Test]
		public void AxisVector3X_PlacesValueOnX()
		{
			var result = MathHelpersUnity.AxisVector3X(2.5f);

			Assert.AreEqual(2.5f, result.x);
			Assert.AreEqual(0f, result.y);
			Assert.AreEqual(0f, result.z);
		}

		[Test]
		public void AxisVector3Y_PlacesValueOnY()
		{
			var result = MathHelpersUnity.AxisVector3Y(2.5f);

			Assert.AreEqual(0f, result.x);
			Assert.AreEqual(2.5f, result.y);
			Assert.AreEqual(0f, result.z);
		}

		[Test]
		public void AxisVector3Z_PlacesValueOnZ()
		{
			var result = MathHelpersUnity.AxisVector3Z(2.5f);

			Assert.AreEqual(0f, result.x);
			Assert.AreEqual(0f, result.y);
			Assert.AreEqual(2.5f, result.z);
		}

		[Test]
		public void UniformVector3_FillsAllComponents()
		{
			var result = MathHelpersUnity.UniformVector3(-1.5f);

			Assert.AreEqual(-1.5f, result.x);
			Assert.AreEqual(-1.5f, result.y);
			Assert.AreEqual(-1.5f, result.z);
		}

		[Test]
		public void Vector3To2XY_CopiesXAndY()
		{
			var result = MathHelpersUnity.Vector3To2XY(new Vector3(1.5f, -2.25f, 3.75f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
		}

		[Test]
		public void Vector3To2XZ_CopiesXAndZ()
		{
			var result = MathHelpersUnity.Vector3To2XZ(new Vector3(1.5f, -2.25f, 3.75f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(3.75f, result.y);
		}

		[Test]
		public void Vector2XYTo3_PlacesOnXYPlane()
		{
			var result = MathHelpersUnity.Vector2XYTo3(new Vector2(1.5f, -2.25f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
			Assert.AreEqual(0f, result.z);
		}

		[Test]
		public void Vector2XZTo3_PlacesOnXZPlane()
		{
			var result = MathHelpersUnity.Vector2XZTo3(new Vector2(1.5f, -2.25f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(0f, result.y);
			Assert.AreEqual(-2.25f, result.z);
		}

		[Test]
		public void UnityVector2ToNumericsVector2_CopiesComponents()
		{
			var result = MathHelpersUnity.UnityVector2ToNumericsVector2(new Vector2(1.5f, -2.25f));

			Assert.AreEqual(1.5f, result.X);
			Assert.AreEqual(-2.25f, result.Y);
		}

		[Test]
		public void UnityVector3ToNumericsVector3_CopiesComponents()
		{
			var result = MathHelpersUnity.UnityVector3ToNumericsVector3(new Vector3(1.5f, -2.25f, 3.75f));

			Assert.AreEqual(1.5f, result.X);
			Assert.AreEqual(-2.25f, result.Y);
			Assert.AreEqual(3.75f, result.Z);
		}

		[Test]
		public void NumericsVector2ToUnityVector2_CopiesComponents()
		{
			var result = MathHelpersUnity.NumericsVector2ToUnityVector2(new System.Numerics.Vector2(1.5f, -2.25f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
		}

		[Test]
		public void NumericsVector3ToUnityVector3_CopiesComponents()
		{
			var result = MathHelpersUnity.NumericsVector3ToUnityVector3(new System.Numerics.Vector3(1.5f, -2.25f, 3.75f));

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
			Assert.AreEqual(3.75f, result.z);
		}
	}
}