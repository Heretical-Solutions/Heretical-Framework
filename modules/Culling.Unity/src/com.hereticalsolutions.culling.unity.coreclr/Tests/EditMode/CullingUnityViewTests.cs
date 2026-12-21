using NUnit.Framework;

using UnityEngine;

using HereticalSolutions.Culling;
using HereticalSolutions.Frustum;

namespace HereticalSolutions.Culling.Unity.Tests
{
	/// <summary>
	/// Camera-view construction proofs: the Unity layer-mask zero-extension
	/// helpers, the classification gizmo colors, and the camera ->
	/// <see cref="CullingView"/> snapshot mapping (position, layer mask,
	/// far band) over the landed engine-independent culling contracts.
	/// </summary>
	public class CullingUnityViewTests
	{
		private readonly System.Collections.Generic.List<GameObject> created =
			new System.Collections.Generic.List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			for (int i = 0; i < created.Count; i++)
			{
				Object.DestroyImmediate(created[i]);
			}

			created.Clear();
		}

		private GameObject CreateCamera(int cullingMask, float farClipPlane)
		{
			var go = new GameObject("CullingUnityViewTests camera");
			created.Add(go);

			var camera = go.AddComponent<Camera>();
			camera.cullingMask = cullingMask;
			camera.farClipPlane = farClipPlane;

			return go;
		}

		[Test]
		public void LayerMaskToCullingMask_ZeroExtendsThirtyTwoBitsToSixtyFour()
		{
			Assert.AreEqual(0UL, CameraCullingView.LayerMaskToCullingMask(0));
			Assert.AreEqual(1UL, CameraCullingView.LayerMaskToCullingMask(1));
			Assert.AreEqual(0xFFFFFFFFUL, CameraCullingView.LayerMaskToCullingMask(-1));
		}

		[Test]
		public void LayerToCullingMask_SingleBitPerLayer()
		{
			Assert.AreEqual(1UL, CameraCullingView.LayerToCullingMask(0));
			Assert.AreEqual(8UL, CameraCullingView.LayerToCullingMask(3));
			Assert.AreEqual(0x80000000UL, CameraCullingView.LayerToCullingMask(31));
		}

		[Test]
		public void ColorFor_MapsEachClassificationToItsGizmoColor()
		{
			Assert.AreEqual(
				CullingGizmos.VisibleColor,
				CullingGizmos.ColorFor(ECullClassification.Visible));

			Assert.AreEqual(
				CullingGizmos.IntersectingColor,
				CullingGizmos.ColorFor(ECullClassification.Intersecting));

			Assert.AreEqual(
				CullingGizmos.CulledColor,
				CullingGizmos.ColorFor(ECullClassification.Culled));
		}

		[Test]
		public void FromFrustum_UsesCameraMaskAndFarClipPlane()
		{
			GameObject go = CreateCamera(cullingMask: 5, farClipPlane: 123.5f);
			Camera camera = go.GetComponent<Camera>();

			Frustum3 frustum = Frustum3.EverythingInside;

			CullingView view = CameraCullingView.FromFrustum(
				camera,
				in frustum);

			Assert.AreEqual(5UL, view.CullingMask);
			Assert.AreEqual(123.5f, view.MaxDistance);
			Assert.AreEqual(0f, view.ViewPosition.X);
			Assert.AreEqual(0f, view.ViewPosition.Y);
			Assert.AreEqual(0f, view.ViewPosition.Z);
			Assert.IsTrue(view.HasFrustum);
			Assert.IsNull(view.Volumes);
		}

		[Test]
		public void FromFrustum_ExplicitMaxDistanceOverridesFarClipPlane()
		{
			GameObject go = CreateCamera(cullingMask: -1, farClipPlane: 123.5f);
			Camera camera = go.GetComponent<Camera>();

			Frustum3 frustum = Frustum3.EverythingInside;

			CullingView view = CameraCullingView.FromFrustum(
				camera,
				in frustum,
				volumes: null,
				maxDistance: 50f);

			Assert.AreEqual(50f, view.MaxDistance);
		}

		[Test]
		public void FromCamera_ComposesViewFromCameraMatrices()
		{
			GameObject go = CreateCamera(cullingMask: 7, farClipPlane: 200f);
			Camera camera = go.GetComponent<Camera>();

			CullingView view = CameraCullingView.FromCamera(camera);

			Assert.AreEqual(7UL, view.CullingMask);
			Assert.AreEqual(200f, view.MaxDistance);
			Assert.IsTrue(view.HasFrustum);
		}
	}
}