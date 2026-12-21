using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Everything a <see cref="IPass"/> needs for one frame of one track
	/// run (architecture doc §7): the shared retarget state, the frame
	/// coordinates, the track being processed, the IK solver factory, and
	/// reusable scratch buffers.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The underlying <see cref="Retargeting.RetargetContext"/> is shared
	/// across all passes of a run — passes read the pose the preceding
	/// passes left behind and write their own results into it. The context
	/// is prepared by <c>PassPipeline</c> before the first frame
	/// (<see cref="Retargeting.RetargetContext.Prepare"/>).
	/// </para>
	/// <para>
	/// <see cref="SolverFactory"/> is an explicit constructor parameter —
	/// the simplest wiring: interactive hosts resolve the
	/// <see cref="IKSolverFactory"/> from the DI container (the IK binder registers
	/// it) and hand it in; tests construct
	/// <c>DefaultIKSolverFactory</c> directly. Passes that need no IK
	/// never touch it.
	/// </para>
	/// <para>
	/// The scratch buffers are owned by the context and reused across
	/// frames, so editor scrubbing is allocation-free after warm-up. They
	/// hold transient data for the current frame only — anything a pass
	/// must keep across frames (or publish, like baked curves) lives on
	/// the pass itself.
	/// </para>
	/// </remarks>
	public sealed class PassContext
	{
		private readonly List<Vector3[]> _vectorScratch =
			new List<Vector3[]>();

		private readonly List<Quaternion[]> _quaternionScratch =
			new List<Quaternion[]>();

		private readonly List<float[]> _floatScratch =
			new List<float[]>();

		/// <summary>
		/// Creates a context over an existing
		/// <see cref="Retargeting.RetargetContext"/>.
		/// </summary>
		/// <param name="retargetContext">
		/// The retarget context (skeletons, poses, mapping, settings).
		/// </param>
		/// <param name="solverFactory">
		/// The IK solver factory IK passes resolve solvers from. May be
		/// <c>null</c> when no enabled pass uses IK (an IK pass throws when
		/// it runs without a factory).
		/// </param>
		public PassContext(
			RetargetContext retargetContext,
			IKSolverFactory solverFactory)
		{
			Retarget = retargetContext;

			SolverFactory = solverFactory;
		}

		/// <summary>
		/// The retarget context: skeletons, the per-frame source pose, the
		/// output target pose, the mapping profile, and the run settings.
		/// </summary>
		public RetargetContext Retarget { get; }

		/// <summary>
		/// The IK solver factory (see the class remarks on wiring).
		/// </summary>
		public IKSolverFactory SolverFactory { get; }

		/// <summary>
		/// The source track being processed; <c>null</c> for ad-hoc
		/// single-frame application (interactive scrubbing without a
		/// track). Passes that bake curves require it.
		/// </summary>
		public SampledTrack Track { get; set; }

		/// <summary>Index of the frame currently being processed.</summary>
		public int FrameIndex { get; set; }

		/// <summary>
		/// Time of the current frame in seconds
		/// (<c>min(FrameIndex / Track.FrameRate, Track.Duration)</c> when a
		/// track is set).
		/// </summary>
		public float FrameTime { get; set; }

		/// <summary>
		/// Named metrics appended by the passes during this run
		/// (for the validation UI; see <see cref="PassMetrics"/>).
		/// </summary>
		public PassMetrics Metrics { get; } = new PassMetrics();

		/// <summary>
		/// Per-frame dynamic locator world-TR overrides, keyed by locator
		/// id (architecture doc §8.2): passes that adjust dynamic locators
		/// (e.g. <c>GripAlignmentPass</c> writing the weapon's
		/// adjusted world transform) record the result here, and locator
		/// resolution consults these entries FIRST — before any
		/// host-supplied dynamic provider data (the IK passes wire their
		/// <c>Locators.PoseDrivenLocatorResolver</c>
		/// accordingly). Entries persist across frames; the owning pass
		/// rewrites (or removes) its keys every frame it runs.
		/// </summary>
		public Dictionary<string, (Vector3 Position, Quaternion Rotation)> DynamicOverrides { get; }
			= new Dictionary<string, (Vector3 Position, Quaternion Rotation)>();

		/// <summary>
		/// Returns a <see cref="Vector3"/> scratch buffer of at least
		/// <paramref name="length"/>, valid until the context is reused for
		/// a differently shaped request. Owned by the context — do not
		/// retain across frames.
		/// </summary>
		public Vector3[] GetVectorScratch(int length)
		{
			return GetScratch(_vectorScratch, length);
		}

		/// <summary>
		/// Returns a <see cref="Quaternion"/> scratch buffer of at least
		/// <paramref name="length"/>, valid until the context is reused for
		/// a differently shaped request. Owned by the context — do not
		/// retain across frames.
		/// </summary>
		public Quaternion[] GetQuaternionScratch(int length)
		{
			return GetScratch(_quaternionScratch, length);
		}

		/// <summary>
		/// Returns a <see cref="float"/> scratch buffer of at least
		/// <paramref name="length"/>, valid until the context is reused for
		/// a differently shaped request. Owned by the context — do not
		/// retain across frames.
		/// </summary>
		public float[] GetFloatScratch(int length)
		{
			return GetScratch(_floatScratch, length);
		}

		private static T[] GetScratch<T>(List<T[]> pool, int length)
		{
			for (int i = 0; i < pool.Count; i++)
			{
				T[] buffer = pool[i];

				if (buffer.Length >= length)
				{
					return buffer;
				}
			}

			var created = new T[length];

			pool.Add(created);

			return created;
		}
	}
}
