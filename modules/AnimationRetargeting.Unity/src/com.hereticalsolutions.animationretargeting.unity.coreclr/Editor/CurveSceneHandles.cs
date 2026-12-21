using System;
using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math.Unity;

using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The scene-view curve-editing handles (architecture doc §9.3 "Curve
	/// handles"), driven from <see cref="RetargetSceneOverlay"/> while the
	/// Curves tab's handle context is active
	/// (<see cref="WorkbenchCommands.IsCurveHandleContextActive"/>):
	/// </summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>Position channel: the selected bone's
	/// world-space trajectory over the working clip's time range (a
	/// polyline evaluated through the session's working-clip skeleton —
	/// NOT through the scene hierarchy, so the trajectory reflects the
	/// edited data), with a <see cref="Handles.FreeMoveHandle"/> marker
	/// per key. Dragging a marker translates the selected keys together
	/// (<see cref="WorkbenchCommands.CurveDragSelectedKeys"/> — the
	/// per-key single-translate loop); dragging an unselected marker
	/// selects it alone first.</description></item>
	/// <item><description>Box select: with the position channel active,
	/// an empty-space left-drag rect-selects key markers (shift = union),
	/// via <see cref="CurveSceneHandleMath"/> hit testing.</description></item>
	/// <item><description>Rotation channel: a
	/// <see cref="Handles.RadiusHandle"/> at the bone's world position;
	/// dragging scales the swing over the selected keys' time range (or
	/// the tab's swing range when empty) through
	/// <see cref="WorkbenchCommands.CurveScaleSwingAbsolute"/>
	/// (baseline-exact — no per-event compounding).</description></item>
	/// </list>
	/// All edits flow through the command bridge (one session undo
	/// snapshot per drag gesture) and refresh the preview only inside a
	/// preview session — the <see cref="PreviewSession"/> owns the
	/// non-destructive restore guarantee.
	/// </remarks>
	public static class CurveSceneHandles
	{
		private const int MAX_TRAJECTORY_SAMPLES = 128;

		private const int MAX_KEY_MARKERS = 512;

		private static readonly Color _trajectoryColor =
			new Color(1f, 0.85f, 0.2f, 1f);

		private static readonly Color _keyMarkerColor =
			new Color(1f, 1f, 1f, 1f);

		private static readonly Color _keyMarkerSelectedColor =
			new Color(1f, 0.55f, 0.1f, 1f);

		private static readonly Color _swingHandleColor =
			new Color(0.4f, 0.8f, 1f, 1f);

		private static readonly Color _rectFillColor =
			new Color(0.4f, 0.7f, 1f, 0.15f);

		private static readonly Color _rectEdgeColor =
			new Color(0.4f, 0.7f, 1f, 0.8f);

		// --- Rect-select drag state (one active drag at a time) ------- //

		private static bool _rectSelectActive;

		private static Vector2 _rectStart;

		private static Vector2 _rectCurrent;

		// --- Swing drag state ----------------------------------------- //

		private static float _swingStartRadius;

		// Scratch clip-pose evaluation (reused across samples of a pass).
		private static PoseState _evaluationPose;

		private static PoseAccumulator _evaluationSink;

		private static ClipSampler _evaluationSampler;

		/// <summary>
		/// The scene-GUI entry point; called by
		/// <see cref="RetargetSceneOverlay"/> every
		/// <see cref="SceneView.duringSceneGui"/> pass.
		/// </summary>
		public static void OnSceneGUI(
			WorkbenchCommands commands,
			SceneView view)
		{
			if (commands == null)
			{
				return;
			}

			Event current = Event.current;

			// Gesture housekeeping: a drag ends when its handle releases
			// the hot control.
			if (commands.CurveGestureActive && GUIUtility.hotControl == 0)
			{
				commands.EndCurveGesture();

				_swingStartRadius = 0f;
			}

			if (!commands.IsCurveHandleContextActive())
			{
				_rectSelectActive = false;

				return;
			}

			WorkbenchState state = commands.State;

			WorkbenchSession session = commands.Session;

			SkeletonModel skeleton = session.WorkingClipSkeleton;

			int boneIndex = skeleton.IndexOf(state.Curves.SelectedBoneId);

			if (boneIndex < 0)
			{
				return;
			}

			EnsureEvaluationScratch(skeleton);

			switch (state.Curves.Channel)
			{
				case ECurveChannelKind.Position:

					DrawPositionChannelHandles(
						commands,
						view,
						current,
						session.WorkingClip,
						skeleton,
						boneIndex);

					break;

				case ECurveChannelKind.Rotation:

					DrawSwingHandle(
						commands,
						current,
						session.WorkingClip,
						skeleton,
						boneIndex);

					break;

				// Scale channels have no spatial trajectory — no handles.
			}
		}

		#region Position channel: trajectory + key markers + rect select

		private static void DrawPositionChannelHandles(
			WorkbenchCommands commands,
			SceneView view,
			Event current,
			AnimationClipData clip,
			SkeletonModel skeleton,
			int boneIndex)
		{
			CurvesTabState tab = commands.State.Curves;

			int keyCount = Mathf.Min(tab.Keys.Count, MAX_KEY_MARKERS);

			// Evaluate the key world positions once per pass (the markers
			// draw and the rect-select hit test both consume them).
			var keyWorldPositions = new Vector3[keyCount];

			for (int k = 0; k < keyCount; k++)
			{
				keyWorldPositions[k] = EvaluateBoneWorldPosition(
					clip,
					skeleton,
					boneIndex,
					tab.Keys[k].Time)
					.ToUnity();
			}

			DrawTrajectoryPolyline(clip, skeleton, boneIndex);

			HandleRectSelect(
				commands,
				view,
				current,
				keyWorldPositions);

			DrawKeyMarkers(
				commands,
				current,
				keyWorldPositions,
				tab);
		}

		private static void DrawTrajectoryPolyline(
			AnimationClipData clip,
			SkeletonModel skeleton,
			int boneIndex)
		{
			float duration = clip.Duration;

			if (duration <= 0f)
			{
				return;
			}

			int sampleCount = Mathf.Min(
				Mathf.Max(8, (int)(duration * 30f)),
				MAX_TRAJECTORY_SAMPLES);

			var points = new Vector3[sampleCount + 1];

			for (int s = 0; s <= sampleCount; s++)
			{
				float time = duration * s / sampleCount;

				points[s] = EvaluateBoneWorldPosition(
					clip,
					skeleton,
					boneIndex,
					time)
					.ToUnity();
			}

			Color previousColor = Handles.color;

			Handles.color = _trajectoryColor;

			Handles.DrawAAPolyLine(3f, points);

			Handles.color = previousColor;
		}

		private static void DrawKeyMarkers(
			WorkbenchCommands commands,
			Event current,
			Vector3[] keyWorldPositions,
			CurvesTabState tab)
		{
			Color previousColor = Handles.color;

			for (int k = 0; k < keyWorldPositions.Length; k++)
			{
				bool selected =
					tab.SelectedKeyIndices.BinarySearch(k) >= 0;

				Handles.color = selected
					? _keyMarkerSelectedColor
					: _keyMarkerColor;

				Vector3 worldPosition = keyWorldPositions[k];

				float size =
					HandleUtility.GetHandleSize(worldPosition) * 0.05f;

				EditorGUI.BeginChangeCheck();

				Vector3 moved = Handles.FreeMoveHandle(
					worldPosition,
					Quaternion.identity,
					size,
					Vector3.zero,
					Handles.SphereHandleCap);

				if (!EditorGUI.EndChangeCheck())
				{
					continue;
				}

				if (!commands.CurveGestureActive)
				{
					commands.BeginCurveGesture();
				}

				// Dragging an unselected marker moves it alone (and makes
				// it the selection — standard curve-editor behaviour).
				if (!selected)
				{
					commands.CurveSetSelectedKeys(new[] { k }, false);
				}

				NVector3 delta = CurveSceneHandleMath
					.DragDelta(worldPosition, moved)
					.ToNumerics();

				commands.CurveDragSelectedKeys(delta);

				// The op mutated the clip mid-pass; the remaining markers
				// of this pass draw at their stale positions and the
				// repaint (issued by the bridge) re-evaluates.
			}

			Handles.color = previousColor;
		}

		private static void HandleRectSelect(
			WorkbenchCommands commands,
			SceneView view,
			Event current,
			Vector3[] keyWorldPositions)
		{
			int rectControlId = GUIUtility.GetControlID(
				"HereticalCurveRectSelect".GetHashCode(),
				FocusType.Passive);

			switch (current.GetTypeForControl(rectControlId))
			{
				case EventType.Layout:

					// Claim empty-space clicks for the rect select (nearer
					// controls — bone spheres, key markers — still win).
					HandleUtility.AddDefaultControl(rectControlId);

					break;

				case EventType.MouseDown:

					if (current.button == 0
						&& !current.alt
						&& GUIUtility.hotControl == 0
						&& HandleUtility.nearestControl == rectControlId)
					{
						GUIUtility.hotControl = rectControlId;

						_rectSelectActive = true;
						_rectStart = current.mousePosition;
						_rectCurrent = current.mousePosition;

						current.Use();
					}

					break;

				case EventType.MouseDrag:

					if (_rectSelectActive
						&& GUIUtility.hotControl == rectControlId)
					{
						_rectCurrent = current.mousePosition;

						current.Use();

						view.Repaint();
					}

					break;

				case EventType.MouseUp:

					if (_rectSelectActive
						&& GUIUtility.hotControl == rectControlId)
					{
						_rectSelectActive = false;

						GUIUtility.hotControl = 0;

						Rect rect = CurveSceneHandleMath.NormalizedRect(
							_rectStart,
							_rectCurrent);

						var guiPoints =
							new Vector2[keyWorldPositions.Length];

						for (int k = 0; k < keyWorldPositions.Length; k++)
						{
							guiPoints[k] = HandleUtility.WorldToGUIPoint(
								keyWorldPositions[k]);
						}

						List<int> hit =
							CurveSceneHandleMath.RectSelectIndices(
								rect,
								guiPoints);

						commands.CurveSetSelectedKeys(hit, current.shift);

						current.Use();
					}

					break;

				case EventType.Repaint:

					if (_rectSelectActive)
					{
						Rect rect = CurveSceneHandleMath.NormalizedRect(
							_rectStart,
							_rectCurrent);

						Handles.BeginGUI();

						EditorGUI.DrawRect(rect, _rectFillColor);

						// 1px edge outline.
						EditorGUI.DrawRect(
							new Rect(rect.xMin, rect.yMin, rect.width, 1f),
							_rectEdgeColor);
						EditorGUI.DrawRect(
							new Rect(rect.xMin, rect.yMax - 1f, rect.width, 1f),
							_rectEdgeColor);
						EditorGUI.DrawRect(
							new Rect(rect.xMin, rect.yMin, 1f, rect.height),
							_rectEdgeColor);
						EditorGUI.DrawRect(
							new Rect(rect.xMax - 1f, rect.yMin, 1f, rect.height),
							_rectEdgeColor);

						Handles.EndGUI();
					}

					break;
			}
		}

		#endregion

		#region Rotation channel: swing arc handle

		private static void DrawSwingHandle(
			WorkbenchCommands commands,
			Event current,
			AnimationClipData clip,
			SkeletonModel skeleton,
			int boneIndex)
		{
			CurvesTabState tab = commands.State.Curves;

			Vector3 boneWorldPosition = EvaluateBoneWorldPosition(
				clip,
				skeleton,
				boneIndex,
				commands.State.CurrentTime)
				.ToUnity();

			float radius =
				HandleUtility.GetHandleSize(boneWorldPosition) * 0.5f;

			Color previousColor = Handles.color;

			Handles.color = _swingHandleColor;

			EditorGUI.BeginChangeCheck();

			float newRadius = Handles.RadiusHandle(
				Quaternion.identity,
				boneWorldPosition,
				radius,
				true);

			if (EditorGUI.EndChangeCheck())
			{
				if (!commands.CurveGestureActive)
				{
					commands.BeginCurveGesture();

					// The baseline radius of THIS drag (the passed radius
					// is view-dependent; the scale maps relative to it).
					_swingStartRadius = radius;
				}

				float scale = CurveSceneHandleMath.SwingScaleFromRadii(
					_swingStartRadius,
					newRadius);

				// The selected keys' time range when a key selection
				// exists, else the tab's swing range fields.
				float t0;
				float t1;

				if (!CurvesTabBookkeeping.TryGetSelectedTimeRange(
						tab,
						out t0,
						out t1))
				{
					t0 = tab.SwingT0;
					t1 = tab.SwingT1;
				}

				commands.CurveScaleSwingAbsolute(scale, t0, t1);
			}

			Handles.color = previousColor;
		}

		#endregion

		#region Clip-pose evaluation

		private static void EnsureEvaluationScratch(SkeletonModel skeleton)
		{
			if (_evaluationPose == null
				|| _evaluationPose.Skeleton != skeleton)
			{
				_evaluationPose = new PoseState(skeleton);
			}

			if (_evaluationSink == null)
			{
				_evaluationSink = new PoseAccumulator();
			}

			if (_evaluationSampler == null)
			{
				_evaluationSampler = new ClipSampler();
			}
		}

		/// <summary>
		/// Evaluates <paramref name="clip"/> at <paramref name="time"/>
		/// into the scratch pose (rest + channel overwrites) and returns
		/// the bone's FK world position. This is the same clip→pose→FK
		/// path <c>TrajectoryEditOps</c> uses internally, applied to the
		/// session's working-clip skeleton.
		/// </summary>
		private static NVector3 EvaluateBoneWorldPosition(
			AnimationClipData clip,
			SkeletonModel skeleton,
			int boneIndex,
			float time)
		{
			_evaluationPose.CaptureRestFrom(skeleton);

			_evaluationSink.Clear();

			_evaluationSampler.Sample(clip, time, _evaluationSink);

			BoneDefinition[] bones = skeleton.Bones;

			for (int b = 0; b < bones.Length; b++)
			{
				BonePose bonePose = _evaluationPose.Local[b];

				if (_evaluationSink.Positions.TryGetValue(
						bones[b].Id,
						out NVector3 position))
				{
					bonePose.LocalPosition = position;
				}

				if (_evaluationSink.Rotations.TryGetValue(
						bones[b].Id,
						out System.Numerics.Quaternion rotation))
				{
					bonePose.LocalRotation = rotation;
				}

				if (_evaluationSink.Scales.TryGetValue(
						bones[b].Id,
						out NVector3 scale))
				{
					bonePose.LocalScale = scale;
				}

				_evaluationPose.SetLocal(b, bonePose);
			}

			_evaluationPose.EvaluateWorld();

			return _evaluationPose.WorldPositions[boneIndex];
		}

		#endregion
	}
}
