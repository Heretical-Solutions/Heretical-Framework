// EditMode tests for the AnimationRetargeting.Unity editor sampler
// adapter (TrackSamplerAdapter) — hosted in the UPM adapter's EditMode
// test assembly.

using System;

using HereticalSolutions.Animation.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Unity;
using HereticalSolutions.AnimationRetargeting.Unity.EditorTools;

using HereticalSolutions.Math.Unity;

using NUnit.Framework;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	[TestFixture]
	public class TrackSamplerAdapterTests
	{
		private const float POSITION_TOLERANCE = 1e-4f;

		private const float ROTATION_TOLERANCE_DEGREES = 0.1f;

		private GameObject _rig;

		private GameObject _hips;

		private GameObject _spine;

		private RetargetTrackComponent _track;

		private RetargetSkeletonComponent _skeleton;

		[SetUp]
		public void SetUp()
		{
			// Rig (Animator, track, skeleton)
			// └─ Hips (0, 1, 0)
			//    └─ Spine (0, 0.25, 0)
			_rig = new GameObject("Rig");
			_rig.AddComponent<Animator>();

			_hips = new GameObject("Hips");
			_spine = new GameObject("Spine");

			_hips.transform.SetParent(_rig.transform, false);
			_spine.transform.SetParent(_hips.transform, false);

			_hips.transform.localPosition = new Vector3(0f, 1f, 0f);
			_spine.transform.localPosition = new Vector3(0f, 0.25f, 0f);

			_track = _rig.AddComponent<RetargetTrackComponent>();
			_track.Clip = BuildClip();

			_skeleton = _rig.AddComponent<RetargetSkeletonComponent>();
			_skeleton.HipsBoneId = "Hips";
		}

		[TearDown]
		public void TearDown()
		{
			if (_rig != null)
			{
				UnityEngine.Object.DestroyImmediate(_rig);
			}
		}

		/// <summary>
		/// In-memory generic clip (1 s @ 30 fps): the root's local Y runs
		/// 0 → 1 (root-path binding), Hips rotates 0 → 30° about Z (euler
		/// binding), Spine's local X runs 0 → 0.5 (position binding).
		/// </summary>
		private static AnimationClip BuildClip()
		{
			var clip = new AnimationClip { name = "AdapterFixture", frameRate = 30f };

			clip.SetCurve(
				string.Empty,
				typeof(Transform),
				"m_LocalPosition.y",
				new AnimationCurve(
					new Keyframe(0f, 0f, 1f, 1f),
					new Keyframe(1f, 1f, 1f, 1f)));

			clip.SetCurve(
				"Hips",
				typeof(Transform),
				"localEulerAnglesRaw.z",
				new AnimationCurve(
					new Keyframe(0f, 0f, 30f, 30f),
					new Keyframe(1f, 30f, 30f, 30f)));

			clip.SetCurve(
				"Hips/Spine",
				typeof(Transform),
				"m_LocalPosition.x",
				new AnimationCurve(
					new Keyframe(0f, 0f, 0.5f, 0.5f),
					new Keyframe(1f, 0.5f, 0.5f, 0.5f)));

			return clip;
		}

		[Test]
		public void Sample_WritesExpectedLocals_AnimationMode()
		{
			_track.UseAnimationModeSampler = true;

			Sample_WritesExpectedLocals();
		}

		[Test]
		public void Sample_WritesExpectedLocals_PlayableGraph()
		{
			_track.UseAnimationModeSampler = false;

			Sample_WritesExpectedLocals();
		}

		private void Sample_WritesExpectedLocals()
		{
			SkeletonModel model = _skeleton.BuildModel();

			var pose = new PoseState(model);
			pose.CaptureRestFrom(model);

			int rigIndex = model.IndexOf("Rig");
			int hipsIndex = model.IndexOf("Hips");
			int spineIndex = model.IndexOf("Hips/Spine");

			using (var adapter = new TrackSamplerAdapter(_track))
			{
				Assert.AreEqual(1f, adapter.Duration, 1e-4f, "Duration from the clip.");
				Assert.AreEqual(30f, adapter.FrameRate, 1e-4f, "Frame rate from the clip.");

				adapter.Sample(0f, model, pose);

				Assert.AreEqual(
					0f,
					pose.Local[spineIndex].LocalPosition.X,
					POSITION_TOLERANCE,
					"Spine local X at t=0.");

				Assert.AreEqual(
					0f,
					pose.Local[rigIndex].LocalPosition.Y,
					POSITION_TOLERANCE,
					"Root bone local Y at t=0 (root path resolves to the root itself).");

				adapter.Sample(0.5f, model, pose);

				Assert.AreEqual(
					0.25f,
					pose.Local[spineIndex].LocalPosition.X,
					POSITION_TOLERANCE,
					"Spine local X at t=0.5.");

				Assert.AreEqual(
					0.5f,
					pose.Local[rigIndex].LocalPosition.Y,
					POSITION_TOLERANCE,
					"Root bone local Y at t=0.5.");

				Assert.Less(
					Quaternion.Angle(
						pose.Local[hipsIndex].LocalRotation.ToUnity(),
						Quaternion.Euler(0f, 0f, 15f)),
					ROTATION_TOLERANCE_DEGREES,
					"Hips local rotation at t=0.5.");

				adapter.Sample(1f, model, pose);

				Assert.AreEqual(
					0.5f,
					pose.Local[spineIndex].LocalPosition.X,
					POSITION_TOLERANCE,
					"Spine local X at t=1.");

				Assert.Less(
					Quaternion.Angle(
						pose.Local[hipsIndex].LocalRotation.ToUnity(),
						Quaternion.Euler(0f, 0f, 30f)),
					ROTATION_TOLERANCE_DEGREES,
					"Hips local rotation at t=1.");
			}
		}

		[Test]
		public void Dispose_LeavesAnimationModeOff()
		{
			_track.UseAnimationModeSampler = true;

			bool wasInAnimationMode = AnimationMode.InAnimationMode();

			using (var adapter = new TrackSamplerAdapter(_track))
			{
				SkeletonModel model = _skeleton.BuildModel();

				var pose = new PoseState(model);

				adapter.Sample(0.25f, model, pose);
			}

			Assert.AreEqual(
				wasInAnimationMode,
				AnimationMode.InAnimationMode(),
				"Disposing the adapter changed the ambient AnimationMode state.");
		}

		[Test]
		public void Sample_LeavesNoResidualState_AfterDispose()
		{
			_track.UseAnimationModeSampler = true;

			SkeletonModel model = _skeleton.BuildModel();

			var pose = new PoseState(model);

			var before = AnimationModeSampler.CaptureLocalTRS(_rig);

			using (var adapter = new TrackSamplerAdapter(_track))
			{
				adapter.Sample(0.5f, model, pose);
				adapter.Sample(1f, model, pose);
			}

			Assert.IsTrue(
				AnimationModeSampler.VerifyNoResidualState(before),
				"Sampling left residual transform state behind.");
		}

		[Test]
		public void Sample_AfterDispose_Throws()
		{
			var adapter = new TrackSamplerAdapter(_track);

			adapter.Dispose();
			adapter.Dispose(); // Idempotent.

			SkeletonModel model = _skeleton.BuildModel();

			var pose = new PoseState(model);

			Assert.Throws<ObjectDisposedException>(
				() => adapter.Sample(0f, model, pose));
		}

		[Test]
		public void Constructor_WithoutClip_Throws()
		{
			_track.Clip = null;

			Assert.Throws<InvalidOperationException>(
				() => new TrackSamplerAdapter(_track));

			Assert.IsFalse(
				AnimationMode.InAnimationMode(),
				"Animation mode must not be entered when construction fails.");
		}
	}
}
