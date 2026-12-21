using System.Collections.Generic;

// System.Numerics is unambiguous here (the .ImGui assembly has no
// UnityEngine reference); the alias matches the mixed-assembly style
// rule so Unity-side implementors read consistently.
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// How a bone pick applies to the current selection (the old toolbox's
	/// scene-handle semantics, architecture doc §9.3).
	/// </summary>
	public enum EBonePickMode
	{
		/// <summary>Plain click: replace the selection with the bone.</summary>
		Single,

		/// <summary>Ctrl: add the bone's whole subtree.</summary>
		Subtree,

		/// <summary>Shift: toggle the bone in/out of the selection.</summary>
		Toggle,

		/// <summary>Ctrl+Shift: select every bone of the skeleton.</summary>
		SelectAll
	}

	/// <summary>
	/// The command seam between the engine-free workbench content
	/// (<see cref="WorkbenchDraw"/>) and the Unity editor host
	/// (architecture doc §9.2 (b)): every user intent is one call; the
	/// editor implementation applies it with Undo integration where the
	/// mutation touches Unity objects.
	/// </summary>
	/// <remarks>
	/// Indices are always list indices into <see cref="WorkbenchState"/>
	/// (the content layer never holds Unity references). Intents whose
	/// data is session-scoped (mapping profile, pass configuration,
	/// selection) carry no Undo step by design — the persistent,
	/// Undo-tracked workbench asset is a later-stage item (the checklist's
	/// "Undo integration for all edits"); intents that mutate components
	/// (add/remove skeleton or track, enable toggle, clip assignment,
	/// locator writes) are Undo-integrated by the bridge.
	/// </remarks>
	public interface IWorkbenchCommands
	{
		#region Skeletons

		/// <summary>
		/// Adds a skeleton rig: on the current selection's GameObject when
		/// it has none yet, otherwise on a freshly created GameObject.
		/// Undo-integrated.
		/// </summary>
		void AddSkeleton();

		/// <summary>
		/// Removes the skeleton component behind
		/// <see cref="WorkbenchState.Skeletons"/>[<paramref name="skeletonIndex"/>]
		/// (the GameObject stays). Undo-integrated.
		/// </summary>
		void RemoveSkeleton(int skeletonIndex);

		/// <summary>
		/// Enables/disables the skeleton component (overlay visibility).
		/// Undo-integrated.
		/// </summary>
		void SetSkeletonEnabled(int skeletonIndex, bool enabled);

		/// <summary>Designates a skeleton as the retarget source.</summary>
		void SetSourceSkeleton(int skeletonIndex);

		/// <summary>Designates a skeleton as the retarget target.</summary>
		void SetTargetSkeleton(int skeletonIndex);

		/// <summary>
		/// Rebuilds the skeleton's model from its hierarchy's current
		/// pose (rest capture; read-only on the transforms).
		/// </summary>
		void RebuildSkeletonModel(int skeletonIndex);

		#endregion

		#region Bones

		/// <summary>
		/// Applies a bone pick on the skeleton identified by
		/// <paramref name="skeletonInstanceId"/> (an entry's
		/// <see cref="SkeletonEntryState.InstanceId"/>) with the given
		/// selection semantics.
		/// </summary>
		void SelectBone(
			int skeletonInstanceId,
			string boneId,
			EBonePickMode mode);

		#endregion

		#region Tracks

		/// <summary>
		/// Adds a track component on the source skeleton's GameObject.
		/// Undo-integrated.
		/// </summary>
		void AddTrack();

		/// <summary>
		/// Removes the track component behind
		/// <see cref="WorkbenchState.Tracks"/>[<paramref name="trackIndex"/>].
		/// Undo-integrated.
		/// </summary>
		void RemoveTrack(int trackIndex);

		/// <summary>
		/// Designates the track the timeline scrubber drives.
		/// </summary>
		void SetActiveTrack(int trackIndex);

		/// <summary>
		/// Opens a clip picker and assigns the chosen clip to the track.
		/// Undo-integrated. Interactive-only (file panel).
		/// </summary>
		void PickTrackClip(int trackIndex);

		/// <summary>
		/// Sets the track's time (clamped to [0, duration]); while a
		/// preview session is active, re-samples and re-poses the target.
		/// </summary>
		void SetTrackTime(int trackIndex, float time);

		/// <summary>Toggles a track's auto-advance flag.</summary>
		void PlayPause(int trackIndex);

		#endregion

		#region Mapping

		/// <summary>
		/// Runs auto-mapping between the designated source and target
		/// skeletons, stores the resulting profile in the session, mirrors
		/// its rows and validation into the state.
		/// </summary>
		void AutoMap();

		/// <summary>
		/// Overrides one mapping row's target bone
		/// (<paramref name="targetBoneId"/> <c>null</c>/empty clears the
		/// mapping); the override is recorded at
		/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.EMappingConfidence.Manual"/>
		/// confidence.
		/// </summary>
		void SetMappingTarget(int rowIndex, string targetBoneId);

		/// <summary>Sets one mapping row's blend weight.</summary>
		void SetMappingWeight(int rowIndex, float weight);

		/// <summary>
		/// The target skeleton's bone ids (the mapping table's dropdown
		/// candidates); empty when no target is designated.
		/// </summary>
		IReadOnlyList<string> GetTargetBoneIds();

		#endregion

		#region Passes

		/// <summary>Enables/disables the pass at a list index.</summary>
		void TogglePass(int passIndex, bool enabled);

		/// <summary>
		/// Moves the pass at a list index by <paramref name="delta"/>
		/// (clamped); swaps the display orders of the swapped entries
		/// (see <see cref="PassListBookkeeping.Move"/>).
		/// </summary>
		void MovePass(int passIndex, int delta);

		#endregion

		#region Preview

		/// <summary>
		/// Begins a non-destructive preview session (snapshots the
		/// involved hierarchies; scrubbing poses the target).
		/// </summary>
		void BeginPreview();

		/// <summary>
		/// Ends the preview session and restores every snapshotted
		/// hierarchy.
		/// </summary>
		void EndPreview();

		#endregion

		#region Bake & validation

		/// <summary>
		/// Runs the full bake (models → sampled track → pass pipeline →
		/// clip → asset under <paramref name="outputFolder"/>) and returns
		/// the created clip's asset path; <c>null</c> on failure (the
		/// status line carries the reason). A successful bake also adopts
		/// the produced clip as the session's working clip (see the
		/// Curves region).
		/// </summary>
		string Bake(string outputFolder);

		/// <summary>
		/// Re-runs mapping validation and refreshes the state's summary.
		/// </summary>
		void RunValidation();

		#endregion

		#region Curves

		// The Curves tab edits the session's WORKING CLIP (the
		// AnimationClipData adopted by the last successful bake, or
		// re-adopted from the retained bake via CurveEditLastBake) — a
		// plain POCO, so these intents carry no Unity Undo step by
		// design; the bridge instead keeps a session-scoped snapshot
		// undo/redo stack (CurveUndoEdit / CurveRedoEdit). The baked
		// .anim asset on disk is NOT rewritten by edits; the state flags
		// the bake output dirty until the next bake.

		/// <summary>
		/// Selects the bone whose channel the Curves tab edits (a bone id
		/// of the skeleton the working clip was baked against — the
		/// retarget target); <c>null</c>/empty clears the selection.
		/// Clears the key selection and re-mirrors the key table.
		/// </summary>
		void CurveSelectBone(string boneId);

		/// <summary>
		/// Selects the edited channel kind (position / rotation / scale),
		/// clears the key selection and re-mirrors the key table.
		/// </summary>
		void CurveSelectChannel(ECurveChannelKind channel);

		/// <summary>
		/// Toggles key <paramref name="keyIndex"/> of the mirrored key
		/// table in/out of the multi-selection.
		/// </summary>
		void CurveToggleKey(int keyIndex);

		/// <summary>
		/// Translates the selected bone's position channel by a
		/// world-space delta over [t0, t1]
		/// (<c>TrajectoryEditOps.TranslateBoneTrajectory</c>). Session
		/// snapshot-undo integrated; refreshes the preview pose when a
		/// preview session is active.
		/// </summary>
		void CurveTranslate(NVector3 delta, float t0, float t1);

		/// <summary>
		/// Scales the selected bone's rotation swing over [t0, t1] about
		/// the pose at t0 (<c>TrajectoryEditOps.ScaleBoneSwing</c>).
		/// Session snapshot-undo integrated; refreshes the preview pose.
		/// </summary>
		void CurveScaleSwing(float angleScale, float t0, float t1);

		/// <summary>
		/// Warps the timing of every channel of the selected bone: keys in
		/// [t0, t1] remap linearly into [newT0, newT1]
		/// (<c>TrajectoryEditOps.WarpBoneTiming</c>). Session
		/// snapshot-undo integrated; refreshes the preview pose.
		/// </summary>
		void CurveWarp(float t0, float t1, float newT0, float newT1);

		/// <summary>
		/// Deletes the selected keys from the selected (bone, channel)
		/// curve (direct key ops, descending index order). Session
		/// snapshot-undo integrated; refreshes the preview pose.
		/// </summary>
		void CurveDeleteSelectedKeys();

		/// <summary>
		/// (Re)adopts the session's retained last-baked clip as the
		/// working clip, discarding current edits. No-op (status line
		/// carries the reason) when nothing was baked this session.
		/// </summary>
		void CurveEditLastBake();

		/// <summary>
		/// Reverts the last working-clip edit via the session-scoped
		/// snapshot stack. No-op when the stack is empty.
		/// </summary>
		void CurveUndoEdit();

		/// <summary>
		/// Re-applies the last undone working-clip edit. No-op when the
		/// redo stack is empty.
		/// </summary>
		void CurveRedoEdit();

		#endregion
	}
}
