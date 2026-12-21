using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Unity.Tests
{
	/// <summary>
	/// Behaviour lifecycle proofs: the component builds the engine-agnostic
	/// instance for each shape kind from its serialized parameters, registers
	/// with the assigned registry on enable and unregisters on disable, pushes
	/// the transform into the instance (near-uniform scale = largest
	/// lossy-scale component), re-indexes the registry on sync/rebuild, and
	/// preserves the payload and priority across rebuilds.
	/// </summary>
	[TestFixture]
	public sealed class VolumeInstanceBehaviourTests
	{
		private UnityEngine.GameObject owner;

		[TearDown]
		public void TearDown()
		{
			if (owner != null)
			{
				UnityEngine.Object.DestroyImmediate(owner);
				owner = null;
			}
		}

		private VolumeInstanceBehaviour AddInactiveComponent()
		{
			owner = new UnityEngine.GameObject("VolumeInstanceBehaviourTest");
			owner.SetActive(false);

			return owner.AddComponent<VolumeInstanceBehaviour>();
		}

		[Test]
		public void EnsureInstance_DefaultShapeKind_BuildsBoxVolume()
		{
			var behaviour = AddInactiveComponent();

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<BoxVolume>(instance.Shape);
			var box = (BoxVolume)instance.Shape;
			Assert.AreEqual(-0.5f, box.Box.Min.X, 1e-6f);
			Assert.AreEqual(-0.5f, box.Box.Min.Y, 1e-6f);
			Assert.AreEqual(-0.5f, box.Box.Min.Z, 1e-6f);
			Assert.AreEqual(0.5f, box.Box.Max.X, 1e-6f);
			Assert.AreEqual(0.5f, box.Box.Max.Y, 1e-6f);
			Assert.AreEqual(0.5f, box.Box.Max.Z, 1e-6f);
		}

		[Test]
		public void EnsureInstance_Sphere_BuildsSphereVolume()
		{
			var behaviour = AddInactiveComponent();
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Sphere;

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<SphereVolume>(instance.Shape);
			var sphere = (SphereVolume)instance.Shape;
			Assert.AreEqual(0f, sphere.Center.X, 1e-6f);
			Assert.AreEqual(0f, sphere.Center.Y, 1e-6f);
			Assert.AreEqual(0f, sphere.Center.Z, 1e-6f);
			Assert.AreEqual(0.5f, sphere.Radius, 1e-6f);
		}

		[Test]
		public void EnsureInstance_Obb_BuildsObbVolume()
		{
			var behaviour = AddInactiveComponent();
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Obb;

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<ObbVolume>(instance.Shape);
			var obb = (ObbVolume)instance.Shape;
			Assert.AreEqual(0f, obb.Center.X, 1e-6f);
			Assert.AreEqual(0.5f, obb.HalfExtents.X, 1e-6f);
			Assert.AreEqual(0.5f, obb.HalfExtents.Y, 1e-6f);
			Assert.AreEqual(0.5f, obb.HalfExtents.Z, 1e-6f);
			Assert.AreEqual(Quaternion.Identity, obb.Rotation);
		}

		[Test]
		public void EnsureInstance_Capsule_BuildsCapsuleVolume()
		{
			var behaviour = AddInactiveComponent();
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Capsule;

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<CapsuleVolume>(instance.Shape);
			var capsule = (CapsuleVolume)instance.Shape;
			Assert.AreEqual(0f, capsule.SegmentStart.X, 1e-6f);
			Assert.AreEqual(-0.5f, capsule.SegmentStart.Y, 1e-6f);
			Assert.AreEqual(0f, capsule.SegmentStart.Z, 1e-6f);
			Assert.AreEqual(0.5f, capsule.SegmentEnd.Y, 1e-6f);
			Assert.AreEqual(0.5f, capsule.Radius, 1e-6f);
		}

		[Test]
		public void EnsureInstance_Cylinder_BuildsCylinderVolume()
		{
			var behaviour = AddInactiveComponent();
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Cylinder;

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<CylinderVolume>(instance.Shape);
			var cylinder = (CylinderVolume)instance.Shape;
			Assert.AreEqual(-0.5f, cylinder.BaseCenter.Y, 1e-6f);
			Assert.AreEqual(0.5f, cylinder.TopCenter.Y, 1e-6f);
			Assert.AreEqual(0.5f, cylinder.Radius, 1e-6f);
		}

		[Test]
		public void EnsureInstance_Plane_BuildsPlaneVolume()
		{
			var behaviour = AddInactiveComponent();
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Plane;

			VolumeInstance instance = behaviour.EnsureInstance();

			Assert.IsInstanceOf<PlaneVolume>(instance.Shape);
			var plane = (PlaneVolume)instance.Shape;
			Assert.AreEqual(0f, plane.Normal.X, 1e-6f);
			Assert.AreEqual(1f, plane.Normal.Y, 1e-6f);
			Assert.AreEqual(0f, plane.Normal.Z, 1e-6f);
			Assert.AreEqual(0f, plane.PointOnPlane.X, 1e-6f);
			Assert.AreEqual(0f, plane.PointOnPlane.Y, 1e-6f);
			Assert.AreEqual(0f, plane.PointOnPlane.Z, 1e-6f);
		}

		[Test]
		public void Enable_RegistersWithAssignedRegistry()
		{
			var behaviour = AddInactiveComponent();
			var registry = new FakeVolumeRegistry();

			behaviour.Registry = registry;
			owner.SetActive(true);

			Assert.NotNull(behaviour.Instance);
			Assert.AreEqual(1, registry.Count);
			Assert.AreEqual(1, registry.AddCount);
			Assert.IsTrue(registry.Contains(behaviour.Instance));
		}

		[Test]
		public void Disable_UnregistersAndReEnableRegisters()
		{
			var behaviour = AddInactiveComponent();
			var registry = new FakeVolumeRegistry();

			behaviour.Registry = registry;
			owner.SetActive(true);

			owner.SetActive(false);

			Assert.AreEqual(0, registry.Count);
			Assert.AreEqual(1, registry.RemoveCount);

			owner.SetActive(true);

			Assert.AreEqual(1, registry.Count);
			Assert.AreEqual(2, registry.AddCount);
		}

		[Test]
		public void SyncTransform_PushesTransformAndUpdatesRegistry()
		{
			var behaviour = AddInactiveComponent();
			var registry = new FakeVolumeRegistry();

			behaviour.Registry = registry;
			owner.SetActive(true);

			owner.transform.position = new UnityEngine.Vector3(1f, 2f, 3f);
			owner.transform.rotation = UnityEngine.Quaternion.Euler(0f, 90f, 0f);
			owner.transform.localScale = new UnityEngine.Vector3(2f, 3f, 4f);

			behaviour.SyncTransform();

			VolumeInstance instance = behaviour.Instance;
			Assert.AreEqual(1f, instance.Position.X, 1e-5f);
			Assert.AreEqual(2f, instance.Position.Y, 1e-5f);
			Assert.AreEqual(3f, instance.Position.Z, 1e-5f);
			Assert.AreEqual(4f, instance.Scale, 1e-5f);

			Quaternion expectedRotation = owner.transform.rotation.ToNumerics();
			Assert.AreEqual(expectedRotation.X, instance.Rotation.X, 1e-5f);
			Assert.AreEqual(expectedRotation.Y, instance.Rotation.Y, 1e-5f);
			Assert.AreEqual(expectedRotation.Z, instance.Rotation.Z, 1e-5f);
			Assert.AreEqual(expectedRotation.W, instance.Rotation.W, 1e-5f);

			Assert.AreEqual(1, registry.UpdateCount);
		}

		[Test]
		public void RebuildShape_PreservesPayloadAndSwapsShape()
		{
			var behaviour = AddInactiveComponent();
			var registry = new FakeVolumeRegistry();
			var marker = new object();

			behaviour.Registry = registry;
			owner.SetActive(true);

			behaviour.Payload = marker;
			behaviour.ShapeKind = VolumeInstanceBehaviour.EShapeKind.Sphere;
			behaviour.RebuildShape();

			Assert.AreEqual(marker, behaviour.Payload);
			Assert.IsInstanceOf<SphereVolume>(behaviour.Instance.Shape);
			Assert.AreEqual(1, registry.Count);
			Assert.AreEqual(1, registry.RemoveCount);
			Assert.AreEqual(2, registry.AddCount);
		}

		[Test]
		public void Priority_IsForwardedToInstance()
		{
			var behaviour = AddInactiveComponent();

			behaviour.Priority = 5;

			VolumeInstance instance = behaviour.EnsureInstance();
			Assert.AreEqual(5, instance.Priority);

			behaviour.Priority = 7;
			Assert.AreEqual(7, instance.Priority);
		}

		[Test]
		public void Registry_Swap_MovesRegistration()
		{
			var behaviour = AddInactiveComponent();
			var first = new FakeVolumeRegistry();
			var second = new FakeVolumeRegistry();

			behaviour.Registry = first;
			owner.SetActive(true);

			behaviour.Registry = second;

			Assert.AreEqual(0, first.Count);
			Assert.AreEqual(1, first.RemoveCount);
			Assert.AreEqual(1, second.Count);
			Assert.AreEqual(1, second.AddCount);

			behaviour.Registry = second;

			Assert.AreEqual(1, second.AddCount);
			Assert.AreEqual(0, second.RemoveCount);
		}
	}
}