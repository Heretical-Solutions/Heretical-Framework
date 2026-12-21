using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Unity.Tests
{
	/// <summary>
	/// Gizmo-drawing proofs: every shape kind dispatches through
	/// <see cref="VolumeDebugDraw.DrawShape"/> without throwing, the helpers
	/// restore <c>Gizmos.color</c>/<c>Gizmos.matrix</c>, and the degenerate
	/// capsule/cylinder/plane/circle cases take their documented early-out
	/// paths without leaking gizmo state.
	/// </summary>
	[TestFixture]
	public sealed class VolumeDebugDrawTests
	{
		private static readonly UnityEngine.Color SentinelColor =
			new UnityEngine.Color(0.25f, 0.5f, 0.75f, 1f);

		private static readonly UnityEngine.Matrix4x4 SentinelMatrix =
			UnityEngine.Matrix4x4.TRS(
				UnityEngine.Vector3.one,
				UnityEngine.Quaternion.identity,
				UnityEngine.Vector3.one * 2f);

		private static IVolume[] BuildShapes()
		{
			var sphere = new SphereVolume(Vector3.Zero, 0.5f);

			return new IVolume[]
			{
				sphere,
				new BoxVolume(new AABB3(
					new Vector3(-0.5f, -0.5f, -0.5f),
					new Vector3(0.5f, 0.5f, 0.5f))),
				new ObbVolume(
					Vector3.Zero,
					new Vector3(0.5f, 1f, 0.5f),
					Quaternion.Identity),
				new CapsuleVolume(
					new Vector3(0f, -0.5f, 0f),
					new Vector3(0f, 0.5f, 0f),
					0.5f),
				new CylinderVolume(
					new Vector3(0f, -0.5f, 0f),
					new Vector3(0f, 0.5f, 0f),
					0.5f),
				new PlaneVolume(Vector3.UnitY, Vector3.Zero),
				new CompositeVolume(
					ECompositeOperation.Union,
					new IVolume[] { sphere }),
				new InvertedVolume(sphere),
			};
		}

		[Test]
		public void DrawShape_AllShapeKinds_DrawAndRestoreGizmosState()
		{
			var owner = new UnityEngine.GameObject("VolumeDebugDrawTest");

			try
			{
				UnityEngine.Gizmos.color = SentinelColor;
				UnityEngine.Gizmos.matrix = SentinelMatrix;

				foreach (IVolume shape in BuildShapes())
				{
					VolumeDebugDraw.DrawShape(
						shape,
						owner.transform,
						UnityEngine.Color.red);

					Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
					Assert.AreEqual(SentinelMatrix, UnityEngine.Gizmos.matrix);
				}
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(owner);
			}
		}

		[Test]
		public void DrawShapeLocal_Obb_RestoresGizmosMatrix()
		{
			var obb = new ObbVolume(
				Vector3.Zero,
				new Vector3(0.5f, 1f, 0.5f),
				Quaternion.Identity);

			UnityEngine.Gizmos.matrix = SentinelMatrix;

			VolumeDebugDraw.DrawShapeLocal(obb, 1f);

			Assert.AreEqual(SentinelMatrix, UnityEngine.Gizmos.matrix);
		}

		[Test]
		public void DrawAABB_RestoresColor()
		{
			UnityEngine.Gizmos.color = SentinelColor;

			VolumeDebugDraw.DrawAABB(
				new AABB3(
					new Vector3(-1f, -1f, -1f),
					new Vector3(1f, 1f, 1f)),
				UnityEngine.Color.red);

			Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
		}

		[Test]
		public void DrawCapsule_DegenerateAxis_FallsBackToSphereWithoutThrowing()
		{
			var center = new UnityEngine.Vector3(0f, 1f, 0f);

			UnityEngine.Gizmos.color = SentinelColor;

			VolumeDebugDraw.DrawCapsule(center, center, 0.5f);

			Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
		}

		[Test]
		public void DrawCylinder_DegenerateAxis_DrawsWithoutThrowing()
		{
			var center = new UnityEngine.Vector3(0f, 1f, 0f);

			UnityEngine.Gizmos.color = SentinelColor;

			VolumeDebugDraw.DrawCylinder(center, center, 0.5f);

			Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
		}

		[Test]
		public void DrawPlane_ZeroNormal_ReturnsEarlyWithoutThrowing()
		{
			UnityEngine.Gizmos.color = SentinelColor;

			VolumeDebugDraw.DrawPlane(UnityEngine.Vector3.zero, UnityEngine.Vector3.zero, 1f);

			Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
		}

		[Test]
		public void DrawCircle_ZeroAxis_ReturnsEarlyWithoutThrowing()
		{
			UnityEngine.Gizmos.color = SentinelColor;

			VolumeDebugDraw.DrawCircle(UnityEngine.Vector3.zero, UnityEngine.Vector3.zero, 1f);

			Assert.AreEqual(SentinelColor, UnityEngine.Gizmos.color);
		}

		[Test]
		public void DrawShapeLocal_DefaultScaleParameter_BindsAndDraws()
		{
			VolumeDebugDraw.DrawShapeLocal(new SphereVolume(Vector3.Zero, 0.5f));

			Assert.Pass();
		}
	}
}