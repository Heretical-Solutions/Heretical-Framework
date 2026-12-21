using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The engine-free workbench state (architecture doc §9.2 (a)): plain
	/// POCO data mirrored from the Unity scene by the editor command bridge,
	/// rendered by <see cref="WorkbenchDraw"/>, mutated by the bridge in
	/// response to <see cref="IWorkbenchCommands"/> intents.
	/// </summary>
	/// <remarks>
	/// <para>
	/// All fields are plain data — no Unity types, no ImGui calls — so the
	/// state and its mutation helpers are headless-testable. References to
	/// scene objects are carried as opaque handles
	/// (<see cref="SkeletonEntryState.InstanceId"/>,
	/// <see cref="TrackEntryState.InstanceId"/>) that only the editor
	/// bridge interprets (Unity instance ids).
	/// </para>
	/// <para>
	/// The list-mutation helpers (<see cref="AddSkeletonEntry"/>,
	/// <see cref="RemoveSkeletonEntryAt"/>, <see cref="AddTrackEntry"/>,
	/// <see cref="RemoveTrackEntryAt"/>, <see cref="SetTrackTimeClamped"/>)
	/// keep the derived indices (source/target/active track) coherent;
	/// the bridge and the tests go through them rather than mutating the
	/// lists directly.
	/// </para>
	/// </remarks>
	public sealed class WorkbenchState
	{
		/// <summary>Default bake output folder (project-relative).</summary>
		public const string DEFAULT_BAKE_OUTPUT_FOLDER =
			"Assets/Generated/Retargeted";

		#region Skeletons

		/// <summary>The registered skeleton rigs (display order).</summary>
		public readonly List<SkeletonEntryState> Skeletons =
			new List<SkeletonEntryState>();

		/// <summary>
		/// Index into <see cref="Skeletons"/> of the retarget source rig;
		/// -1 when none is designated.
		/// </summary>
		public int SourceSkeletonIndex = -1;

		/// <summary>
		/// Index into <see cref="Skeletons"/> of the retarget target rig;
		/// -1 when none is designated.
		/// </summary>
		public int TargetSkeletonIndex = -1;

		/// <summary>
		/// Appends a skeleton entry and returns its index.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="entry"/> is <c>null</c>.
		/// </exception>
		public int AddSkeletonEntry(SkeletonEntryState entry)
		{
			if (entry == null)
			{
				throw new ArgumentNullException(nameof(entry));
			}

			Skeletons.Add(entry);

			return Skeletons.Count - 1;
		}

		/// <summary>
		/// Removes the skeleton entry at <paramref name="index"/>, fixing
		/// the source/target designations: removing the designated rig
		/// clears the designation (-1); removing an entry before a
		/// designated one shifts the index down.
		/// </summary>
		/// <returns>
		/// <c>false</c> when <paramref name="index"/> is out of range
		/// (no-op).
		/// </returns>
		public bool RemoveSkeletonEntryAt(int index)
		{
			if (index < 0 || index >= Skeletons.Count)
			{
				return false;
			}

			Skeletons.RemoveAt(index);

			SourceSkeletonIndex =
				FixIndexAfterRemoval(SourceSkeletonIndex, index);

			TargetSkeletonIndex =
				FixIndexAfterRemoval(TargetSkeletonIndex, index);

			return true;
		}

		#endregion

		#region Tracks

		/// <summary>The registered source tracks (display order).</summary>
		public readonly List<TrackEntryState> Tracks =
			new List<TrackEntryState>();

		/// <summary>
		/// Index into <see cref="Tracks"/> of the track the timeline
		/// scrubber drives; -1 when none is active.
		/// </summary>
		public int ActiveTrackIndex = -1;

		/// <summary>
		/// Appends a track entry, activates it when no track is active,
		/// and returns its index.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="entry"/> is <c>null</c>.
		/// </exception>
		public int AddTrackEntry(TrackEntryState entry)
		{
			if (entry == null)
			{
				throw new ArgumentNullException(nameof(entry));
			}

			Tracks.Add(entry);

			if (ActiveTrackIndex < 0)
			{
				ActiveTrackIndex = Tracks.Count - 1;
			}

			return Tracks.Count - 1;
		}

		/// <summary>
		/// Removes the track entry at <paramref name="index"/>, keeping
		/// <see cref="ActiveTrackIndex"/> pointing at the same entry where
		/// possible (removing the active track activates the previous one,
		/// or none when the list is now empty).
		/// </summary>
		/// <returns>
		/// <c>false</c> when <paramref name="index"/> is out of range
		/// (no-op).
		/// </returns>
		public bool RemoveTrackEntryAt(int index)
		{
			if (index < 0 || index >= Tracks.Count)
			{
				return false;
			}

			Tracks.RemoveAt(index);

			if (Tracks.Count == 0)
			{
				ActiveTrackIndex = -1;
			}
			else if (ActiveTrackIndex > index)
			{
				ActiveTrackIndex--;
			}
			else if (ActiveTrackIndex == index)
			{
				ActiveTrackIndex = System.Math.Min(index, Tracks.Count - 1);
			}

			return true;
		}

		/// <summary>
		/// Sets a track's playback time clamped to [0, its duration], and
		/// mirrors it onto <see cref="CurrentTime"/> when the track is the
		/// active one.
		/// </summary>
		/// <returns>
		/// <c>false</c> when <paramref name="index"/> is out of range
		/// (no-op).
		/// </returns>
		public bool SetTrackTimeClamped(int index, float time)
		{
			if (index < 0 || index >= Tracks.Count)
			{
				return false;
			}

			TrackEntryState track = Tracks[index];

			if (time < 0f)
			{
				time = 0f;
			}

			if (time > track.Duration)
			{
				time = track.Duration;
			}

			track.Time = time;

			if (index == ActiveTrackIndex)
			{
				CurrentTime = time;
			}

			return true;
		}

		#endregion

		#region Mapping

		/// <summary>
		/// The active mapping profile as an opaque reference (the editor
		/// bridge's session owns the actual
		/// <see cref="BoneMappingProfile"/>); <c>null</c> until a mapping
		/// exists.
		/// </summary>
		public object ActiveProfile;

		/// <summary>Display name of the active mapping profile.</summary>
		public string ActiveProfileName = "<none>";

		/// <summary>
		/// <c>true</c> when <see cref="ActiveProfile"/> is set.
		/// </summary>
		public bool HasActiveProfile
		{
			get => ActiveProfile != null;
		}

		/// <summary>
		/// The mapping table rows mirrored from the active profile by the
		/// bridge (one row per source bone).
		/// </summary>
		public readonly List<MappingRowState> MappingRows =
			new List<MappingRowState>();

		#endregion

		#region Passes

		/// <summary>
		/// The configured passes in display order (sorted projection of
		/// the session's pass list).
		/// </summary>
		public readonly List<PassEntryState> Passes =
			new List<PassEntryState>();

		#endregion

		#region Selection & preview

		/// <summary>
		/// The primary selected bone id (the last picked one); <c>null</c>
		/// when nothing is selected.
		/// </summary>
		public string SelectedBoneId;

		/// <summary>
		/// The full selection set (toolbox semantics: ctrl=subtree,
		/// shift=toggle); <see cref="SelectedBoneId"/> is always a member
		/// when non-null.
		/// </summary>
		public readonly List<string> SelectedBoneIds = new List<string>();

		/// <summary>
		/// The active track's current time (scrubber position), mirrored
		/// by <see cref="SetTrackTimeClamped"/>.
		/// </summary>
		public float CurrentTime;

		/// <summary>
		/// <c>true</c> while a non-destructive preview session is running
		/// (the scene overlay poses the target rig; the original pose is
		/// restored when the session ends).
		/// </summary>
		public bool PreviewActive;

		/// <summary>
		/// <c>true</c> (default) = the overlay draws the source skeleton
		/// semi-transparent alongside the target for pose comparison.
		/// </summary>
		public bool ShowGhostSource = true;

		#endregion

		#region Bake

		/// <summary>
		/// Project-relative output folder for baked clips (created when
		/// missing).
		/// </summary>
		public string BakeOutputFolder = DEFAULT_BAKE_OUTPUT_FOLDER;

		/// <summary>Clip name for the next bake.</summary>
		public string BakeClipName = "Retargeted";

		/// <summary>Recording frame rate for the next bake.</summary>
		public float BakeFrameRate = 30f;

		/// <summary>
		/// Asset path of the last successfully baked clip; <c>null</c>
		/// until the first successful bake.
		/// </summary>
		public string LastBakeAssetPath;

		#endregion

		#region Curves

		/// <summary>
		/// The Curves tab's state (working-clip channel editing): the
		/// selected bone/channel, the mirrored key table, the
		/// multi-selection, and the op parameter fields. Mutated by the
		/// bridge and by <see cref="CurvesTabBookkeeping"/>.
		/// </summary>
		public readonly CurvesTabState Curves = new CurvesTabState();

		#endregion

		#region Status & validation

		/// <summary>One-line status shown at the bottom of the window.</summary>
		public string StatusMessage = "Ready";

		/// <summary>The latest validation summary (mapping or bake).</summary>
		public readonly ValidationSummaryState Validation =
			new ValidationSummaryState();

		/// <summary>The tab bar state machine.</summary>
		public readonly WorkbenchTabState Tabs = new WorkbenchTabState();

		#endregion

		private static int FixIndexAfterRemoval(int designated, int removed)
		{
			if (designated < 0)
			{
				return -1;
			}

			if (designated == removed)
			{
				return -1;
			}

			return designated > removed ? designated - 1 : designated;
		}
	}

	/// <summary>
	/// One skeleton rig entry of <see cref="WorkbenchState.Skeletons"/>.
	/// </summary>
	public sealed class SkeletonEntryState
	{
		/// <summary>
		/// Opaque bridge handle (the Unity instance id of the
		/// <c>RetargetSkeletonComponent</c>).
		/// </summary>
		public int InstanceId;

		/// <summary>Display name (the rig root's name).</summary>
		public string DisplayName = string.Empty;

		/// <summary>
		/// <c>false</c> hides the rig in the scene overlay (mirrors the
		/// component's enabled state).
		/// </summary>
		public bool Enabled = true;
	}

	/// <summary>
	/// One source track entry of <see cref="WorkbenchState.Tracks"/>.
	/// </summary>
	public sealed class TrackEntryState
	{
		/// <summary>
		/// Opaque bridge handle (the Unity instance id of the
		/// <c>RetargetTrackComponent</c>).
		/// </summary>
		public int InstanceId;

		/// <summary>
		/// Opaque bridge handle of the skeleton component the track
		/// samples (the <c>RetargetSkeletonComponent</c> on the same
		/// GameObject); 0 when none.
		/// </summary>
		public int SkeletonInstanceId;

		/// <summary>Display name (the track GameObject's name).</summary>
		public string DisplayName = string.Empty;

		/// <summary>Clip name; <c>"&lt;none&gt;"</c> when unassigned.</summary>
		public string ClipName = "<none>";

		/// <summary>Current playback/scrub time in seconds.</summary>
		public float Time;

		/// <summary>Clip duration in seconds (0 when no clip).</summary>
		public float Duration;

		/// <summary><c>true</c> while the track auto-advances.</summary>
		public bool Playing;
	}

	/// <summary>
	/// One mapping table row of <see cref="WorkbenchState.MappingRows"/>
	/// (a mirrored <see cref="BoneMappingEntry"/> plus its row index).
	/// </summary>
	public sealed class MappingRowState
	{
		/// <summary>Stable id of the source bone.</summary>
		public string SourceBoneId = string.Empty;

		/// <summary>
		/// Stable id of the target bone; <c>null</c> when unmapped.
		/// </summary>
		public string TargetBoneId;

		/// <summary>Mapping confidence (drives the row's color).</summary>
		public EMappingConfidence Confidence = EMappingConfidence.Unmapped;

		/// <summary>Partial blending weight (default 1).</summary>
		public float Weight = 1f;
	}

	/// <summary>
	/// One pass entry of <see cref="WorkbenchState.Passes"/>.
	/// </summary>
	public sealed class PassEntryState
	{
		/// <summary>Display name (<see cref="HereticalSolutions.AnimationRetargeting.Passes.IPass.Name"/>).</summary>
		public string Name = string.Empty;

		/// <summary>
		/// Sort key (ascending execution order); reorders swap this value
		/// between the moved entry and its neighbour so the list remains
		/// the sorted projection (see <see cref="PassListBookkeeping"/>).
		/// </summary>
		public int Order;

		/// <summary>When <c>false</c>, the pipeline skips the pass.</summary>
		public bool Enabled = true;
	}
}
