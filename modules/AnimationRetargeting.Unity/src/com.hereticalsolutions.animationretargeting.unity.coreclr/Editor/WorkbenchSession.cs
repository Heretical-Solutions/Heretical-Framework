using System;
using System.Collections.Generic;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;
using HereticalSolutions.IK.DI;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The editor-side session data of the workbench (architecture doc
	/// §9.2 (b)): the active mapping profile, the configured pass list,
	/// the mapper, the IK solver factory, the latest validation report,
	/// and the cached preview pipeline.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Everything here is engine-free POCO/reference data owned by the
	/// editor layer; the window owns the session's lifetime (a domain
	/// reload drops it — persistence is a later-stage item).
	/// </para>
	/// <para>
	/// <see cref="ProfileVersion"/> is bumped on every profile mutation so
	/// cached consumers (the overlay's confidence color map, the preview
	/// retarget context) can invalidate.
	/// </para>
	/// <para>
	/// The default pass set: FK transfer + curve build enabled (the
	/// minimum pipeline, matching <c>RetargetBaker</c>'s default), the
	/// IK/locator/layer passes present but disabled (they pre-validate and
	/// skip-with-metric on empty configs; enabling them without
	/// configuration is harmless but noisy).
	/// </para>
	/// </remarks>
	public sealed class WorkbenchSession
	{
		/// <summary>The active mapping profile; <c>null</c> until mapped.</summary>
		public BoneMappingProfile ActiveProfile;

		/// <summary>The latest mapping validation report.</summary>
		public MappingValidationReport LastValidationReport;

		/// <summary>
		/// The configured passes in display order (sorted ascending by
		/// order at construction; <c>MovePass</c> keeps both the session
		/// list and the mirrored state list in the same order).
		/// </summary>
		public readonly List<IPass> Passes = CreateDefaultPasses();

		/// <summary>The bone mapper (heuristic auto-mapping).</summary>
		public readonly BoneMapper Mapper = new BoneMapper();

		/// <summary>
		/// The IK solver factory handed to the pass context (bake and any
		/// future preview-with-passes path).
		/// </summary>
		public readonly IKSolverFactory SolverFactory =
			new DefaultIKSolverFactory();

		/// <summary>Run options for the retarget contexts built here.</summary>
		public readonly RetargetSettings Settings = new RetargetSettings();

		/// <summary>
		/// Bumped on every profile mutation (auto-map, override, weight
		/// edit); cached consumers compare against it.
		/// </summary>
		public int ProfileVersion;

		#region Working clip (Curves tab)

		/// <summary>Cap of the session-scoped working-clip undo stacks.</summary>
		public const int MAX_WORKING_CLIP_UNDO = 32;

		/// <summary>
		/// The working clip — the <see cref="AnimationClipData"/> the
		/// Curves tab and the scene curve handles edit. Plain POCO data
		/// (not a Unity object), so edits carry no Unity Undo step; the
		/// session keeps snapshot undo/redo stacks instead
		/// (<see cref="PushWorkingClipUndo"/> /
		/// <see cref="UndoWorkingClipEdit"/> /
		/// <see cref="RedoWorkingClipEdit"/>). Populated by a bake
		/// (<see cref="RetainLastBake"/> adopts a deep copy) or by
		/// re-adopting the retained bake (<see cref="AdoptLastBakeAsWorking"/>);
		/// <c>null</c> until then.
		/// </summary>
		public AnimationClipData WorkingClip;

		/// <summary>
		/// The skeleton model <see cref="WorkingClip"/> was baked against
		/// (the retarget TARGET model) — the trajectory ops need it for
		/// world→local conversion.
		/// </summary>
		public SkeletonModel WorkingClipSkeleton;

		/// <summary>
		/// Bumped on every working-clip mutation (edits, undo/redo,
		/// adoption); cached consumers (the mirrored key table) compare
		/// against it.
		/// </summary>
		public int WorkingClipVersion;

		/// <summary>
		/// <c>true</c> when the working clip was edited after the bake
		/// that produced it — the baked .anim asset on disk no longer
		/// matches the session's clip (re-bake to persist).
		/// </summary>
		public bool WorkingClipDirty;

		/// <summary>
		/// The pristine last-baked clip, retained by
		/// <see cref="RetainLastBake"/>; never edited (the working clip is
		/// a deep copy of it). <c>null</c> until the first successful
		/// bake of the session.
		/// </summary>
		public AnimationClipData LastBakedClip;

		/// <summary>
		/// The skeleton model <see cref="LastBakedClip"/> was baked
		/// against.
		/// </summary>
		public SkeletonModel LastBakedSkeleton;

		/// <summary>
		/// Test hook / diagnostics: counts every preview pose application
		/// (scrub-path retarget pose pushes AND working-clip preview
		/// refreshes).
		/// </summary>
		public int PreviewPoseApplyCount;

		private readonly List<AnimationClipData> _workingClipUndo =
			new List<AnimationClipData>();

		private readonly List<AnimationClipData> _workingClipRedo =
			new List<AnimationClipData>();

		/// <summary>Number of available working-clip undo steps.</summary>
		public int WorkingClipUndoCount
		{
			get => _workingClipUndo.Count;
		}

		/// <summary>Number of available working-clip redo steps.</summary>
		public int WorkingClipRedoCount
		{
			get => _workingClipRedo.Count;
		}

		/// <summary>
		/// Installs <paramref name="clip"/> as the working clip (adopted,
		/// not copied — callers hand over ownership) and
		/// <paramref name="skeleton"/> as its binding skeleton. Clears the
		/// undo/redo stacks and the dirty flag.
		/// </summary>
		public void SetWorkingClip(
			AnimationClipData clip,
			SkeletonModel skeleton)
		{
			WorkingClip = clip;

			WorkingClipSkeleton = skeleton;

			WorkingClipVersion++;

			WorkingClipDirty = false;

			_workingClipUndo.Clear();

			_workingClipRedo.Clear();
		}

		/// <summary>
		/// Retains a successful bake: stores the produced clip as the
		/// pristine <see cref="LastBakedClip"/> and adopts a deep copy of
		/// it as the working clip (edits never pollute the retained bake).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="clip"/> or <paramref name="skeleton"/> is
		/// <c>null</c>.
		/// </exception>
		public void RetainLastBake(
			AnimationClipData clip,
			SkeletonModel skeleton)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			LastBakedClip = clip;

			LastBakedSkeleton = skeleton;

			SetWorkingClip(ClipSnapshot.DeepCopy(clip), skeleton);
		}

		/// <summary>
		/// Re-adopts the retained last bake as the working clip (a fresh
		/// deep copy — current edits are discarded).
		/// </summary>
		/// <returns><c>false</c> when nothing was baked this session.</returns>
		public bool AdoptLastBakeAsWorking()
		{
			if (LastBakedClip == null || LastBakedSkeleton == null)
			{
				return false;
			}

			SetWorkingClip(
				ClipSnapshot.DeepCopy(LastBakedClip),
				LastBakedSkeleton);

			return true;
		}

		/// <summary>
		/// Pushes a deep-copy snapshot of the current working clip onto
		/// the undo stack (called by the bridge BEFORE a mutation) and
		/// clears the redo stack. No-op when no working clip exists.
		/// Oldest entries beyond <see cref="MAX_WORKING_CLIP_UNDO"/> are
		/// dropped.
		/// </summary>
		public void PushWorkingClipUndo()
		{
			if (WorkingClip == null)
			{
				return;
			}

			_workingClipUndo.Add(ClipSnapshot.DeepCopy(WorkingClip));

			if (_workingClipUndo.Count > MAX_WORKING_CLIP_UNDO)
			{
				_workingClipUndo.RemoveAt(0);
			}

			_workingClipRedo.Clear();
		}

		/// <summary>
		/// Reverts the working clip to the last pushed snapshot (the
		/// current state moves onto the redo stack).
		/// </summary>
		/// <returns><c>false</c> when the undo stack is empty.</returns>
		public bool UndoWorkingClipEdit()
		{
			if (_workingClipUndo.Count == 0 || WorkingClip == null)
			{
				return false;
			}

			_workingClipRedo.Add(WorkingClip);

			int last = _workingClipUndo.Count - 1;

			WorkingClip = _workingClipUndo[last];

			_workingClipUndo.RemoveAt(last);

			WorkingClipVersion++;

			WorkingClipDirty = true;

			return true;
		}

		/// <summary>
		/// Re-applies the last undone working-clip snapshot.
		/// </summary>
		/// <returns><c>false</c> when the redo stack is empty.</returns>
		public bool RedoWorkingClipEdit()
		{
			if (_workingClipRedo.Count == 0 || WorkingClip == null)
			{
				return false;
			}

			_workingClipUndo.Add(WorkingClip);

			int last = _workingClipRedo.Count - 1;

			WorkingClip = _workingClipRedo[last];

			_workingClipRedo.RemoveAt(last);

			WorkingClipVersion++;

			WorkingClipDirty = true;

			return true;
		}

		#endregion

		// --- Preview pipeline cache (built lazily by the scrub path; --- //
		// --- keyed by the components + ProfileVersion it was built for) --- //

		/// <summary>The cached scrub sampler (owns an AnimationMode session).</summary>
		public TrackSamplerAdapter PreviewSampler;

		/// <summary>Instance id of the track the preview sampler wraps.</summary>
		public int PreviewTrackInstanceId;

		/// <summary>The cached preview retarget context.</summary>
		public RetargetContext PreviewContext;

		/// <summary>The cached preview retargeter (stateless).</summary>
		public PoseRetargeter PreviewRetargeter;

		/// <summary>
		/// The key the preview context was built for: source component
		/// instance id, target component instance id, profile version.
		/// </summary>
		public int PreviewSourceId = -1;

		/// <summary>See <see cref="PreviewSourceId"/>.</summary>
		public int PreviewTargetId = -1;

		/// <summary>See <see cref="PreviewSourceId"/>.</summary>
		public int PreviewProfileVersion = -1;

		/// <summary>
		/// Clears the preview pipeline cache (disposes the sampler).
		/// </summary>
		public void ClearPreviewPipeline()
		{
			PreviewSampler?.Dispose();

			PreviewSampler = null;

			PreviewTrackInstanceId = 0;

			PreviewContext = null;

			PreviewRetargeter = null;

			PreviewSourceId = -1;
			PreviewTargetId = -1;
			PreviewProfileVersion = -1;
		}

		private static List<IPass> CreateDefaultPasses()
		{
			return new List<IPass>
			{
				new FkTransferPass(),                    // order 10

				new ChainFillPass { Enabled = false },   // order 20

				new TwistBoneFollowPass { Enabled = false },

				new LocatorCorrectionPass { Enabled = false }, // order 40

				new GripAlignmentPass { Enabled = false },     // order 50

				new FootPlantPass { Enabled = false },         // order 60

				new LayerMaskPass { Enabled = false },

				new CurveBuildPass()
			};
		}
	}
}
