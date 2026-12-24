#pragma warning disable CS0619 // EntityId implicit conversions are obsolete in Unity 7
using System;
using System.Collections.Generic;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Animation.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using UnityEditor;

using UnityEngine;

using UObject = UnityEngine.Object;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The editor command bridge (architecture doc §9.2 (b)): implements
	/// <see cref="IWorkbenchCommands"/> — every workbench intent lands here,
	/// is applied to the scene/session, and is mirrored back into
	/// <see cref="WorkbenchState"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Undo integration covers every intent that mutates Unity objects:
	/// component add/remove (<see cref="Undo.AddComponent"/> /
	/// <see cref="Undo.DestroyObjectImmediate"/>), enable toggles and clip
	/// assignments (<see cref="Undo.RecordObject"/> +
	/// <see cref="EditorUtility.SetDirty"/>). Session-scoped data (mapping
	/// profile, pass configuration, bone selection) is not Undo-tracked —
	/// the persistent, Undo-integrated workbench asset is a later-stage
	/// item (the checklist's "Undo integration for all edits").
	/// Working-clip curve edits (the Curves region) are likewise
	/// session-scoped POCO mutations; they are covered by the session's
	/// snapshot undo/redo stacks (<see cref="CurveUndoEdit"/> /
	/// <see cref="CurveRedoEdit"/>) instead of Unity Undo.
	/// </para>
	/// <para>
	/// Scene state is sacred: the preview path snapshots via
	/// <see cref="PreviewSession"/> before posing anything, and bake
	/// sampling runs through <see cref="TrackSamplerAdapter"/>'s
	/// no-residual-guarantee samplers. Baking while a preview is active
	/// ends the preview first (models must capture the rest pose, not a
	/// preview pose).
	/// </para>
	/// </remarks>
	public sealed class WorkbenchCommands : IWorkbenchCommands
	{
		private readonly WorkbenchState _state;
		/// <summary>Maps engine-independent int bridge handles to Unity EntityId values.</summary>
		private readonly Dictionary<int, EntityId> _entityIdMap = new();
		private int _nextBridgeId = 1;

		private readonly WorkbenchSession _session;

		private readonly PreviewSession _previewSession =
			new PreviewSession();

		public WorkbenchCommands(
			WorkbenchState state,
			WorkbenchSession session)
		{
			_state = state ?? throw new ArgumentNullException(nameof(state));

			_session = session ?? throw new ArgumentNullException(nameof(session));
		}

		/// <summary>The mirrored workbench state.</summary>
		public WorkbenchState State
		{
			get => _state;
		}

		/// <summary>The editor-side session data.</summary>
		public WorkbenchSession Session
		{
			get => _session;
		}

		#region Scene synchronization

		/// <summary>
		/// Rebuilds the state's skeleton/track entries from the scene,
		/// preserving the source/target designations, the active track, and
		/// per-track playback state across the rebuild (matched by instance
		/// id).
		/// </summary>
		public void SyncFromScene()
		{
			int previousSourceId = _state.SourceSkeletonIndex >= 0
				? _state.Skeletons[_state.SourceSkeletonIndex].InstanceId
				: 0;

			int previousTargetId = _state.TargetSkeletonIndex >= 0
				? _state.Skeletons[_state.TargetSkeletonIndex].InstanceId
				: 0;

			int previousActiveTrackId = _state.ActiveTrackIndex >= 0
				? _state.Tracks[_state.ActiveTrackIndex].InstanceId
				: 0;

			var trackPlayback =
				new Dictionary<int, (float Time, bool Playing)>();

			foreach (TrackEntryState entry in _state.Tracks)
			{
				trackPlayback[entry.InstanceId] = (entry.Time, entry.Playing);
			}

			_state.Skeletons.Clear();
			_state.Tracks.Clear();
			_state.SourceSkeletonIndex = -1;
			_state.TargetSkeletonIndex = -1;
			_state.ActiveTrackIndex = -1;

			foreach (RetargetSkeletonComponent component in UObject
				.FindObjectsByType<RetargetSkeletonComponent>(
					FindObjectsSortMode.InstanceID))
			{
				int index = _state.AddSkeletonEntry(
					new SkeletonEntryState
					{
						InstanceId = RegisterEntityId(component.GetEntityId()),
						DisplayName = component.gameObject.name,
						Enabled = component.enabled
					});

				if (RegisterEntityId(component.GetEntityId()) == previousSourceId)
				{
					_state.SourceSkeletonIndex = index;
				}

				if (RegisterEntityId(component.GetEntityId()) == previousTargetId)
				{
					_state.TargetSkeletonIndex = index;
				}
			}

			foreach (RetargetTrackComponent track in UObject
				.FindObjectsByType<RetargetTrackComponent>(
					FindObjectsSortMode.InstanceID))
			{
				RetargetSkeletonComponent skeleton =
					track.GetComponent<RetargetSkeletonComponent>();

				AnimationClip clip = track.Clip;

				var entry = new TrackEntryState
				{
					InstanceId = RegisterEntityId(track.GetEntityId()),
					SkeletonInstanceId = skeleton != null
						? RegisterEntityId(skeleton.GetEntityId())
						: 0,
					DisplayName = track.gameObject.name,
					ClipName = clip != null ? clip.name : "<none>",
					Duration = clip != null ? clip.length : 0f
				};

				if (trackPlayback.TryGetValue(
						RegisterEntityId(track.GetEntityId()),
						out (float Time, bool Playing) playback))
				{
					entry.Time = playback.Time;
					entry.Playing = playback.Playing;
				}

				int index = _state.AddTrackEntry(entry);

				if (RegisterEntityId(track.GetEntityId()) == previousActiveTrackId)
				{
					_state.ActiveTrackIndex = index;
				}
			}

			RefreshPassEntries();
		}

		/// <summary>
		/// Rebuilds the state's pass entries from the session's pass list
		/// (same order).
		/// </summary>
		public void RefreshPassEntries()
		{
			_state.Passes.Clear();

			foreach (IPass pass in _session.Passes)
			{
				_state.Passes.Add(
					new PassEntryState
					{
						Name = pass.Name,
						Order = pass.Order,
						Enabled = pass.Enabled
					});
			}
		}

		#endregion

		#region Skeletons

		/// <inheritdoc/>
		public void AddSkeleton()
		{
			GameObject selected = Selection.activeGameObject;

			if (selected != null
				&& selected.GetComponent<RetargetSkeletonComponent>() == null)
			{
				Undo.AddComponent<RetargetSkeletonComponent>(selected);

				_state.StatusMessage =
					$"Added skeleton on '{selected.name}'.";
			}
			else
			{
				var created = new GameObject("Retarget Skeleton");

				Undo.RegisterCreatedObjectUndo(created, "Create Retarget Skeleton");

				Undo.AddComponent<RetargetSkeletonComponent>(created);

				_state.StatusMessage =
					$"Created rig GameObject '{created.name}'.";
			}

			SyncFromScene();
		}

		/// <inheritdoc/>
		public void RemoveSkeleton(int skeletonIndex)
		{
			RetargetSkeletonComponent component =
				ResolveSkeleton(skeletonIndex);

			if (component == null)
			{
				_state.StatusMessage = "Skeleton no longer exists.";

				SyncFromScene();

				return;
			}

			Undo.DestroyObjectImmediate(component);

			_state.StatusMessage = "Skeleton removed.";

			SyncFromScene();
		}

		/// <inheritdoc/>
		public void SetSkeletonEnabled(int skeletonIndex, bool enabled)
		{
			RetargetSkeletonComponent component =
				ResolveSkeleton(skeletonIndex);

			if (component == null)
			{
				return;
			}

			Undo.RecordObject(component, "Toggle Retarget Skeleton");

			component.enabled = enabled;

			EditorUtility.SetDirty(component);

			_state.Skeletons[skeletonIndex].Enabled = enabled;
		}

		/// <inheritdoc/>
		public void SetSourceSkeleton(int skeletonIndex)
		{
			if (skeletonIndex < 0 || skeletonIndex >= _state.Skeletons.Count)
			{
				return;
			}

			_state.SourceSkeletonIndex = skeletonIndex;

			_state.StatusMessage =
				$"Source: {_state.Skeletons[skeletonIndex].DisplayName}.";
		}

		/// <inheritdoc/>
		public void SetTargetSkeleton(int skeletonIndex)
		{
			if (skeletonIndex < 0 || skeletonIndex >= _state.Skeletons.Count)
			{
				return;
			}

			_state.TargetSkeletonIndex = skeletonIndex;

			_state.StatusMessage =
				$"Target: {_state.Skeletons[skeletonIndex].DisplayName}.";
		}

		/// <inheritdoc/>
		public void RebuildSkeletonModel(int skeletonIndex)
		{
			RetargetSkeletonComponent component =
				ResolveSkeleton(skeletonIndex);

			if (component == null)
			{
				return;
			}

			SkeletonModel model = component.BuildModel();

			_state.StatusMessage =
				$"Rebuilt '{_state.Skeletons[skeletonIndex].DisplayName}': " +
				$"{model.BoneCount} bones (rest captured from the current pose).";
		}

		#endregion

		#region Bones

		/// <inheritdoc/>
		public void SelectBone(
			int skeletonInstanceId,
			string boneId,
			EBonePickMode mode)
		{
			RetargetSkeletonComponent component =
				ResolveByInstanceId<RetargetSkeletonComponent>(
					skeletonInstanceId);

			if (component == null || string.IsNullOrEmpty(boneId))
			{
				return;
			}

			SkeletonModel model = component.Model ?? component.BuildModel();

			if (model.IndexOf(boneId) < 0)
			{
				return;
			}

			switch (mode)
			{
				case EBonePickMode.Subtree:
				{
					int boneIndex = model.IndexOf(boneId);

					AddToSelection(boneId);

					foreach (int descendant in model.Descendants(boneIndex))
					{
						AddToSelection(model.Bones[descendant].Id);
					}

					break;
				}

				case EBonePickMode.Toggle:
				{
					if (_state.SelectedBoneIds.Contains(boneId))
					{
						_state.SelectedBoneIds.Remove(boneId);
					}
					else
					{
						AddToSelection(boneId);
					}

					break;
				}

				case EBonePickMode.SelectAll:
				{
					foreach (BoneDefinition bone in model.Bones)
					{
						AddToSelection(bone.Id);
					}

					break;
				}

				default: // Single
				{
					_state.SelectedBoneIds.Clear();
					_state.SelectedBoneIds.Add(boneId);

					break;
				}
			}

			_state.SelectedBoneId = _state.SelectedBoneIds.Count > 0
				? boneId
				: null;

			// Mirror a plain single-bone pick into the Curves tab's bone
			// selection when it resolves on the working clip's skeleton
			// (architecture doc §9.2 tab 5: "selection mirrored to scene
			// handles" — the scene curve handles follow this selection).
			if (mode == EBonePickMode.Single
				&& _session.WorkingClipSkeleton != null
				&& _session.WorkingClipSkeleton.IndexOf(boneId) >= 0)
			{
				CurvesTabBookkeeping.SelectBone(_state.Curves, boneId);

				RefreshCurveTabState(resetOpRanges: true);
			}

			if (mode == EBonePickMode.Single)
			{
				try
				{
					Selection.activeGameObject =
						component.ResolveBoneTransform(boneId).gameObject;
				}
				catch (InvalidOperationException)
				{
					// The bone id no longer resolves (hierarchy changed);
					// the selection state still updated.
				}
			}
		}

		private void AddToSelection(string boneId)
		{
			if (!_state.SelectedBoneIds.Contains(boneId))
			{
				_state.SelectedBoneIds.Add(boneId);
			}
		}

		#endregion

		#region Tracks

		/// <inheritdoc/>
		public void AddTrack()
		{
			RetargetSkeletonComponent source =
				ResolveSkeleton(_state.SourceSkeletonIndex);

			if (source == null)
			{
				_state.StatusMessage =
					"Designate a source skeleton first.";

				return;
			}

			Undo.AddComponent<RetargetTrackComponent>(source.gameObject);

			_state.StatusMessage =
				$"Added track on '{source.gameObject.name}'.";

			SyncFromScene();
		}

		/// <inheritdoc/>
		public void RemoveTrack(int trackIndex)
		{
			RetargetTrackComponent track = ResolveTrack(trackIndex);

			if (track == null)
			{
				_state.StatusMessage = "Track no longer exists.";

				SyncFromScene();

				return;
			}

			Undo.DestroyObjectImmediate(track);

			_state.StatusMessage = "Track removed.";

			SyncFromScene();
		}

		/// <inheritdoc/>
		public void SetActiveTrack(int trackIndex)
		{
			if (trackIndex < 0 || trackIndex >= _state.Tracks.Count)
			{
				return;
			}

			_state.ActiveTrackIndex = trackIndex;

			_state.CurrentTime = _state.Tracks[trackIndex].Time;
		}

		/// <inheritdoc/>
		public void PickTrackClip(int trackIndex)
		{
			RetargetTrackComponent track = ResolveTrack(trackIndex);

			if (track == null)
			{
				return;
			}

			string path = EditorUtility.OpenFilePanelWithFilters(
				"Select Animation Clip",
				"Assets",
				new[] { "Animation Clips", "anim", "All Files", "*" });

			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			string projectRelative = FileUtil.GetProjectRelativePath(path);

			AnimationClip clip =
				AssetDatabase.LoadAssetAtPath<AnimationClip>(projectRelative);

			if (clip == null)
			{
				_state.StatusMessage =
					$"'{projectRelative}' is not an AnimationClip asset.";

				return;
			}

			Undo.RecordObject(track, "Assign Track Clip");

			track.Clip = clip;

			EditorUtility.SetDirty(track);

			_state.StatusMessage = $"Clip: {clip.name}.";

			SyncFromScene();
		}

		/// <inheritdoc/>
		public void SetTrackTime(int trackIndex, float time)
		{
			if (!_state.SetTrackTimeClamped(trackIndex, time))
			{
				return;
			}

			if (_state.PreviewActive
				&& trackIndex == _state.ActiveTrackIndex)
			{
				ApplyScrubPose(_state.Tracks[trackIndex]);
			}
		}

		/// <inheritdoc/>
		public void PlayPause(int trackIndex)
		{
			if (trackIndex < 0 || trackIndex >= _state.Tracks.Count)
			{
				return;
			}

			// Playing a track makes it the active one: the scrubber strip,
			// CurrentTime, and pose application all key off
			// ActiveTrackIndex — without this, pressing Play on a
			// non-active track advanced time invisibly with zero feedback.
			SetActiveTrack(trackIndex);

			_state.Tracks[trackIndex].Playing =
				!_state.Tracks[trackIndex].Playing;

			if (_state.Tracks[trackIndex].Playing)
			{
				// "Play" means "show me": begin the (non-destructive,
				// snapshot/restore) preview automatically when a mapping
				// profile exists. Without one, playback still advances
				// the scrubber, but nothing can pose — say so instead of
				// failing silently.
				if (_session.ActiveProfile == null)
				{
					_state.StatusMessage =
						"Run Auto-map on the Mapping tab before previewing.";
				}
				else if (!_state.PreviewActive)
				{
					BeginPreview();
				}
			}
		}

		/// <summary>
		/// Advances every playing track by <paramref name="deltaTime"/>
		/// (looping at the clip duration) and applies the scrub pose for
		/// the active track while a preview session runs. Called by the
		/// window's per-repaint tick.
		/// </summary>
		public void TickPlayback(float deltaTime)
		{
			for (int i = 0; i < _state.Tracks.Count; i++)
			{
				TrackEntryState entry = _state.Tracks[i];

				if (!entry.Playing)
				{
					continue;
				}

				float time = entry.Time + deltaTime;

				if (entry.Duration > 0f && time > entry.Duration)
				{
					time -= entry.Duration;
				}

				_state.SetTrackTimeClamped(i, time);

				if (_state.PreviewActive
					&& i == _state.ActiveTrackIndex)
				{
					ApplyScrubPose(entry);
				}
			}
		}

		#endregion

		#region Mapping

		/// <inheritdoc/>
		public void AutoMap()
		{
			RetargetSkeletonComponent source =
				ResolveSkeleton(_state.SourceSkeletonIndex);

			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			if (source == null || target == null)
			{
				_state.StatusMessage =
					"Designate a source and a target skeleton first.";

				return;
			}

			SkeletonModel sourceModel = source.BuildModel();

			SkeletonModel targetModel = target.BuildModel();

			_session.ActiveProfile = _session.Mapper.AutoMap(
				sourceModel,
				targetModel);

			_session.ProfileVersion++;

			_session.LastValidationReport = _session.Mapper.Validate(
				sourceModel,
				targetModel,
				_session.ActiveProfile);

			MirrorProfileIntoState();

			ValidationSummary.Build(
				_session.LastValidationReport,
				_state.Validation);

			_state.StatusMessage =
				$"Auto-mapped: {_session.LastValidationReport.Coverage:0.0}% " +
				"coverage.";
		}

		/// <inheritdoc/>
		public void SetMappingTarget(int rowIndex, string targetBoneId)
		{
			BoneMappingProfile profile = _session.ActiveProfile;

			if (profile == null
				|| rowIndex < 0
				|| rowIndex >= profile.Entries.Length)
			{
				return;
			}

			BoneMappingEntry entry = profile.Entries[rowIndex];

			entry.TargetBoneId = string.IsNullOrEmpty(targetBoneId)
				? null
				: targetBoneId;

			entry.Confidence = entry.TargetBoneId != null
				? EMappingConfidence.Manual
				: EMappingConfidence.Unmapped;

			profile.Entries[rowIndex] = entry;

			_session.ProfileVersion++;

			Revalidate();

			MirrorProfileIntoState();
		}

		/// <inheritdoc/>
		public void SetMappingWeight(int rowIndex, float weight)
		{
			BoneMappingProfile profile = _session.ActiveProfile;

			if (profile == null
				|| rowIndex < 0
				|| rowIndex >= profile.Entries.Length)
			{
				return;
			}

			BoneMappingEntry entry = profile.Entries[rowIndex];

			entry.Weight = Mathf.Clamp01(weight);

			profile.Entries[rowIndex] = entry;

			_session.ProfileVersion++;

			MirrorProfileIntoState();
		}

		/// <inheritdoc/>
		public IReadOnlyList<string> GetTargetBoneIds()
		{
			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			if (target == null)
			{
				return new string[0];
			}

			SkeletonModel model = target.Model ?? target.BuildModel();

			BoneDefinition[] bones = model.Bones;

			var ids = new string[bones.Length];

			for (int i = 0; i < bones.Length; i++)
			{
				ids[i] = bones[i].Id;
			}

			return ids;
		}

		/// <inheritdoc/>
		public void RunValidation()
		{
			if (_session.ActiveProfile == null)
			{
				_state.StatusMessage = "No mapping profile to validate.";

				ValidationSummary.Build(null, _state.Validation);

				return;
			}

			Revalidate();

			_state.StatusMessage =
				_state.Validation.Status == EValidationStatus.Ok
					? $"Validation OK ({_state.Validation.Coverage:0.0}% coverage)."
					: $"Validation: {_state.Validation.Status} " +
						$"({_state.Validation.Coverage:0.0}% coverage).";
		}

		private void Revalidate()
		{
			RetargetSkeletonComponent source =
				ResolveSkeleton(_state.SourceSkeletonIndex);

			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			if (source == null || target == null
				|| _session.ActiveProfile == null)
			{
				return;
			}

			SkeletonModel sourceModel = source.Model ?? source.BuildModel();

			SkeletonModel targetModel = target.Model ?? target.BuildModel();

			_session.LastValidationReport = _session.Mapper.Validate(
				sourceModel,
				targetModel,
				_session.ActiveProfile);

			ValidationSummary.Build(
				_session.LastValidationReport,
				_state.Validation);
		}

		private void MirrorProfileIntoState()
		{
			BoneMappingProfile profile = _session.ActiveProfile;

			_state.ActiveProfile = profile;

			_state.ActiveProfileName = profile != null
				&& !string.IsNullOrEmpty(profile.Name)
					? profile.Name
					: "<unnamed>";

			_state.MappingRows.Clear();

			if (profile?.Entries == null)
			{
				return;
			}

			foreach (BoneMappingEntry entry in profile.Entries)
			{
				_state.MappingRows.Add(
					new MappingRowState
					{
						SourceBoneId = entry.SourceBoneId,
						TargetBoneId = entry.TargetBoneId,
						Confidence = entry.Confidence,
						Weight = entry.Weight
					});
			}
		}

		#endregion

		#region Passes

		/// <inheritdoc/>
		public void TogglePass(int passIndex, bool enabled)
		{
			if (!PassListBookkeeping.Toggle(_state.Passes, passIndex, enabled))
			{
				return;
			}

			_session.Passes[passIndex].Enabled = enabled;
		}

		/// <inheritdoc/>
		public void MovePass(int passIndex, int delta)
		{
			int newIndex = PassListBookkeeping.Move(
				_state.Passes,
				passIndex,
				delta);

			if (newIndex < 0 || newIndex == passIndex)
			{
				return;
			}

			IPass pass = _session.Passes[passIndex];

			_session.Passes.RemoveAt(passIndex);

			_session.Passes.Insert(newIndex, pass);
		}

		#endregion

		#region Preview

		/// <inheritdoc/>
		public void BeginPreview()
		{
			if (_state.PreviewActive)
			{
				return;
			}

			// Snapshot every registered hierarchy (target posed by the
			// scrub, source driven by the sampler): the restore-on-end
			// guarantee covers everything the preview can touch.
			_previewSession.Begin(
				UObject.FindObjectsByType<RetargetSkeletonComponent>(
					FindObjectsSortMode.None));

			_state.PreviewActive = true;

			_state.StatusMessage =
				"Preview active — scrub the timeline; End preview restores.";
		}

		/// <inheritdoc/>
		public void EndPreview()
		{
			if (!_state.PreviewActive)
			{
				return;
			}

			try
			{
				// Dispose the sampler first (its own restore), then the
				// hierarchy snapshots.
				_session.ClearPreviewPipeline();
			}
			finally
			{
				_previewSession.End();
			}

			_state.PreviewActive = false;

			_state.StatusMessage = "Preview ended; pose restored.";
		}

		/// <summary>
		/// Ends any active preview and releases the cached preview
		/// pipeline. Called by the window's OnDisable.
		/// </summary>
		public void Shutdown()
		{
			EndCurveGesture();

			EndPreview();

			_session.ClearPreviewPipeline();
		}

		private void ApplyScrubPose(TrackEntryState entry)
		{
			if (_session.ActiveProfile == null)
			{
				_state.StatusMessage =
					"Preview needs a mapping profile (Auto-Map first).";

				return;
			}

			RetargetSkeletonComponent source =
				ResolveByInstanceId<RetargetSkeletonComponent>(
					entry.SkeletonInstanceId);

			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			if (source == null || target == null)
			{
				_state.StatusMessage =
					"Preview needs a source track skeleton and a target.";

				return;
			}

			if (!EnsurePreviewPipeline(source, target, entry))
			{
				return;
			}

			RetargetContext context = _session.PreviewContext;

			_session.PreviewSampler.Sample(
				entry.Time,
				context.Source,
				context.SourcePose);

			_session.PreviewRetargeter.RetargetFrame(context);

			PoseApplier.Apply(target, context.TargetPose);

			_session.PreviewPoseApplyCount++;
		}

		/// <summary>
		/// (Re)builds the cached preview pipeline when the source/target
		/// components, the profile version, or the preview track changed.
		/// </summary>
		/// <returns><c>false</c> when the pipeline cannot be built (the
		/// status line carries the reason).</returns>
		private bool EnsurePreviewPipeline(
			RetargetSkeletonComponent source,
			RetargetSkeletonComponent target,
			TrackEntryState entry)
		{
			int sourceId = RegisterEntityId(source.GetEntityId());

			int targetId = RegisterEntityId(target.GetEntityId());

			bool contextValid =
				_session.PreviewContext != null
				&& _session.PreviewSourceId == sourceId
				&& _session.PreviewTargetId == targetId
				&& _session.PreviewProfileVersion == _session.ProfileVersion;

			if (!contextValid)
			{
				SkeletonModel sourceModel = source.Model ?? source.BuildModel();

				SkeletonModel targetModel = target.Model ?? target.BuildModel();

				var sourcePose = new PoseState(sourceModel);

				sourcePose.CaptureRestFrom(sourceModel);

				var targetPose = new PoseState(targetModel);

				targetPose.CaptureRestFrom(targetModel);

				_session.PreviewContext = new RetargetContext
				{
					Source = sourceModel,
					SourcePose = sourcePose,
					Target = targetModel,
					TargetPose = targetPose,
					Mapping = _session.ActiveProfile,
					Settings = _session.Settings
				};

				_session.PreviewRetargeter = new PoseRetargeter();

				_session.PreviewSourceId = sourceId;
				_session.PreviewTargetId = targetId;
				_session.PreviewProfileVersion = _session.ProfileVersion;
			}

			if (_session.PreviewSampler == null
				|| _session.PreviewTrackInstanceId != entry.InstanceId)
			{
				_session.PreviewSampler?.Dispose();

				RetargetTrackComponent track =
					ResolveByInstanceId<RetargetTrackComponent>(
						entry.InstanceId);

				if (track == null || track.Clip == null)
				{
					_session.PreviewSampler = null;

					_state.StatusMessage =
						"Preview track has no clip assigned.";

					return false;
				}

				try
				{
					_session.PreviewSampler = new TrackSamplerAdapter(track);
				}
				catch (Exception ex)
				{
					_session.PreviewSampler = null;

					_state.StatusMessage =
						$"Preview sampler failed: {ex.Message}";

					return false;
				}

				_session.PreviewTrackInstanceId = entry.InstanceId;
			}

			return true;
		}

		#endregion

		#region Bake

		/// <inheritdoc/>
		public string Bake(string outputFolder)
		{
			RetargetSkeletonComponent source =
				ResolveSkeleton(_state.SourceSkeletonIndex);

			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			RetargetTrackComponent track = _state.ActiveTrackIndex >= 0
				? ResolveTrack(_state.ActiveTrackIndex)
				: null;

			if (source == null || target == null)
			{
				_state.StatusMessage =
					"Bake needs a source and a target skeleton.";

				return null;
			}

			if (track == null || track.Clip == null)
			{
				_state.StatusMessage =
					"Bake needs an active track with a clip.";

				return null;
			}

			if (_session.ActiveProfile == null)
			{
				_state.StatusMessage =
					"Bake needs a mapping profile (Auto-Map first).";

				return null;
			}

			if (_state.PreviewActive)
			{
				// Models capture the CURRENT pose as rest; the preview pose
				// must be restored before building them.
				EndPreview();
			}

			try
			{
				AnimationClipData data = BakeCore(
					source,
					track,
					target,
					out SkeletonModel targetModel);

				string clipName = string.IsNullOrWhiteSpace(_state.BakeClipName)
					? "Retargeted"
					: _state.BakeClipName;

				data.Name = clipName;

				string folder = string.IsNullOrWhiteSpace(outputFolder)
					? WorkbenchState.DEFAULT_BAKE_OUTPUT_FOLDER
					: outputFolder;

				string assetPath = $"{folder}/{clipName}.anim";

				AnimationClip clip = AnimationClipAssetWriter.Write(
					data,
					assetPath);

				string finalPath = AssetDatabase.GetAssetPath(clip);

				_state.LastBakeAssetPath = finalPath;

				// Retain the baked clip (pristine) and adopt a deep copy as
				// the session's working clip for the Curves tab / scene
				// curve handles (architecture doc §10).
				_session.RetainLastBake(data, targetModel);

				RefreshCurveTabState(resetOpRanges: true);

				_state.StatusMessage = $"Baked → {finalPath}";

				return finalPath;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);

				_state.StatusMessage = $"Bake failed: {ex.Message}";

				return null;
			}
		}

		/// <summary>
		/// The bake flow: build models → record the
		/// <see cref="SampledTrack"/> through the track's adapter → run the
		/// session's pass pipeline over a context wired with the default IK
		/// solver factory → return the curve build's
		/// <see cref="AnimationClipData"/>.
		/// </summary>
		/// <param name="targetModel">
		/// The target skeleton model the clip was baked against (the
		/// working clip's binding skeleton).
		/// </param>
		private AnimationClipData BakeCore(
			RetargetSkeletonComponent source,
			RetargetTrackComponent track,
			RetargetSkeletonComponent target,
			out SkeletonModel targetModel)
		{
			SkeletonModel sourceModel = source.BuildModel();

			targetModel = target.BuildModel();

			using (var sampler = new TrackSamplerAdapter(track))
			{
				SampledTrack sampled = SampledTrack.Record(
					sampler,
					sourceModel,
					_state.BakeFrameRate);

				var sourcePose = new PoseState(sourceModel);

				sourcePose.CaptureRestFrom(sourceModel);

				var targetPose = new PoseState(targetModel);

				targetPose.CaptureRestFrom(targetModel);

				var retargetContext = new RetargetContext
				{
					Source = sourceModel,
					SourcePose = sourcePose,
					Target = targetModel,
					TargetPose = targetPose,
					Mapping = _session.ActiveProfile,
					Settings = _session.Settings
				};

				var passContext = new PassContext(
					retargetContext,
					_session.SolverFactory);

				var pipeline = new PassPipeline(passContext);

				CurveBuildPass curveBuild = null;

				foreach (IPass pass in _session.Passes)
				{
					pipeline.Add(pass);

					if (pass is CurveBuildPass candidate)
					{
						curveBuild = candidate;
					}
				}

				if (curveBuild == null)
				{
					curveBuild = new CurveBuildPass();

					pipeline.Add(curveBuild);
				}

				pipeline.ApplyTrack(sampled);

				AnimationClipData result = curveBuild.Result;

				if (result == null)
				{
					throw new InvalidOperationException(
						"The pipeline produced no clip: the CurveBuildPass " +
						"was disabled during the track run.");
				}

				return result;
			}
		}

		#endregion

		#region Curves

		// --- Curve-edit gestures (scene handle drags) ------------------ //
		// A gesture groups one interactive drag into ONE session undo
		// snapshot: BeginCurveGesture snapshots the working clip (undo
		// stack + baseline), the drag's per-event ops mutate (or, for
		// absolute ops, restore-then-apply), EndCurveGesture closes the
		// gesture. The scene overlay begins a gesture on the first change
		// of a handle drag and ends it when GUIUtility.hotControl clears.

		private bool _curveGestureActive;

		private AnimationClipData _curveGestureBaseline;

		/// <summary>
		/// <c>true</c> between <see cref="BeginCurveGesture"/> and
		/// <see cref="EndCurveGesture"/> (one scene-handle drag).
		/// </summary>
		public bool CurveGestureActive
		{
			get => _curveGestureActive;
		}

		/// <summary>
		/// <c>true</c> when the scene curve handles should draw: the
		/// Curves tab is active, the session has a working clip and its
		/// skeleton, a curve bone is selected, and a target skeleton is
		/// designated (its mirrored entry exists).
		/// </summary>
		public bool IsCurveHandleContextActive()
		{
			return _state.Tabs.ActiveTab == EWorkbenchTab.Curves
				&& _session.WorkingClip != null
				&& _session.WorkingClipSkeleton != null
				&& !string.IsNullOrEmpty(_state.Curves.SelectedBoneId)
				&& _state.TargetSkeletonIndex >= 0
				&& _state.TargetSkeletonIndex < _state.Skeletons.Count;
		}

		/// <inheritdoc/>
		public void CurveSelectBone(string boneId)
		{
			CurvesTabBookkeeping.SelectBone(_state.Curves, boneId);

			RefreshCurveTabState(resetOpRanges: true);

			_state.StatusMessage = boneId != null
				? $"Curve bone: {boneId}."
				: "Curve bone selection cleared.";
		}

		/// <inheritdoc/>
		public void CurveSelectChannel(ECurveChannelKind channel)
		{
			CurvesTabBookkeeping.SelectChannel(_state.Curves, channel);

			RefreshCurveTabState(resetOpRanges: true);
		}

		/// <inheritdoc/>
		public void CurveToggleKey(int keyIndex)
		{
			CurvesTabBookkeeping.ToggleKey(_state.Curves, keyIndex);
		}

		/// <inheritdoc/>
		public void CurveTranslate(NVector3 delta, float t0, float t1)
		{
			if (!EnsureCurveEditReady("translate"))
			{
				return;
			}

			if (t1 < t0)
			{
				(t0, t1) = (t1, t0);
			}

			string boneId = _state.Curves.SelectedBoneId;

			PushCurveUndoIfNoGesture();

			TrajectoryEditOps.TranslateBoneTrajectory(
				_session.WorkingClip,
				_session.WorkingClipSkeleton,
				boneId,
				delta,
				t0,
				t1);

			FinalizeCurveEdit(
				$"Translated '{boneId}' position by " +
				$"({delta.X:0.###}, {delta.Y:0.###}, {delta.Z:0.###}) " +
				$"over [{t0:0.###}s, {t1:0.###}s].");
		}

		/// <inheritdoc/>
		public void CurveScaleSwing(float angleScale, float t0, float t1)
		{
			if (!EnsureCurveEditReady("swing scale"))
			{
				return;
			}

			if (t1 < t0)
			{
				(t0, t1) = (t1, t0);
			}

			string boneId = _state.Curves.SelectedBoneId;

			PushCurveUndoIfNoGesture();

			TrajectoryEditOps.ScaleBoneSwing(
				_session.WorkingClip,
				_session.WorkingClipSkeleton,
				boneId,
				angleScale,
				t0,
				t1);

			FinalizeCurveEdit(
				$"Scaled swing of '{boneId}' ×{angleScale:0.###} " +
				$"over [{t0:0.###}s, {t1:0.###}s].");
		}

		/// <inheritdoc/>
		public void CurveWarp(float t0, float t1, float newT0, float newT1)
		{
			if (!EnsureCurveEditReady("warp"))
			{
				return;
			}

			if (t1 < t0)
			{
				(t0, t1) = (t1, t0);
			}

			if (newT1 < newT0)
			{
				(newT0, newT1) = (newT1, newT0);
			}

			string boneId = _state.Curves.SelectedBoneId;

			PushCurveUndoIfNoGesture();

			TrajectoryEditOps.WarpBoneTiming(
				_session.WorkingClip,
				boneId,
				t0,
				t1,
				newT0,
				newT1);

			// Warp re-times keys: mirrored indices no longer correspond.
			_state.Curves.SelectedKeyIndices.Clear();

			FinalizeCurveEdit(
				$"Warped '{boneId}' timing [{t0:0.###}s, {t1:0.###}s] " +
				$"→ [{newT0:0.###}s, {newT1:0.###}s].");
		}

		/// <inheritdoc/>
		public void CurveDeleteSelectedKeys()
		{
			if (!EnsureCurveEditReady("delete keys"))
			{
				return;
			}

			CurvesTabState tab = _state.Curves;

			if (tab.SelectedKeyIndices.Count == 0)
			{
				_state.StatusMessage = "No curve keys selected.";

				return;
			}

			AnimationChannel channel = FindCurveChannel(
				_session.WorkingClip,
				tab.SelectedBoneId,
				ToChannelProperty(tab.Channel));

			if (channel == null)
			{
				_state.StatusMessage =
					$"'{tab.SelectedBoneId}' has no {tab.Channel} channel.";

				return;
			}

			PushCurveUndoIfNoGesture();

			// Direct key ops (the selected indices are the curve's key
			// indices, mirrored into the tab state); removing in
			// descending order keeps the not-yet-removed indices valid.
			int removed = 0;

			for (int s = tab.SelectedKeyIndices.Count - 1; s >= 0; s--)
			{
				int keyIndex = tab.SelectedKeyIndices[s];

				if (channel.Vec3 != null && keyIndex < channel.Vec3.KeyCount)
				{
					channel.Vec3.RemoveKey(keyIndex);

					removed++;
				}
				else if (channel.Quat != null && keyIndex < channel.Quat.KeyCount)
				{
					channel.Quat.RemoveKey(keyIndex);

					removed++;
				}
				else if (channel.Float != null && keyIndex < channel.Float.KeyCount)
				{
					channel.Float.RemoveKey(keyIndex);

					removed++;
				}
			}

			tab.SelectedKeyIndices.Clear();

			FinalizeCurveEdit(
				$"Deleted {removed} key(s) from '{tab.SelectedBoneId}' " +
				$"{tab.Channel}.");
		}

		/// <inheritdoc/>
		public void CurveEditLastBake()
		{
			if (!_session.AdoptLastBakeAsWorking())
			{
				_state.StatusMessage =
					"Nothing baked this session to edit.";

				RefreshCurveTabState(resetOpRanges: true);

				return;
			}

			RefreshCurveTabState(resetOpRanges: true);

			_state.StatusMessage =
				$"Editing last bake '{_session.WorkingClip.Name}' " +
				"(previous edits discarded).";
		}

		/// <inheritdoc/>
		public void CurveUndoEdit()
		{
			if (!_session.UndoWorkingClipEdit())
			{
				_state.StatusMessage = "Nothing to undo.";

				RefreshCurveTabState(resetOpRanges: false);

				return;
			}

			// Indices of the pre-edit mirror may not correspond.
			_state.Curves.SelectedKeyIndices.Clear();

			PostCurveEditStateChanged("Undid the last curve edit.");
		}

		/// <inheritdoc/>
		public void CurveRedoEdit()
		{
			if (!_session.RedoWorkingClipEdit())
			{
				_state.StatusMessage = "Nothing to redo.";

				RefreshCurveTabState(resetOpRanges: false);

				return;
			}

			_state.Curves.SelectedKeyIndices.Clear();

			PostCurveEditStateChanged("Redid the curve edit.");
		}

		/// <summary>
		/// Opens a curve-edit gesture (scene handle drag): pushes ONE
		/// session undo snapshot and keeps a gesture baseline for
		/// absolute-semantics ops. Nested calls are no-ops.
		/// </summary>
		public void BeginCurveGesture()
		{
			if (_curveGestureActive || _session.WorkingClip == null)
			{
				return;
			}

			_session.PushWorkingClipUndo();

			_curveGestureBaseline =
				ClipSnapshot.DeepCopy(_session.WorkingClip);

			_curveGestureActive = true;
		}

		/// <summary>
		/// Closes the current curve-edit gesture (drops the baseline; the
		/// undo snapshot stays on the session stack).
		/// </summary>
		public void EndCurveGesture()
		{
			_curveGestureActive = false;

			_curveGestureBaseline = null;
		}

		/// <summary>
		/// Scene-handle intent: translates every SELECTED key of the
		/// selected bone's position channel by
		/// <paramref name="worldDelta"/> — the per-key single-translate
		/// path, looping <see cref="TrajectoryEditOps.TranslateBoneTrajectory"/>
		/// with t0 == t1 == the key's time (the single-key path: the
		/// "compute via the existing range op" choice —
		/// exact for baked curves, which carry one key per frame per
		/// channel). Incremental per-event deltas compose exactly: the
		/// op's world→local conversion depends only on the parent's world
		/// rotation, which a position edit does not change.
		/// </summary>
		public void CurveDragSelectedKeys(NVector3 worldDelta)
		{
			if (!EnsureCurveEditReady("drag keys"))
			{
				return;
			}

			CurvesTabState tab = _state.Curves;

			if (tab.Channel != ECurveChannelKind.Position)
			{
				return; // Key dragging translates the position channel.
			}

			if (tab.SelectedKeyIndices.Count == 0)
			{
				return;
			}

			if (!_curveGestureActive)
			{
				// Safety net: every drag must be one undo step — the
				// overlay begins gestures on the first handle change.
				BeginCurveGesture();
			}

			string boneId = tab.SelectedBoneId;

			for (int s = 0; s < tab.SelectedKeyIndices.Count; s++)
			{
				float keyTime = tab.Keys[tab.SelectedKeyIndices[s]].Time;

				TrajectoryEditOps.TranslateBoneTrajectory(
					_session.WorkingClip,
					_session.WorkingClipSkeleton,
					boneId,
					worldDelta,
					keyTime,
					keyTime);
			}

			FinalizeCurveEdit(
				$"Dragged {tab.SelectedKeyIndices.Count} key(s) of " +
				$"'{boneId}' by ({worldDelta.X:0.###}, " +
				$"{worldDelta.Y:0.###}, {worldDelta.Z:0.###}).");
		}

		/// <summary>
		/// Scene-handle intent: applies an ABSOLUTE swing scale (relative
		/// to the gesture-start clip state) over [t0, t1] — restores the
		/// gesture baseline before applying, so a live drag tracks the
		/// handle exactly without compounding.
		/// </summary>
		public void CurveScaleSwingAbsolute(
			float absoluteScale,
			float t0,
			float t1)
		{
			if (!EnsureCurveEditReady("swing handle"))
			{
				return;
			}

			if (t1 < t0)
			{
				(t0, t1) = (t1, t0);
			}

			if (!_curveGestureActive)
			{
				BeginCurveGesture();
			}

			// Restore the gesture-start state, then apply the absolute
			// scale (ScaleBoneSwing is relative to the current keys).
			_session.WorkingClip =
				ClipSnapshot.DeepCopy(_curveGestureBaseline);

			string boneId = _state.Curves.SelectedBoneId;

			TrajectoryEditOps.ScaleBoneSwing(
				_session.WorkingClip,
				_session.WorkingClipSkeleton,
				boneId,
				absoluteScale,
				t0,
				t1);

			FinalizeCurveEdit(
				$"Swing of '{boneId}' ×{absoluteScale:0.###} " +
				$"over [{t0:0.###}s, {t1:0.###}s].");
		}

		/// <summary>
		/// Scene-handle intent: replaces (or, when
		/// <paramref name="additive"/>, unions with) the Curves tab key
		/// selection — the box-select sink.
		/// </summary>
		public void CurveSetSelectedKeys(
			IReadOnlyList<int> indices,
			bool additive)
		{
			CurvesTabState tab = _state.Curves;

			if (additive)
			{
				var merged = new List<int>(tab.SelectedKeyIndices);

				for (int i = 0; i < indices.Count; i++)
				{
					merged.Add(indices[i]);
				}

				CurvesTabBookkeeping.SetSelectedKeys(tab, merged);
			}
			else
			{
				CurvesTabBookkeeping.SetSelectedKeys(tab, indices);
			}
		}

		/// <summary>
		/// Re-mirrors the working clip's (bone, channel) curve into the
		/// Curves tab state: key rows, working-clip info, undo/redo
		/// availability. <paramref name="resetOpRanges"/> also resets the
		/// op range fields to the channel's key range (bone/channel
		/// selection changes, working-clip swaps).
		/// </summary>
		public void RefreshCurveTabState(bool resetOpRanges)
		{
			CurvesTabState tab = _state.Curves;

			AnimationClipData clip = _session.WorkingClip;

			tab.HasWorkingClip = clip != null;

			tab.WorkingClipName = clip != null
				&& !string.IsNullOrEmpty(clip.Name)
					? clip.Name
					: "<none>";

			tab.WorkingClipDirty = _session.WorkingClipDirty;

			tab.CanEditLastBake = _session.LastBakedClip != null;

			tab.CanUndo = _session.WorkingClipUndoCount > 0;

			tab.CanRedo = _session.WorkingClipRedoCount > 0;

			tab.ClipDuration = clip?.Duration ?? 0f;

			tab.Keys.Clear();

			if (clip != null && tab.SelectedBoneId != null)
			{
				AnimationChannel channel = FindCurveChannel(
					clip,
					tab.SelectedBoneId,
					ToChannelProperty(tab.Channel));

				if (channel != null)
				{
					if (channel.Quat != null)
					{
						QuatCurve curve = channel.Quat;

						for (int k = 0; k < curve.KeyCount; k++)
						{
							QuatKey key = curve.GetKey(k);

							tab.Keys.Add(
								new CurveKeyRow
								{
									Time = key.Time,
									X = key.Value.X,
									Y = key.Value.Y,
									Z = key.Value.Z,
									W = key.Value.W
								});
						}
					}
					else if (channel.Vec3 != null)
					{
						Vec3Curve curve = channel.Vec3;

						for (int k = 0; k < curve.KeyCount; k++)
						{
							Vec3Key key = curve.GetKey(k);

							tab.Keys.Add(
								new CurveKeyRow
								{
									Time = key.Time,
									X = key.Value.X,
									Y = key.Value.Y,
									Z = key.Value.Z,
									W = 0f
								});
						}
					}
					else if (channel.Float != null)
					{
						FloatCurveT curve = channel.Float;

						for (int k = 0; k < curve.KeyCount; k++)
						{
							FloatKey key = curve.GetKey(k);

							tab.Keys.Add(
								new CurveKeyRow
								{
									Time = key.Time,
									X = key.Value,
									Y = 0f,
									Z = 0f,
									W = 0f
								});
						}
					}
				}
			}

			CurvesTabBookkeeping.ClampSelection(tab);

			if (resetOpRanges)
			{
				float start = tab.Keys.Count > 0 ? tab.Keys[0].Time : 0f;

				float end = tab.Keys.Count > 0
					? tab.Keys[tab.Keys.Count - 1].Time
					: tab.ClipDuration;

				CurvesTabBookkeeping.SetOpRanges(tab, start, end);
			}
		}

		private bool EnsureCurveEditReady(string opName)
		{
			if (_session.WorkingClip == null
				|| _session.WorkingClipSkeleton == null)
			{
				_state.StatusMessage =
					$"Curve {opName} needs a working clip (bake first).";

				return false;
			}

			string boneId = _state.Curves.SelectedBoneId;

			if (string.IsNullOrEmpty(boneId))
			{
				_state.StatusMessage =
					$"Curve {opName} needs a selected bone.";

				return false;
			}

			if (_session.WorkingClipSkeleton.IndexOf(boneId) < 0)
			{
				_state.StatusMessage =
					$"'{boneId}' is not a bone of the working clip's " +
					"skeleton.";

				return false;
			}

			return true;
		}

		private void PushCurveUndoIfNoGesture()
		{
			if (!_curveGestureActive)
			{
				_session.PushWorkingClipUndo();
			}
		}

		private void FinalizeCurveEdit(string status)
		{
			_session.WorkingClipVersion++;

			_session.WorkingClipDirty = true;

			PostCurveEditStateChanged(status);
		}

		private void PostCurveEditStateChanged(string status)
		{
			RefreshCurveTabState(resetOpRanges: false);

			RefreshWorkingClipPreview();

			SceneView.RepaintAll();

			_state.StatusMessage = status;
		}

		/// <summary>
		/// The preview refresh of a working-clip edit (architecture doc
		/// §10): while a preview session is active, re-applies the edited
		/// clip onto the target rig at the current scrub time via
		/// <see cref="PoseApplier"/>. The scene is only touched inside a
		/// preview session (the PreviewSession snapshot/restore owns the
		/// non-destructive guarantee); with no preview active the edit is
		/// data-only.
		/// </summary>
		private void RefreshWorkingClipPreview()
		{
			if (!_state.PreviewActive || _session.WorkingClip == null)
			{
				return;
			}

			RetargetSkeletonComponent target =
				ResolveSkeleton(_state.TargetSkeletonIndex);

			if (target == null)
			{
				return;
			}

			PoseApplier.Apply(target, _session.WorkingClip, _state.CurrentTime);

			_session.PreviewPoseApplyCount++;
		}

		private static EChannelProperty ToChannelProperty(
			ECurveChannelKind kind)
		{
			switch (kind)
			{
				case ECurveChannelKind.Rotation:
					return EChannelProperty.LocalRotation;

				case ECurveChannelKind.Scale:
					return EChannelProperty.LocalScale;

				default:
					return EChannelProperty.LocalPosition;
			}
		}

		private static AnimationChannel FindCurveChannel(
			AnimationClipData clip,
			string boneId,
			EChannelProperty property)
		{
			for (int i = 0; i < clip.Channels.Length; i++)
			{
				AnimationChannel channel = clip.Channels[i];

				if (channel != null
					&& channel.Binding.TargetId == boneId
					&& channel.Binding.Property == property)
				{
					return channel;
				}
			}

			return null;
		}

		#endregion

		#region Resolution helpers

		private RetargetSkeletonComponent ResolveSkeleton(int skeletonIndex)
		{
			if (skeletonIndex < 0 || skeletonIndex >= _state.Skeletons.Count)
			{
				return null;
			}

			return ResolveByInstanceId<RetargetSkeletonComponent>(
				_state.Skeletons[skeletonIndex].InstanceId);
		}

		private RetargetTrackComponent ResolveTrack(int trackIndex)
		{
			if (trackIndex < 0 || trackIndex >= _state.Tracks.Count)
			{
				return null;
			}

			return ResolveByInstanceId<RetargetTrackComponent>(
				_state.Tracks[trackIndex].InstanceId);
		}

		internal T ResolveByInstanceId<T>(int instanceId)
			where T : Component
		{
			if (instanceId == 0)
			{
				return null;
			}

			if (_entityIdMap.TryGetValue(instanceId, out var entityId))
			{
				return EditorUtility.EntityIdToObject(entityId) as T;
			}

			return null;
		}

		/// <summary>
		/// Registers an EntityId and returns a stable int bridge handle.
		/// Returns 0 if entityId is invalid.
		/// </summary>
		internal int RegisterEntityId(EntityId entityId)
		{
			if (!entityId.IsValid())
			{
				return 0;
			}
			// Check if already registered
			foreach (var kvp in _entityIdMap)
			{
				if (kvp.Value.Equals(entityId))
				{
					return kvp.Key;
				}
			}
			int id = _nextBridgeId++;
			_entityIdMap[id] = entityId;
			return id;
		}



		#endregion
	}
}
