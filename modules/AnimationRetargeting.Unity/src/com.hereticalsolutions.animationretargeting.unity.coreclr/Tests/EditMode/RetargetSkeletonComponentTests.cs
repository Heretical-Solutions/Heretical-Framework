// EditMode tests for the AnimationRetargeting.Unity runtime component
// (RetargetSkeletonComponent) — hosted in the UPM adapter's EditMode
// test assembly.

using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Unity;

using HereticalSolutions.Math.Unity;

using NUnit.Framework;

using UnityEngine;

using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	[TestFixture]
	public class RetargetSkeletonComponentTests
	{
		private const float POSITION_TOLERANCE = 1e-5f;

		private const float ROTATION_TOLERANCE_DEGREES = 1e-2f;

		private GameObject _rig;

		private GameObject _hips;

		private GameObject _spine;

		private GameObject _head;

		private RetargetSkeletonComponent _component;

		[SetUp]
		public void SetUp()
		{
			// Rig
			// └─ Hips (0, 1, 0)
			//    └─ Spine (0, 0.25, 0)
			//       └─ Head (0, 0.2, 0)
			_rig = new GameObject("Rig");
			_hips = new GameObject("Hips");
			_spine = new GameObject("Spine");
			_head = new GameObject("Head");

			_hips.transform.SetParent(_rig.transform, false);
			_spine.transform.SetParent(_hips.transform, false);
			_head.transform.SetParent(_spine.transform, false);

			_hips.transform.localPosition = new Vector3(0f, 1f, 0f);
			_spine.transform.localPosition = new Vector3(0f, 0.25f, 0f);
			_head.transform.localPosition = new Vector3(0f, 0.2f, 0f);

			_component = _rig.AddComponent<RetargetSkeletonComponent>();
			_component.HipsBoneId = "Hips";
		}

		[TearDown]
		public void TearDown()
		{
			if (_rig != null)
			{
				Object.DestroyImmediate(_rig);
			}
		}

		[Test]
		public void BuildModel_Topology_Ids_AndRestPose_AreCorrect()
		{
			SkeletonModel model = _component.BuildModel();

			Assert.AreEqual(4, model.BoneCount, "Bone count.");

			Assert.AreEqual("Rig", model.RootBoneId, "Root bone id is the root transform's name.");

			Assert.GreaterOrEqual(model.IndexOf("Hips"), 0, "Hips resolves.");
			Assert.GreaterOrEqual(model.IndexOf("Hips/Spine"), 0, "Spine resolves.");
			Assert.GreaterOrEqual(model.IndexOf("Hips/Spine/Head"), 0, "Head resolves.");

			int rigIndex = model.IndexOf("Rig");
			int hipsIndex = model.IndexOf("Hips");
			int spineIndex = model.IndexOf("Hips/Spine");
			int headIndex = model.IndexOf("Hips/Spine/Head");

			Assert.AreEqual(-1, model.Bones[rigIndex].ParentIndex, "Root is parent-less.");
			Assert.AreEqual(rigIndex, model.Bones[hipsIndex].ParentIndex, "Hips parent is the root.");
			Assert.AreEqual(hipsIndex, model.Bones[spineIndex].ParentIndex, "Spine parent is Hips.");
			Assert.AreEqual(spineIndex, model.Bones[headIndex].ParentIndex, "Head parent is Spine.");

			// Rest pose = the hierarchy's current local TRS.
			AssertPosition(
				new NVector3(0f, 1f, 0f),
				model.Bones[hipsIndex].RestLocalPosition,
				"Hips rest local position.");

			AssertPosition(
				new NVector3(0f, 0.25f, 0f),
				model.Bones[spineIndex].RestLocalPosition,
				"Spine rest local position.");

			// World rest caches: Hips at (0, 1, 0), Head at (0, 1.45, 0).
			AssertPosition(
				new NVector3(0f, 1f, 0f),
				model.RestWorldPositions[hipsIndex],
				"Hips rest world position.");

			AssertPosition(
				new NVector3(0f, 1.45f, 0f),
				model.RestWorldPositions[headIndex],
				"Head rest world position.");

			// The hips binding is applied from the serialized id.
			Assert.AreEqual("Hips", model.HipsBoneId, "Hips bone id applied.");
			Assert.AreEqual(1f, model.HipsRestHeight, POSITION_TOLERANCE, "Hips rest height.");
		}

		[Test]
		public void BuildModel_BoneIds_AreStableAcrossRebuilds()
		{
			SkeletonModel first = _component.BuildModel();
			SkeletonModel second = _component.BuildModel();

			Assert.AreEqual(first.BoneCount, second.BoneCount, "Bone count stable.");

			for (int i = 0; i < first.BoneCount; i++)
			{
				Assert.AreEqual(
					first.Bones[i].Id,
					second.Bones[i].Id,
					$"Bone id at index {i} stable.");
			}
		}

		[Test]
		public void BuildModel_Roles_ComeFromSkinnedMeshRendererBones()
		{
			var renderer = _rig.AddComponent<SkinnedMeshRenderer>();
			renderer.bones = new[] { _hips.transform };

			SkeletonModel model = _component.BuildModel();

			Assert.AreEqual(
				BoneRole.Deforming,
				model.Bones[model.IndexOf("Hips")].Role,
				"Skinned bone builds as Deforming.");

			Assert.AreEqual(
				BoneRole.Locator,
				model.Bones[model.IndexOf("Hips/Spine")].Role,
				"Non-skinned bone builds as Locator.");
		}

		[Test]
		public void CapturePose_ApplyPose_RoundTrips()
		{
			_component.BuildModel();

			PoseState captured = _component.CapturePose();

			// Disturb the hierarchy.
			_spine.transform.localPosition = new Vector3(1f, -2f, 3f);
			_spine.transform.localRotation = Quaternion.Euler(10f, 20f, 30f);
			_head.transform.localScale = new Vector3(2f, 2f, 2f);

			_component.ApplyPose(captured);

			AssertPosition(
				new NVector3(0f, 0.25f, 0f),
				_spine.transform.localPosition.ToNumerics(),
				"Spine local position restored.");

			Assert.Less(
				Quaternion.Angle(
					_spine.transform.localRotation,
					Quaternion.identity),
				ROTATION_TOLERANCE_DEGREES,
				"Spine local rotation restored.");

			AssertPosition(
				new NVector3(1f, 1f, 1f),
				_head.transform.localScale.ToNumerics(),
				"Head local scale restored.");
		}

		[Test]
		public void ApplyPose_WritesExpectedLocals_RootIncluded()
		{
			SkeletonModel model = _component.BuildModel();

			var pose = new PoseState(model);
			pose.CaptureRestFrom(model);

			// Move the root bone itself.
			int rigIndex = model.IndexOf("Rig");

			BonePose rigPose = pose.Local[rigIndex];
			rigPose.LocalPosition = new NVector3(1f, 2f, 3f);
			pose.SetLocal(rigIndex, rigPose);

			// Rotate the spine 45° about Z.
			int spineIndex = model.IndexOf("Hips/Spine");

			NQuaternion spineRotation =
				NQuaternion.CreateFromAxisAngle(
					NVector3.UnitZ,
					Mathf.Deg2Rad * 45f);

			BonePose spinePose = pose.Local[spineIndex];
			spinePose.LocalRotation = spineRotation;
			pose.SetLocal(spineIndex, spinePose);

			_component.ApplyPose(pose);

			AssertPosition(
				new NVector3(1f, 2f, 3f),
				_rig.transform.localPosition.ToNumerics(),
				"Root local position written.");

			Assert.Less(
				Quaternion.Angle(
					_spine.transform.localRotation,
					Quaternion.Euler(0f, 0f, 45f)),
				ROTATION_TOLERANCE_DEGREES,
				"Spine local rotation written.");
		}

		[Test]
		public void GizmoBoneWalk_DoesNotThrow_AndCoversAllBones()
		{
			// Gizmos.* itself may only run inside a real gizmo message (the
			// engine throws otherwise), so the drawing's traversal is
			// exercised through the component's internal walk instead.
			_component.BuildModel();

			int joints = 0;
			int segments = 0;

			Assert.DoesNotThrow(
				() => RetargetSkeletonComponent.WalkBones(
					_component.RootTransform,
					joint => joints++,
					(parent, child) => segments++),
				"The gizmo bone walk does not throw.");

			Assert.AreEqual(4, joints, "Every transform is visited as a joint.");
			Assert.AreEqual(3, segments, "Every parent-child pair is visited as a segment.");
		}

		private static void AssertPosition(
			NVector3 expected,
			NVector3 actual,
			string message)
		{
			Assert.Less(
				NVector3.Distance(expected, actual),
				POSITION_TOLERANCE,
				$"{message} — expected {expected}, got {actual}.");
		}
	}
}
