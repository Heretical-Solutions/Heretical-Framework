// EditMode tests for the Curves tab command bridge and the scene curve
// handles — hosted in the AnimationRetargeting.Unity UPM adapter's
// EditMode test assembly.

using System.Collections.Generic;

using NUnit.Framework;

using UnityEditor;

using UnityEngine;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Unity;
using HereticalSolutions.AnimationRetargeting.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using UObject = UnityEngine.Object;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	/// <summary>
	/// Scene-fixture tests for the Curves tab intents and scene curve
	/// handle plumbing: a 4-bone target rig (root → Hips → Arm → Hand), a
	/// synthetic working clip retained into the session (the population
	/// seam <see cref="WorkbenchSession.RetainLastBake"/>, shared with the
	/// bake path), and the real <see cref="WorkbenchCommands"/> bridge
	/// over a plain state/session — no window needed.
	/// </summary>
	[TestFixture]
	public class CurveEditTests
	{
		private const float FRAME_RATE = 30f;

		private const float TOLERANCE = 1e-4f;

		private GameObject _rig;

		private RetargetSkeletonComponent _skeleton;

		private SkeletonModel _model;

		private Transform _handTransform;

		private WorkbenchState _state;

		private WorkbenchSession _session;

		private WorkbenchCommands _commands;

		[SetUp]
		public void SetUp()
		{
			// Rig: root at origin → Hips (0,1,0) → Arm (0,0.5,0) →
			// Hand (0,0.5,0), identity rotations.
			_rig = new GameObject("CurveRig");

			var hips = new GameObject("Hips");

			hips.transform.SetParent(_rig.transform, false);

			hips.transform.localPosition = new Vector3(0f, 1f, 0f);

			var arm = new GameObject("Arm");

			arm.transform.SetParent(hips.transform, false);

			arm.transform.localPosition = new Vector3(0f, 0.5f, 0f);

			var hand = new GameObject("Hand");

			hand.transform.SetParent(arm.transform, false);

			hand.transform.localPosition = new Vector3(0f, 0.5f, 0f);

			_handTransform = hand.transform;

			_skeleton = _rig.AddComponent<RetargetSkeletonComponent>();
			_skeleton.HipsBoneId = "Hips";

			_model = _skeleton.BuildModel();

			_state = new WorkbenchState();

			_session = new WorkbenchSession();

			_commands = new WorkbenchCommands(_state, _session);

			_commands.SyncFromScene();

			_commands.SetTargetSkeleton(IndexOfTargetSkeleton());

			// The synthetic working clip (3 frames @30fps): the root
			// drifts +X, the Arm swings 0°→90° about X. Retaining mirrors
			// the bake path (pristine + working deep copy).
			_session.RetainLastBake(BuildWorkingClip(_model), _model);
		}

		[TearDown]
		public void TearDown()
		{
			_commands?.Shutdown();

			// Safety net: a failing test must not leave a session active.
			PreviewSession.RestoreActiveForDomainShutdown();

			if (_rig != null)
			{
				UObject.DestroyImmediate(_rig);
			}

			// Isolate the undo stack between tests.
			Undo.ClearAll();
		}

		private int IndexOfTargetSkeleton()
		{
			for (int i = 0; i < _state.Skeletons.Count; i++)
			{
				if (_state.Skeletons[i].InstanceId
					== _skeleton.GetInstanceID())
				{
					return i;
				}
			}

			Assert.Fail("Skeleton component not mirrored in the state.");

			return -1;
		}

		private static AnimationClipData BuildWorkingClip(SkeletonModel model)
		{
			var track = new SampledTrack
			{
				FrameRate = FRAME_RATE,
				Duration = 2f / FRAME_RATE,
				Frames = new BonePose[3][]
			};

			for (int f = 0; f < 3; f++)
			{
				track.Frames[f] = new BonePose[model.BoneCount];

				for (int b = 0; b < model.BoneCount; b++)
				{
					track.Frames[f][b] = new BonePose
					{
						LocalPosition = model.Bones[b].RestLocalPosition,
						LocalRotation = model.Bones[b].RestLocalRotation,
						LocalScale = model.Bones[b].RestLocalScale
					};
				}

				track.Frames[f][model.IndexOf("CurveRig")].LocalPosition =
					new NVector3(0.25f * f, 0f, 0f);

				track.Frames[f][model.IndexOf("Hips/Arm")].LocalRotation =
					RetargetTestRigs.RotX(45f * f);
			}

			return SampledTrackConverter.ToClipData(track, model, "CurveWork");
		}

		private static AnimationChannel FindChannel(
			AnimationClipData clip,
			string boneId,
			EChannelProperty property)
		{
			foreach (AnimationChannel channel in clip.Channels)
			{
				if (channel != null
					&& channel.Binding.TargetId == boneId
					&& channel.Binding.Property == property)
				{
					return channel;
				}
			}

			Assert.Fail($"Channel ({boneId}, {property}) not found.");

			return null;
		}

		/// <summary>
		/// FK-evaluates the bone's world position from clip data alone
		/// (rest + channel overwrites through the skeleton model) — the
		/// evaluation path the assertions measure.
		/// </summary>
		private static NVector3 EvaluateWorldPosition(
			AnimationClipData clip,
			SkeletonModel model,
			string boneId,
			float time)
		{
			var pose = new PoseState(model);

			pose.CaptureRestFrom(model);

			var sink = new PoseAccumulator();

			new ClipSampler().Sample(clip, time, sink);

			for (int b = 0; b < model.BoneCount; b++)
			{
				BonePose bonePose = pose.Local[b];

				if (sink.Positions.TryGetValue(model.Bones[b].Id, out NVector3 p))
				{
					bonePose.LocalPosition = p;
				}

				if (sink.Rotations.TryGetValue(model.Bones[b].Id, out NQuaternion q))
				{
					bonePose.LocalRotation = q;
				}

				pose.SetLocal(b, bonePose);
			}

			pose.EvaluateWorld();

			return pose.WorldPositions[model.IndexOf(boneId)];
		}

		private static NQuaternion SampleRotation(
			AnimationClipData clip,
			string boneId,
			float time)
		{
			var sink = new PoseAccumulator();

			new ClipSampler().Sample(clip, time, sink);

			return sink.Rotations[boneId];
		}

		#region Key mirroring & selection

		[Test]
		public void KeyMirror_ReflectsWorkingClipChannel()
		{
			_commands.CurveSelectBone("Hips/Arm");

			Assert.IsTrue(_state.Curves.HasWorkingClip);
			Assert.AreEqual("CurveWork", _state.Curves.WorkingClipName);
			Assert.IsTrue(_state.Curves.CanEditLastBake);
			Assert.AreEqual(2f / FRAME_RATE, _state.Curves.ClipDuration, 1e-6f);

			Assert.AreEqual(3, _state.Curves.Keys.Count,
				"One mirrored row per position key.");

			for (int i = 0; i < 3; i++)
			{
				Assert.AreEqual(i / FRAME_RATE, _state.Curves.Keys[i].Time, 1e-6f);
				Assert.AreEqual(0f, _state.Curves.Keys[i].X, 1e-6f);
				Assert.AreEqual(0.5f, _state.Curves.Keys[i].Y, 1e-6f);
				Assert.AreEqual(0f, _state.Curves.Keys[i].Z, 1e-6f);
			}

			// Op ranges default to the channel's key range.
			Assert.AreEqual(0f, _state.Curves.TranslateT0, 1e-6f);
			Assert.AreEqual(2f / FRAME_RATE, _state.Curves.TranslateT1, 1e-6f);

			_commands.CurveSelectChannel(ECurveChannelKind.Rotation);

			Assert.AreEqual(3, _state.Curves.Keys.Count);

			Assert.AreEqual(1f, _state.Curves.Keys[0].W, 1e-5f,
				"Frame 0: identity rotation.");

			Assert.AreEqual(
				System.MathF.Cos(System.MathF.PI / 8f),
				_state.Curves.Keys[1].W,
				1e-4f,
				"Frame 1: RotX(45°) — w = cos(22.5°).");
		}

		[Test]
		public void CurveToggleKey_MirrorsSelection()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			_commands.CurveToggleKey(2);
			_commands.CurveToggleKey(0);

			Assert.AreEqual(
				new[] { 0, 2 },
				_state.Curves.SelectedKeyIndices.ToArray(),
				"The bridge routes toggles through the bookkeeping (sorted).");

			_commands.CurveToggleKey(0);

			Assert.AreEqual(
				new[] { 2 },
				_state.Curves.SelectedKeyIndices.ToArray());
		}

		#endregion

		#region Edit intents

		[Test]
		public void CurveTranslate_MovesChannelWorldTrajectory()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			const float time = 1f / FRAME_RATE;

			NVector3 before = EvaluateWorldPosition(
				_session.LastBakedClip,
				_model,
				"Hips/Arm/Hand",
				time);

			var delta = new NVector3(0f, 0.5f, 0f);

			_commands.CurveTranslate(delta, 0f, 1f);

			NVector3 after = EvaluateWorldPosition(
				_session.WorkingClip,
				_model,
				"Hips/Arm/Hand",
				time);

			float error = NVector3.Distance(after, before + delta);

			Assert.LessOrEqual(
				error,
				TOLERANCE,
				$"The intent moves the channel by the world delta (error {error}).");

			Assert.IsTrue(_session.WorkingClipDirty);
			Assert.IsTrue(_state.Curves.WorkingClipDirty);
			Assert.IsTrue(_state.Curves.CanUndo,
				"The edit pushed a session undo snapshot.");
		}

		[Test]
		public void CurveScaleSwing_DoublesDeviation()
		{
			_commands.CurveSelectBone("Hips/Arm");

			_commands.CurveScaleSwing(2f, 0f, 2f / FRAME_RATE);

			NQuaternion sampled = SampleRotation(
				_session.WorkingClip,
				"Hips/Arm",
				2f / FRAME_RATE);

			float angle = RetargetTestRigs.AngleBetween(
				RetargetTestRigs.RotX(180f),
				sampled);

			Assert.LessOrEqual(
				angle,
				1e-3f,
				"2× swing scale doubles the deviation angle.");
		}

		[Test]
		public void CurveWarp_PreservesMappedKeyValues_AndExtendsDuration()
		{
			_commands.CurveSelectBone("Hips/Arm");

			const float t0 = 1f / FRAME_RATE;
			const float t1 = 2f / FRAME_RATE;
			const float newT1 = 3f / FRAME_RATE;

			_commands.CurveWarp(t0, t1, t0, newT1);

			Assert.AreEqual(
				3f / FRAME_RATE,
				_session.WorkingClip.Duration,
				1e-6f,
				"The clip extends by (newT1 − t1).");

			NQuaternion warped = SampleRotation(
				_session.WorkingClip,
				"Hips/Arm",
				newT1);

			NQuaternion original = SampleRotation(
				_session.LastBakedClip,
				"Hips/Arm",
				t1);

			float angle = RetargetTestRigs.AngleBetween(warped, original);

			Assert.LessOrEqual(
				angle,
				TOLERANCE,
				"Warp preserves values at mapped key times.");
		}

		[Test]
		public void CurveDeleteSelectedKeys_RemovesThem()
		{
			_commands.CurveSelectBone("Hips/Arm");

			_commands.CurveToggleKey(0);
			_commands.CurveToggleKey(2);

			_commands.CurveDeleteSelectedKeys();

			AnimationChannel channel = FindChannel(
				_session.WorkingClip,
				"Hips/Arm",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(1, channel.Vec3.KeyCount);
			Assert.AreEqual(1f / FRAME_RATE, channel.Vec3.GetKey(0).Time, 1e-6f,
				"The middle key survives.");

			Assert.IsEmpty(_state.Curves.SelectedKeyIndices,
				"Deletion clears the selection (indices invalidated).");

			Assert.AreEqual(1, _state.Curves.Keys.Count,
				"The key table re-mirrored.");
		}

		#endregion

		#region Preview refresh & non-destructiveness

		[Test]
		public void CurveEdit_RefreshesPreview_AndPreviewEndRestores()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			_commands.BeginPreview();

			_state.CurrentTime = 0f;

			int appliesBefore = _session.PreviewPoseApplyCount;

			_commands.CurveTranslate(new NVector3(0.5f, 0f, 0f), 0f, 1f);

			Assert.AreEqual(
				appliesBefore + 1,
				_session.PreviewPoseApplyCount,
				"The edit re-applied the edited clip at the scrub time.");

			Assert.LessOrEqual(
				Vector3.Distance(
					_handTransform.localPosition,
					new Vector3(0.5f, 0.5f, 0f)),
				TOLERANCE,
				"The preview wrote the edited pose onto the hierarchy " +
				"(identity parent rotations: world delta == local delta).");

			_commands.EndPreview();

			Assert.AreEqual(
				new Vector3(0f, 0.5f, 0f),
				_handTransform.localPosition,
				"Ending the preview restores the pre-edit pose (K7).");
		}

		[Test]
		public void CurveEdit_WithoutPreview_IsDataOnly()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			int appliesBefore = _session.PreviewPoseApplyCount;

			_commands.CurveTranslate(new NVector3(0.5f, 0f, 0f), 0f, 1f);

			Assert.AreEqual(
				appliesBefore,
				_session.PreviewPoseApplyCount,
				"No preview session → no scene writes.");

			Assert.AreEqual(
				new Vector3(0f, 0.5f, 0f),
				_handTransform.localPosition,
				"The hierarchy is untouched without a preview session.");
		}

		#endregion

		#region Session undo & last-bake adoption

		[Test]
		public void CurveUndoRedo_RevertsAndReappliesWorkingClip()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			_commands.CurveTranslate(new NVector3(0f, 0.5f, 0f), 0f, 1f);

			AnimationChannel edited = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			float editedY = edited.Vec3.GetKey(1).Value.Y;

			Assert.AreNotEqual(
				0.5f,
				editedY,
				"The edit moved key 1 off its pristine value. (The " +
				"parent Arm is RotX(45°) at key 1, so the world delta " +
				"maps into a rotated local frame — the FK-side equality " +
				"is covered by CurveTranslate_MovesChannelWorldTrajectory.)");

			// Session-scoped undo (the working clip is POCO data — Unity
			// Undo covers component mutations; clip edits are covered by
			// the session snapshot stack, documented on the interface).
			_commands.CurveUndoEdit();

			AnimationChannel reverted = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(0.5f, reverted.Vec3.GetKey(1).Value.Y, 1e-6f,
				"Undo reverts to the pristine bake values.");

			_commands.CurveRedoEdit();

			AnimationChannel reapplied = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(editedY, reapplied.Vec3.GetKey(1).Value.Y, 1e-6f,
				"Redo reapplies the edited values exactly.");
		}

		[Test]
		public void CurveEditLastBake_ReadoptsPristineAndClearsUndo()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			_commands.CurveTranslate(new NVector3(0f, 0.5f, 0f), 0f, 1f);

			Assert.IsTrue(_state.Curves.WorkingClipDirty);

			_commands.CurveEditLastBake();

			AnimationChannel channel = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(0.5f, channel.Vec3.GetKey(1).Value.Y, 1e-6f,
				"Re-adopting the last bake discards the edits.");

			Assert.IsFalse(_state.Curves.WorkingClipDirty);
			Assert.IsFalse(_state.Curves.CanUndo,
				"Adoption resets the session undo stacks.");
		}

		[Test]
		public void CurveGesture_GroupsDragIntoOneUndoStep()
		{
			_commands.CurveSelectBone("Hips/Arm/Hand");

			_commands.CurveToggleKey(1);

			_commands.BeginCurveGesture();

			_commands.CurveDragSelectedKeys(new NVector3(0.1f, 0f, 0f));
			_commands.CurveDragSelectedKeys(new NVector3(0.1f, 0f, 0f));

			_commands.EndCurveGesture();

			Assert.AreEqual(
				1,
				_session.WorkingClipUndoCount,
				"The whole drag gesture is one undo step.");

			AnimationChannel channel = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(0.2f, channel.Vec3.GetKey(1).Value.X, 1e-5f,
				"Incremental drag deltas accumulate on key 1 only.");

			Assert.AreEqual(0f, channel.Vec3.GetKey(0).Value.X, 1e-6f,
				"Unselected keys are untouched.");

			_commands.CurveUndoEdit();

			channel = FindChannel(
				_session.WorkingClip,
				"Hips/Arm/Hand",
				EChannelProperty.LocalPosition);

			Assert.AreEqual(0f, channel.Vec3.GetKey(1).Value.X, 1e-6f,
				"One undo reverts the whole gesture.");
		}

		[Test]
		public void CurveScaleSwingAbsolute_RestoresBaselinePerEvent()
		{
			_commands.CurveSelectBone("Hips/Arm");

			_commands.BeginCurveGesture();

			// Two absolute drag events at ×2: without the baseline
			// restore the second would compound to ×4.
			_commands.CurveScaleSwingAbsolute(2f, 0f, 2f / FRAME_RATE);
			_commands.CurveScaleSwingAbsolute(2f, 0f, 2f / FRAME_RATE);

			_commands.EndCurveGesture();

			NQuaternion sampled = SampleRotation(
				_session.WorkingClip,
				"Hips/Arm",
				2f / FRAME_RATE);

			float angle = RetargetTestRigs.AngleBetween(
				RetargetTestRigs.RotX(180f),
				sampled);

			Assert.LessOrEqual(
				angle,
				1e-3f,
				"Absolute swing drags are baseline-exact (×2, not ×4).");
		}

		#endregion

		#region Guards

		[Test]
		public void CurveIntents_WithoutWorkingClip_AreSafeNoOps()
		{
			var freshState = new WorkbenchState();

			var freshSession = new WorkbenchSession();

			var freshCommands = new WorkbenchCommands(freshState, freshSession);

			Assert.DoesNotThrow(
				() => freshCommands.CurveTranslate(
					new NVector3(1f, 0f, 0f), 0f, 1f));

			StringAssert.Contains(
				"working clip",
				freshState.StatusMessage);

			Assert.DoesNotThrow(
				() => freshCommands.CurveDeleteSelectedKeys());

			Assert.DoesNotThrow(() => freshCommands.CurveEditLastBake());

			StringAssert.Contains(
				"Nothing baked",
				freshState.StatusMessage);

			Assert.DoesNotThrow(() => freshCommands.CurveUndoEdit());

			Assert.IsFalse(freshState.Curves.HasWorkingClip);
		}

		[Test]
		public void CurveIntents_WithoutBoneSelection_AreSafeNoOps()
		{
			// Working clip exists, but no bone selected.
			_commands.CurveTranslate(new NVector3(1f, 0f, 0f), 0f, 1f);

			StringAssert.Contains("selected bone", _state.StatusMessage);

			// An unknown bone is rejected before touching the clip.
			_commands.CurveSelectBone("No/Such/Bone");

			_commands.CurveTranslate(new NVector3(1f, 0f, 0f), 0f, 1f);

			StringAssert.Contains("not a bone", _state.StatusMessage);
		}

		#endregion

		#region Handle math (pure helpers)

		[Test]
		public void HandleMath_NormalizedRect_SwapsCorners()
		{
			Rect rect = CurveSceneHandleMath.NormalizedRect(
				new Vector2(10f, 30f),
				new Vector2(5f, 20f));

			Assert.AreEqual(5f, rect.xMin, 1e-6f);
			Assert.AreEqual(20f, rect.yMin, 1e-6f);
			Assert.AreEqual(10f, rect.xMax, 1e-6f);
			Assert.AreEqual(30f, rect.yMax, 1e-6f);
		}

		[Test]
		public void HandleMath_RectContains_InclusiveEdges()
		{
			Rect rect = CurveSceneHandleMath.NormalizedRect(
				Vector2.zero,
				new Vector2(10f, 10f));

			Assert.IsTrue(
				CurveSceneHandleMath.RectContains(rect, new Vector2(5f, 5f)));

			Assert.IsTrue(
				CurveSceneHandleMath.RectContains(rect, Vector2.zero),
				"Corner on the edge counts as inside.");

			Assert.IsTrue(
				CurveSceneHandleMath.RectContains(rect, new Vector2(10f, 10f)),
				"Max edge counts as inside.");

			Assert.IsFalse(
				CurveSceneHandleMath.RectContains(rect, new Vector2(10.5f, 5f)));
		}

		[Test]
		public void HandleMath_RectSelectIndices_PicksSubset()
		{
			var points = new List<Vector2>
			{
				new Vector2(1f, 1f),
				new Vector2(50f, 50f),
				new Vector2(100f, 100f)
			};

			Rect rect = CurveSceneHandleMath.NormalizedRect(
				Vector2.zero,
				new Vector2(60f, 60f));

			List<int> hit = CurveSceneHandleMath.RectSelectIndices(rect, points);

			Assert.AreEqual(new[] { 0, 1 }, hit.ToArray(),
				"Ascending indices of the enclosed points.");

			hit = CurveSceneHandleMath.RectSelectIndices(
				CurveSceneHandleMath.NormalizedRect(
					new Vector2(200f, 200f),
					new Vector2(300f, 300f)),
				points);

			Assert.IsEmpty(hit);
		}

		[Test]
		public void HandleMath_DragDelta_IsCurrentMinusStart()
		{
			Vector3 delta = CurveSceneHandleMath.DragDelta(
				new Vector3(1f, 2f, 3f),
				new Vector3(1.5f, 2f, 2.5f));

			Assert.AreEqual(new Vector3(0.5f, 0f, -0.5f), delta);
		}

		[Test]
		public void HandleMath_SwingScaleFromRadii_RatioClampsAndGuards()
		{
			Assert.AreEqual(
				2f,
				CurveSceneHandleMath.SwingScaleFromRadii(0.5f, 1f),
				1e-6f);

			Assert.AreEqual(
				1f,
				CurveSceneHandleMath.SwingScaleFromRadii(0f, 5f),
				"A degenerate start radius yields 'unchanged'.");

			Assert.AreEqual(
				1e-3f,
				CurveSceneHandleMath.SwingScaleFromRadii(0.5f, 0f),
				1e-6f,
				"The scale clamps to a small positive minimum.");
		}

		#endregion
	}
}
