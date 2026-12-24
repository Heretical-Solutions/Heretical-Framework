#pragma warning disable CS0619 // EntityId implicit conversions are obsolete in Unity 7
using System;
using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Mapping;

using UObject = UnityEngine.Object;
using NVector4 = System.Numerics.Vector4;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The SceneView overlay (architecture doc §9.3): all 3D manipulation
	/// is plain Unity Handles on <see cref="SceneView.duringSceneGui"/>,
	/// active while the workbench window exists, reading the mirrored
	/// <see cref="WorkbenchState"/> and emitting the same
	/// <see cref="IWorkbenchCommands"/> intents the ImGui panels use.
	/// </summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>Skeleton drawing: bones as lines + joint
	/// spheres (<see cref="RetargetSkeletonComponent.WalkBones"/>-style
	/// traversal), target bones colored by mapping confidence (mirroring
	/// <see cref="ConfidenceColors"/>), the source rig drawn
	/// semi-transparent as the ghost when enabled.</description></item>
	/// <item><description>Bone picking:
	/// <see cref="HandleUtility.nearestControl"/> click-select with the
	/// toolbox semantics — plain = single, ctrl = subtree, shift = toggle,
	/// ctrl+shift = select all.</description></item>
	/// <item><description>Preview pose handles:
	/// <see cref="Handles.PositionHandle"/>/<see cref="Handles.RotationHandle"/>
	/// on the selected target bone while a preview session runs; the drag
	/// poses the rig directly (no Undo — the <see cref="PreviewSession"/>
	/// restores everything when the preview ends).</description></item>
	/// <item><description>Locator handles: move/rotate
	/// <see cref="LocatorComponent"/>s, written back to their offset
	/// fields (bone-attached) or transform (static/dynamic) with
	/// Undo.</description></item>
	/// <item><description>Timeline scrubber: a bottom-of-scene strip
	/// (play/pause + slider over [0, duration]) driving the active
	/// track's time → sample → FK retarget → preview pose.</description></item>
	/// <item><description>Curve handles (<see cref="CurveSceneHandles"/>):
	/// while the Curves tab's context is active, the selected bone's
	/// working-clip trajectory with draggable key markers, box select,
	/// and a swing-scale radius handle — all driving the session's
	/// working clip through the same command bridge.</description></item>
	/// </list>
	/// </remarks>
	[InitializeOnLoad]
	public static class RetargetSceneOverlay
	{
		private static readonly Color _ghostColor =
			new Color(1f, 1f, 1f, 0.30f);

		private static readonly Color _unmappedColor =
			new Color(0.60f, 0.60f, 0.60f, 1f);

		private static readonly Color _roleDeformingColor = Color.green;

		private static readonly Color _roleLocatorColor = Color.cyan;

		private static WorkbenchCommands _commands;

		/// <summary>
		/// Pick-map from handle control id to (skeleton, bone), rebuilt
		/// every pass; consulted on mouse-down via
		/// <see cref="HandleUtility.nearestControl"/>.
		/// </summary>
		private static readonly Dictionary<int, BonePick> _pickMap =
			new Dictionary<int, BonePick>();

		/// <summary>
		/// Cached target-bone-id → confidence reverse map of the session's
		/// active profile; rebuilt when
		/// <see cref="WorkbenchSession.ProfileVersion"/> changes.
		/// </summary>
		private static readonly Dictionary<string, EMappingConfidence>
			_confidenceByTargetBone =
				new Dictionary<string, EMappingConfidence>();

		private static int _confidenceMapVersion = -1;

		static RetargetSceneOverlay()
		{
			SceneView.duringSceneGui += OnSceneGUI;
		}

		/// <summary>
		/// Binds the window's bridge (called from the window's OnEnable).
		/// </summary>
		public static void Bind(WorkbenchCommands commands)
		{
			_commands = commands;

			_confidenceMapVersion = -1;
		}

		/// <summary>
		/// Unbinds the bridge (called from the window's OnDisable; ignored
		/// when a different bridge is bound).
		/// </summary>
		public static void Unbind(WorkbenchCommands commands)
		{
			if (_commands == commands)
			{
				_commands = null;
			}
		}

		private static void OnSceneGUI(SceneView view)
		{
			if (_commands == null
				|| EditorApplication.isPlaying)
			{
				return;
			}

			WorkbenchState state = _commands.State;

			Event current = Event.current;

			Color previousColor = Handles.color;

			_pickMap.Clear();

			DrawSkeletons(state, current);

			HandleBonePicking(state, current);

			DrawSelectedBoneHandles(state);

			DrawLocatorHandles();

			CurveSceneHandles.OnSceneGUI(_commands, view);

			DrawTimelineStrip(view, state);

			Handles.color = previousColor;
		}

		#region Skeleton drawing

		private static void DrawSkeletons(
			WorkbenchState state,
			Event current)
		{
			for (int i = 0; i < state.Skeletons.Count; i++)
			{
				SkeletonEntryState entry = state.Skeletons[i];

				if (!entry.Enabled)
				{
					continue;
				}

				RetargetSkeletonComponent component =
					_commands.ResolveByInstanceId<RetargetSkeletonComponent>(entry.InstanceId);

				if (component == null)
				{
					continue;
				}

				bool isTarget = i == state.TargetSkeletonIndex;

				bool isSource = i == state.SourceSkeletonIndex;

				if (isSource && !isTarget && !state.ShowGhostSource)
				{
					continue;
				}

				HashSet<Transform> skinnedBones = isTarget
					? CollectSkinnedBones(component.RootTransform)
					: null;

				DrawSkeleton(
					component,
					isTarget,
					current,
					skinnedBones);
			}
		}

		private static void DrawSkeleton(
			RetargetSkeletonComponent component,
			bool isTarget,
			Event current,
			HashSet<Transform> skinnedBones)
		{
			Transform root = component.RootTransform;

			Walk(
				component,
				root,
				root.name,
				isTarget,
				current,
				skinnedBones);
		}

		private static void Walk(
			RetargetSkeletonComponent component,
			Transform bone,
			string boneId,
			bool isTarget,
			Event current,
			HashSet<Transform> skinnedBones)
		{
			Color color = isTarget
				? TargetBoneColor(boneId, bone, skinnedBones)
				: _ghostColor;

			Handles.color = color;

			int controlId = GUIUtility.GetControlID(
				"HereticalRetargetBone".GetHashCode(),
				FocusType.Passive);

			_pickMap[controlId] = new BonePick(
				_commands.RegisterEntityId(component.GetEntityId()),
				boneId);

			float handleSize =
				HandleUtility.GetHandleSize(bone.position) * 0.075f;

			// Registers the control's picking distance on Layout and draws
			// the joint on Repaint.
			Handles.SphereHandleCap(
				controlId,
				bone.position,
				Quaternion.identity,
				handleSize,
				current.type);

			for (int i = 0; i < bone.childCount; i++)
			{
				Transform child = bone.GetChild(i);

				string childId = bone == component.RootTransform
					? child.name
					: boneId + "/" + child.name;

				Handles.DrawLine(bone.position, child.position);

				Walk(
					component,
					child,
					childId,
					isTarget,
					current,
					skinnedBones);
			}
		}

		private static Color TargetBoneColor(
			string boneId,
			Transform bone,
			HashSet<Transform> skinnedBones)
		{
			EnsureConfidenceMap();

			if (_confidenceByTargetBone.Count > 0)
			{
				if (_confidenceByTargetBone.TryGetValue(
						boneId,
						out EMappingConfidence confidence))
				{
					return ToUnityColor(ConfidenceColors.ToColor(confidence));
				}

				return _unmappedColor;
			}

			// No profile: the component gizmo's role colors.
			return skinnedBones != null && skinnedBones.Contains(bone)
				? _roleDeformingColor
				: _roleLocatorColor;
		}

		private static void EnsureConfidenceMap()
		{
			WorkbenchSession session = _commands.Session;

			if (_confidenceMapVersion == session.ProfileVersion)
			{
				return;
			}

			_confidenceMapVersion = session.ProfileVersion;

			_confidenceByTargetBone.Clear();

			BoneMappingProfile profile = session.ActiveProfile;

			if (profile?.Entries == null)
			{
				return;
			}

			foreach (BoneMappingEntry entry in profile.Entries)
			{
				if (entry.TargetBoneId != null)
				{
					_confidenceByTargetBone[entry.TargetBoneId] =
						entry.Confidence;
				}
			}
		}

		private static Color ToUnityColor(NVector4 value)
		{
			return new Color(value.X, value.Y, value.Z, value.W);
		}

		private static HashSet<Transform> CollectSkinnedBones(Transform root)
		{
			var result = new HashSet<Transform>();

			foreach (SkinnedMeshRenderer renderer in
				root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				Transform[] bones = renderer.bones;

				if (bones == null)
				{
					continue;
				}

				foreach (Transform bone in bones)
				{
					if (bone != null)
					{
						result.Add(bone);
					}
				}
			}

			return result;
		}

		#endregion

		#region Bone picking

		private static void HandleBonePicking(
			WorkbenchState state,
			Event current)
		{
			if (current.type != EventType.MouseDown
				|| current.button != 0
				|| current.alt)
			{
				return;
			}

			int controlId = HandleUtility.nearestControl;

			if (!_pickMap.TryGetValue(controlId, out BonePick pick))
			{
				return;
			}

			EBonePickMode mode =
				current.control && current.shift
					? EBonePickMode.SelectAll
					: current.control
						? EBonePickMode.Subtree
						: current.shift
							? EBonePickMode.Toggle
							: EBonePickMode.Single;

			_commands.SelectBone(
				pick.SkeletonInstanceId,
				pick.BoneId,
				mode);

			current.Use();
		}

		#endregion

		#region Preview pose handles

		private static void DrawSelectedBoneHandles(WorkbenchState state)
		{
			if (!state.PreviewActive
				|| state.SelectedBoneId == null
				|| state.TargetSkeletonIndex < 0)
			{
				return;
			}

			// While the curve-editing context is active (Curves tab +
			// working clip + curve bone), the curve key handles own the
			// manipulation surface — the preview bone handles would
			// conflict with them.
			if (_commands.IsCurveHandleContextActive())
			{
				return;
			}

			SkeletonEntryState entry =
				state.Skeletons[state.TargetSkeletonIndex];

			RetargetSkeletonComponent component =
				_commands.ResolveByInstanceId<RetargetSkeletonComponent>(entry.InstanceId);

			if (component == null)
			{
				return;
			}

			Transform bone;

			try
			{
				bone = component.ResolveBoneTransform(state.SelectedBoneId);
			}
			catch (Exception)
			{
				return; // The id no longer resolves (hierarchy changed).
			}

			EditorGUI.BeginChangeCheck();

			Vector3 position = Handles.PositionHandle(
				bone.position,
				bone.rotation);

			Quaternion rotation = Handles.RotationHandle(
				bone.rotation,
				bone.position);

			if (!EditorGUI.EndChangeCheck())
			{
				return;
			}

			// Preview poses are NOT Undo-recorded: the PreviewSession owns
			// the restore guarantee, and an undo step per drag would fight
			// it.
			Transform parent = bone.parent;

			if (parent != null)
			{
				bone.localPosition = parent.InverseTransformPoint(position);

				bone.localRotation =
					Quaternion.Inverse(parent.rotation) * rotation;
			}
			else
			{
				bone.position = position;
				bone.rotation = rotation;
			}
		}

		#endregion

		#region Locator handles

		private static void DrawLocatorHandles()
		{
			foreach (LocatorComponent locator in UObject
				.FindObjectsByType<LocatorComponent>(
					FindObjectsSortMode.None))
			{
				Vector3 position;

				Quaternion rotation;

				Transform host = locator.HostBone;

				if (host != null)
				{
					// Rigid offset composition (mirrors the component's
					// gizmo; offsets ignore bone scale per the
					// LocatorDefinition contract).
					position = host.position
						+ host.rotation * locator.LocalOffset;

					rotation = host.rotation * locator.LocalRotationOffset;
				}
				else
				{
					position = locator.transform.position;
					rotation = locator.transform.rotation;
				}

				EditorGUI.BeginChangeCheck();

				Vector3 newPosition = Handles.PositionHandle(
					position,
					rotation);

				Quaternion newRotation = Handles.RotationHandle(
					rotation,
					newPosition);

				if (!EditorGUI.EndChangeCheck())
				{
					continue;
				}

				if (host != null)
				{
					Undo.RecordObject(locator, "Move Locator");

					locator.LocalOffset =
						Quaternion.Inverse(host.rotation)
							* (newPosition - host.position);

					locator.LocalRotationOffset =
						Quaternion.Inverse(host.rotation) * newRotation;

					EditorUtility.SetDirty(locator);
				}
				else
				{
					Undo.RecordObject(
						locator.transform,
						"Move Locator");

					locator.transform.position = newPosition;
					locator.transform.rotation = newRotation;

					EditorUtility.SetDirty(locator);
				}
			}
		}

		#endregion

		#region Timeline strip

		private static void DrawTimelineStrip(
			SceneView view,
			WorkbenchState state)
		{
			if (state.ActiveTrackIndex < 0
				|| state.ActiveTrackIndex >= state.Tracks.Count)
			{
				return;
			}

			TrackEntryState track = state.Tracks[state.ActiveTrackIndex];

			float width = view.position.width;

			float height = view.position.height;

			Handles.BeginGUI();

			var stripRect = new Rect(8f, height - 46f, width - 16f, 36f);

			GUI.Box(stripRect, GUIContent.none);

			GUILayout.BeginArea(
				new Rect(
					stripRect.x + 6f,
					stripRect.y + 6f,
					stripRect.width - 12f,
					stripRect.height - 10f));

			GUILayout.BeginHorizontal();

			if (GUILayout.Button(
					track.Playing ? "Pause" : "Play",
					GUILayout.Width(52f)))
			{
				_commands.PlayPause(state.ActiveTrackIndex);
			}

			bool wasEnabled = GUI.enabled;

			GUI.enabled = track.Duration > 0f;

			float newTime = GUILayout.HorizontalSlider(
				track.Time,
				0f,
				track.Duration);

			GUI.enabled = wasEnabled;

			GUILayout.Label(
				$"{track.Time:0.00} / {track.Duration:0.00}s",
				GUILayout.Width(110f));

			GUILayout.EndHorizontal();

			GUILayout.EndArea();

			Handles.EndGUI();

			if (Mathf.Abs(newTime - track.Time) > 1e-6f)
			{
				_commands.SetTrackTime(state.ActiveTrackIndex, newTime);
			}
		}

		#endregion

		private struct BonePick
		{
			public readonly int SkeletonInstanceId;

			public readonly string BoneId;

			public BonePick(int skeletonInstanceId, string boneId)
			{
				SkeletonInstanceId = skeletonInstanceId;
				BoneId = boneId;
			}
		}
	}
}
