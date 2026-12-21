using NUnit.Framework;

using UnityEngine;

namespace HereticalSolutions.Culling.Unity.Tests
{
	/// <summary>
	/// Engine-component proofs: the serialized <see cref="CullableProxy"/>
	/// bounds/mask mapping (transform placement, conservative scale folding,
	/// layer bits, per-item distance) and the <see cref="CullingGroupBehaviour"/>
	/// view/evaluate surface over the landed engine-independent culling
	/// contracts.
	/// </summary>
	public class CullingUnityComponentTests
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

		[Test]
		public void CullableProxy_DefaultsAreUnitBoxAtOriginOnLayerZero()
		{
			var go = new GameObject("CullingUnityComponentTests proxy");
			created.Add(go);

			var proxy = go.AddComponent<CullableProxy>();

			Assert.AreEqual(new Vector3(0f, 0f, 0f), proxy.LocalCenter);
			Assert.AreEqual(new Vector3(1f, 1f, 1f), proxy.LocalSize);
			Assert.AreEqual(0f, proxy.MaxViewDistance);
			Assert.AreEqual(1UL, proxy.CullingMask);
			Assert.AreEqual(
				new System.Numerics.Vector3(0f, 0f, 0f),
				proxy.Bounds.Center);
			Assert.AreEqual(
				new System.Numerics.Vector3(1f, 1f, 1f),
				proxy.Bounds.Size);
		}

		[Test]
		public void CullableProxy_PlacementAndScaleFoldIntoConservativeAabb()
		{
			var go = new GameObject("CullingUnityComponentTests placed proxy");
			created.Add(go);

			var proxy = go.AddComponent<CullableProxy>();
			proxy.LocalCenter = new Vector3(1f, 2f, 3f);
			proxy.LocalSize = new Vector3(2f, 2f, 2f);
			go.transform.position = new Vector3(10f, 20f, 30f);
			go.transform.localScale = new Vector3(2f, 2f, 2f);

			Assert.AreEqual(
				new System.Numerics.Vector3(11f, 22f, 33f),
				proxy.Bounds.Center);
			Assert.AreEqual(
				new System.Numerics.Vector3(4f, 4f, 4f),
				proxy.Bounds.Size);
		}

		[Test]
		public void CullableProxy_LayerSetsSingleBitMask()
		{
			var go = new GameObject("CullingUnityComponentTests layered proxy");
			created.Add(go);
			go.layer = 5;

			var proxy = go.AddComponent<CullableProxy>();

			Assert.AreEqual(32UL, proxy.CullingMask);
		}

		[Test]
		public void CullableProxy_MaxViewDistanceRoundTrips()
		{
			var go = new GameObject("CullingUnityComponentTests distance proxy");
			created.Add(go);

			var proxy = go.AddComponent<CullableProxy>();
			proxy.MaxViewDistance = 42.5f;

			Assert.AreEqual(42.5f, proxy.MaxViewDistance);
		}

		[Test]
		public void CullingGroupBehaviour_ViewCameraRoundTrips()
		{
			var go = new GameObject("CullingUnityComponentTests behaviour");
			created.Add(go);

			var cameraGo = new GameObject("CullingUnityComponentTests camera");
			created.Add(cameraGo);
			var camera = cameraGo.AddComponent<Camera>();

			var behaviour = go.AddComponent<CullingGroupBehaviour>();
			behaviour.ViewCamera = camera;

			Assert.AreSame(camera, behaviour.ViewCamera);
		}

		[Test]
		public void CullingGroupBehaviour_EvaluateWithoutMembersReturnsZero()
		{
			var go = new GameObject("CullingUnityComponentTests empty behaviour");
			created.Add(go);

			var behaviour = go.AddComponent<CullingGroupBehaviour>();

			Assert.AreEqual(0, behaviour.Evaluate());
		}

		[Test]
		public void CullingGroupBehaviour_EvaluateWithCameraAndNoMembersReturnsZero()
		{
			var go = new GameObject("CullingUnityComponentTests camera behaviour");
			created.Add(go);

			var cameraGo = new GameObject("CullingUnityComponentTests camera");
			created.Add(cameraGo);
			var camera = cameraGo.AddComponent<Camera>();

			var behaviour = go.AddComponent<CullingGroupBehaviour>();
			behaviour.ViewCamera = camera;

			Assert.AreEqual(0, behaviour.Evaluate());
		}
	}
}