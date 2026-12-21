// EditMode tests for the AnimationRetargeting.Unity runtime component
// (LocatorComponent) — hosted in the UPM adapter's EditMode test
// assembly.

using System;

using HereticalSolutions.AnimationRetargeting.Locators;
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
	public class LocatorComponentTests
	{
		private const float POSITION_TOLERANCE = 1e-4f;

		private const float ROTATION_TOLERANCE_DEGREES = 1e-2f;

		private GameObject _rig;

		private GameObject _hips;

		private RetargetSkeletonComponent _skeleton;

		private GameObject _locatorObject;

		private LocatorComponent _locator;

		[SetUp]
		public void SetUp()
		{
			// Rig
			// └─ Hips (0, 1, 0), rotated 30° about Y (a non-trivial rest
			//    rotation so offset composition is exercised)
			_rig = new GameObject("Rig");
			_hips = new GameObject("Hips");

			_hips.transform.SetParent(_rig.transform, false);

			_hips.transform.localPosition = new Vector3(0f, 1f, 0f);
			_hips.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);

			_skeleton = _rig.AddComponent<RetargetSkeletonComponent>();
			_skeleton.HipsBoneId = "Hips";

			_locatorObject = new GameObject("Grip");
			_locator = _locatorObject.AddComponent<LocatorComponent>();
		}

		[TearDown]
		public void TearDown()
		{
			if (_rig != null)
			{
				UnityEngine.Object.DestroyImmediate(_rig);
			}

			if (_locatorObject != null)
			{
				UnityEngine.Object.DestroyImmediate(_locatorObject);
			}
		}

		[Test]
		public void ToDefinition_BoneHost_ResolvesBoneId_AndCarriesOffsets()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.LocatorId = "Grip";
			_locator.HostBone = _hips.transform;
			_locator.LocalOffset = new Vector3(0.1f, 0.2f, 0.3f);
			_locator.LocalRotationOffset = Quaternion.Euler(10f, 20f, 30f);

			LocatorDefinition definition = _locator.ToDefinition(model);

			Assert.AreEqual("Grip", definition.Id, "Locator id.");
			Assert.AreEqual("Hips", definition.BoneId, "Host bone resolved to its bone id.");
			Assert.IsFalse(definition.IsDynamic, "Not dynamic.");

			AssertPosition(
				new NVector3(0.1f, 0.2f, 0.3f),
				definition.LocalOffset,
				"Local offset carried over.");

			AssertRotation(
				Quaternion.Euler(10f, 20f, 30f).ToNumerics(),
				definition.LocalRotationOffset,
				"Rotation offset carried over.");
		}

		[Test]
		public void ToDefinition_RootHost_ResolvesToRootBoneId()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.HostBone = _rig.transform;

			LocatorDefinition definition = _locator.ToDefinition(model);

			Assert.AreEqual(
				"Rig",
				definition.BoneId,
				"A host on the rig root resolves to the root bone id (the root transform's name).");
		}

		[Test]
		public void ToDefinition_HostOutsideTheRig_Throws()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.HostBone = _locatorObject.transform;

			Assert.Throws<InvalidOperationException>(
				() => _locator.ToDefinition(model));
		}

		[Test]
		public void ToDefinition_BoneHost_CompositionMatchesResolverEvaluation()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.LocatorId = "Grip";
			_locator.HostBone = _hips.transform;
			_locator.LocalOffset = new Vector3(0.1f, 0.2f, 0.3f);
			_locator.LocalRotationOffset = Quaternion.Euler(10f, 20f, 30f);

			LocatorDefinition definition = _locator.ToDefinition(model);

			var pose = new PoseState(model);
			pose.CaptureRestFrom(model);

			var resolver = new PoseDrivenLocatorResolver();

			resolver.Evaluate(
				definition,
				model,
				pose,
				frame: 0,
				out NVector3 worldPosition,
				out NQuaternion worldRotation);

			// Manual composition: world = boneWorld * offset (rigid — bone
			// scale does not apply), per the LocatorDefinition contract.
			int hipsIndex = model.IndexOf("Hips");

			NVector3 bonePosition = model.RestWorldPositions[hipsIndex];
			NQuaternion boneRotation = model.RestWorldRotations[hipsIndex];

			NVector3 expectedPosition = bonePosition
				+ NVector3.Transform(
					definition.LocalOffset,
					boneRotation);

			NQuaternion expectedRotation = NQuaternion.Normalize(
				boneRotation * definition.LocalRotationOffset);

			AssertPosition(expectedPosition, worldPosition, "Resolver world position.");
			AssertRotation(expectedRotation, worldRotation, "Resolver world rotation.");
		}

		[Test]
		public void ToDefinition_Static_IsWorldFixed()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.LocatorId = "Mount";
			_locator.HostBone = null;
			_locator.LocalOffset = new Vector3(1f, 2f, 3f);
			_locator.LocalRotationOffset = Quaternion.Euler(0f, 90f, 0f);

			LocatorDefinition definition = _locator.ToDefinition(model);

			Assert.IsNull(definition.BoneId, "Static locator has no host bone.");

			// Static locators interpret the offsets as world-space TRS; the
			// resolver returns them verbatim.
			var pose = new PoseState(model);
			pose.CaptureRestFrom(model);

			var resolver = new PoseDrivenLocatorResolver();

			resolver.Evaluate(
				definition,
				model,
				pose,
				frame: 0,
				out NVector3 worldPosition,
				out NQuaternion worldRotation);

			AssertPosition(
				new NVector3(1f, 2f, 3f),
				worldPosition,
				"Static world position is the offset verbatim.");

			AssertRotation(
				Quaternion.Euler(0f, 90f, 0f).ToNumerics(),
				worldRotation,
				"Static world rotation is the offset verbatim.");
		}

		[Test]
		public void ToDefinition_Dynamic_PassesTheFlagThrough()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.IsDynamic = true;
			_locator.HostBone = _hips.transform;

			LocatorDefinition definition = _locator.ToDefinition(model);

			Assert.IsTrue(definition.IsDynamic, "Dynamic flag carried over.");
			Assert.AreEqual("Hips", definition.BoneId, "Host still resolves.");
		}

		[Test]
		public void LocatorId_DefaultsToGameObjectName()
		{
			SkeletonModel model = _skeleton.BuildModel();

			_locator.LocatorId = string.Empty;

			LocatorDefinition definition = _locator.ToDefinition(model);

			Assert.AreEqual("Grip", definition.Id, "Empty id falls back to the GameObject name.");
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

		private static void AssertRotation(
			NQuaternion expected,
			NQuaternion actual,
			string message)
		{
			float dot = MathF.Abs(NQuaternion.Dot(
				NQuaternion.Normalize(expected),
				NQuaternion.Normalize(actual)));

			float angleDegrees = 2f * Mathf.Acos(Mathf.Min(1f, dot)) * Mathf.Rad2Deg;

			Assert.Less(
				angleDegrees,
				ROTATION_TOLERANCE_DEGREES,
				$"{message} — angular deviation {angleDegrees}°.");
		}
	}
}
