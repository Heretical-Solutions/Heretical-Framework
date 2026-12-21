using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Inspector-facing budgets and policies for
	/// <see cref="WorldStreamerBehaviour"/>. Serialized mirror of the POCO
	/// <see cref="StreamingBudgets"/> / governor / HLOD knobs; applied when
	/// the streamer is configured (and live-updated for the budgets).
	/// </summary>
	[System.Serializable]
	public sealed class WorldStreamerSettings
	{
		[Header("Hard budgets (spec §4.3)")]

		[Tooltip("Hard cap on ops STARTED per pass.")]
		[Min(1)]
		public int MaxOpsStartedPerPass = 8;

		[Tooltip("Hard cap on simultaneously in-flight ops.")]
		[Min(1)]
		public int MaxInFlight = 8;

		[Tooltip("Hard cap on new reserved bytes per pass.")]
		[Min(0)]
		public long MaxNewBytesPerPass = 64L * 1024L * 1024L;

		[Tooltip("Soft cap on main-thread milliseconds per pass; checked BEFORE starting each op.")]
		[Min(0f)]
		public float MaxMainThreadMsPerPass = 2f;

		[Header("Memory governor (spec §4.6)")]

		[Tooltip("Enable the memory governor. When disabled the streamer is unbounded (grace-timer eviction only).")]
		public bool UseMemoryGovernor = true;

		[Tooltip("Memory ceiling in bytes. Values <= 0 fall back to the manifest's total estimated cost.")]
		public long MemoryCeilingBytes = 0;

		[Tooltip("Eviction headroom target: evict until CurrentBytes <= ceiling x headroom.")]
		[Range(0.1f, 1f)]
		public float MemoryHeadroomFactor = 0.9f;

		[Header("Eviction")]

		[Tooltip("Consecutive-passes eviction grace (grace timer, spec §4.3 step 6): a resident survives exactly this many consecutive undesired passes.")]
		[Min(0)]
		public int EvictionGracePasses = 2;

		[Header("HLOD (spec §4.4)")]

		[Tooltip("Attach an HLOD controller built from the manifest's ParentId pyramid.")]
		public bool UseHlod = false;

		[Tooltip("Representation-swap discipline: children-first (crossfade-friendly) or proxy-first (memory-tight platforms).")]
		public HlodTransitionMode HlodTransition = HlodTransitionMode.ChildrenFirst;

		[Tooltip("Band hysteresis factor applied in both directions (promotion crosses the coarser band by 1+h, demotion the finer one by 1-h).")]
		[Min(0f)]
		public float HlodHysteresis = 0.1f;

		[Tooltip("Passes an HLOD transition may stay in flight before it is forced to complete.")]
		[Min(1)]
		public int HlodTransitionTimeoutPasses = 60;

		[Tooltip("Distance-band thresholds (world units, ascending) for the distance LOD metric. Empty defaults to a single 100-unit band.")]
		public float[] HlodDistanceThresholds = new float[0];

		[Header("Region index")]

		[Tooltip("Spatial-index backend over cell bounds: loose octree for dynamic worlds, static BVH for baked immutable manifests.")]
		public StreamingRegionIndexBackend RegionIndexBackend = StreamingRegionIndexBackend.LooseOctree;

		[Header("Diagnostics (spec §8)")]

		[Tooltip("Validate the manifest at configuration and log every issue.")]
		public bool ValidateManifestOnConfigure = true;

		[Tooltip("Run the integrity checker after every pass and log imbalances loudly (dev builds).")]
		public bool IntegrityCheckEveryPass = false;

		/// <summary>Applies the budget fields to a live budgets object.</summary>
		public void ApplyTo(StreamingBudgets budgets)
		{
			budgets.MaxOpsStartedPerPass = MaxOpsStartedPerPass;
			budgets.MaxInFlight = MaxInFlight;
			budgets.MaxNewBytesPerPass = MaxNewBytesPerPass;
			budgets.MaxMainThreadMsPerPass = MaxMainThreadMsPerPass;
		}

		/// <summary>Builds a budgets object from the serialized values.</summary>
		public StreamingBudgets ToBudgets()
		{
			var budgets = new StreamingBudgets();
			ApplyTo(budgets);
			return budgets;
		}
	}
}
