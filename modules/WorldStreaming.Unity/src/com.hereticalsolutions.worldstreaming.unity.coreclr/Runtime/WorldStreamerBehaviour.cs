using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Host-side driver of the streaming core (spec §3, §4.3): owns the
	/// <see cref="DesiredSetComputer"/>, the <see cref="StreamingScheduler"/>
	/// and the region index, collects the registered
	/// <see cref="IStreamingAnchor"/>s, and drives
	/// <see cref="StreamingScheduler.Process(DesiredSetResult)"/> in
	/// <see cref="LateUpdate"/> — AFTER cameras have moved.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Wiring is explicit composition (no service locators): call
	/// <see cref="Configure"/> once with the manifest, loader, adapter and
	/// optional governor/HLOD pieces (or let <see cref="Configure(IStreamingManifest, ICellContentLoader, IAssetInstanceAdapter)"/>
	/// build them from <see cref="Settings"/>). Anchors register via
	/// <see cref="RegisterAnchor"/>; anchor components in children are
	/// picked up automatically on Awake.
	/// </para>
	/// <para>
	/// Floating-origin (spec §11): without an
	/// <see cref="IWorldOffsetProvider"/> the streamer works in global space
	/// (identity). With one, anchor positions are translated by the core.
	/// </para>
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/WorldStreaming/World Streamer")]
	public sealed class WorldStreamerBehaviour : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Budgets and policies applied to the scheduler (and live-updated each pass for the budget fields).")]
		private WorldStreamerSettings settings = new WorldStreamerSettings();

		private readonly List<IStreamingAnchor> anchors =
			new List<IStreamingAnchor>(4);

		private DesiredSetComputer desiredSetComputer;

		private DesiredSetResult desiredSetBuffer;

		private StreamingScheduler scheduler;

		private StreamingIntegrityChecker integrityChecker;

		private ISpatialIndex<StreamingCellId, AABB3, System.Numerics.Vector3> regionIndex;

		private IStreamingManifest manifest;

		private IWorldOffsetProvider offsetProvider;

		private bool configured;

		/// <summary>Serialized budgets/policies (live mirror of the scheduler's budgets).</summary>
		public WorldStreamerSettings Settings => settings;

		/// <summary>True after <see cref="Configure"/> ran successfully.</summary>
		public bool IsConfigured => configured;

		/// <summary>The owned scheduler (null until configured).</summary>
		public StreamingScheduler Scheduler => scheduler;

		/// <summary>The integrity checker (null until configured, and only when diagnostics are enabled).</summary>
		public StreamingIntegrityChecker IntegrityChecker => integrityChecker;

		/// <summary>The manifest (null until configured).</summary>
		public IStreamingManifest Manifest => manifest;

		/// <summary>The registered anchors.</summary>
		public IReadOnlyList<IStreamingAnchor> Anchors => anchors;

		/// <summary>
		/// The latest desired-set result buffer (for debug drawing; null
		/// until the first pass ran).
		/// </summary>
		public DesiredSetResult DesiredSet => desiredSetBuffer;

		private void Awake()
		{
			CollectAnchorsFromChildren();
		}

		/// <summary>
		/// Picks up every <see cref="IStreamingAnchor"/> component in this
		/// behaviour's children (and itself) that is not yet registered.
		/// Called on Awake; safe to call again.
		/// </summary>
		public void CollectAnchorsFromChildren()
		{
			IStreamingAnchor[] found =
				GetComponentsInChildren<IStreamingAnchor>(true);

			for (int i = 0; i < found.Length; i++)
				if (!anchors.Contains(found[i]))
					anchors.Add(found[i]);
		}

		/// <summary>Registers an anchor (idempotent).</summary>
		public void RegisterAnchor(IStreamingAnchor anchor)
		{
			if (anchor == null || anchors.Contains(anchor))
				return;

			anchors.Add(anchor);
		}

		/// <summary>Unregisters an anchor.</summary>
		public bool UnregisterAnchor(IStreamingAnchor anchor)
		{
			return anchors.Remove(anchor);
		}

		/// <summary>
		/// Full wiring: builds the scheduler, region index and (optionally)
		/// the memory governor / HLOD controller from <see cref="Settings"/>,
		/// over the given manifest, loader and adapter.
		/// </summary>
		public StreamingScheduler Configure(
			IStreamingManifest manifest,
			ICellContentLoader loader,
			IAssetInstanceAdapter adapter,
			IWorldOffsetProvider offsetProvider = null)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));
			if (loader == null)
				throw new ArgumentNullException(nameof(loader));
			if (adapter == null)
				throw new ArgumentNullException(nameof(adapter));

			if (settings.ValidateManifestOnConfigure)
			{
				ManifestValidationResult validation =
					StreamingManifestValidator.Validate(manifest);

				if (!validation.IsValid)
				{
					for (int i = 0; i < validation.Issues.Count; i++)
						UnityEngine.Debug.LogWarning(
							$"[WorldStreamerBehaviour] Manifest issue: {validation.Issues[i]}",
							this);
				}
			}

			this.manifest = manifest;
			this.offsetProvider = offsetProvider;

			StreamingBudgets budgets = settings.ToBudgets();

			MemoryGovernor governor =
				settings.UseMemoryGovernor
					? BuildGovernor(manifest)
					: null;

			HlodController hlodController =
				settings.UseHlod
					? BuildHlodController(manifest)
					: null;

			scheduler = new StreamingScheduler(
				manifest,
				loader,
				adapter,
				budgets: budgets,
				memoryGovernor: governor,
				evictionGracePasses: settings.EvictionGracePasses,
				hlodController: hlodController);

			integrityChecker =
				hlodController != null
					? StreamingIntegrityChecker.FromHlodController(
						scheduler,
						manifest,
						adapter,
						hlodController,
						governor)
					: new StreamingIntegrityChecker(
						scheduler,
						manifest,
						adapter,
						governor);

			regionIndex = BuildRegionIndex(manifest);

			desiredSetComputer = new DesiredSetComputer();

			desiredSetBuffer = new DesiredSetResult();

			configured = true;

			return scheduler;
		}

		/// <summary>
		/// Re-wires an already-built scheduler (composition roots that
		/// assembled their own core). The manifest and region index are
		/// rebuilt from the scheduler's manifest.
		/// </summary>
		public void Attach(
			StreamingScheduler scheduler,
			IStreamingManifest manifest,
			StreamingIntegrityChecker integrityChecker = null,
			IWorldOffsetProvider offsetProvider = null)
		{
			this.scheduler =
				scheduler ?? throw new ArgumentNullException(nameof(scheduler));
			this.manifest =
				manifest ?? throw new ArgumentNullException(nameof(manifest));
			this.integrityChecker = integrityChecker;
			this.offsetProvider = offsetProvider;

			regionIndex = BuildRegionIndex(manifest);

			desiredSetComputer = new DesiredSetComputer();

			desiredSetBuffer = new DesiredSetResult();

			configured = true;
		}

		private void LateUpdate()
		{
			if (!configured || scheduler == null)
				return;

			if (anchors.Count == 0)
				CollectAnchorsFromChildren();

			// Live-apply the budget fields (the inspector is authoritative
			// while playing).
			settings.ApplyTo(scheduler.Budgets);

			scheduler.Process(
				anchors,
				offsetProvider,
				regionIndex,
				desiredSetComputer,
				desiredSetBuffer);

			if (settings.IntegrityCheckEveryPass && integrityChecker != null)
			{
				IntegrityReport report = integrityChecker.Check();

				if (!report.IsBalanced)
				{
					UnityEngine.Debug.LogError(
						$"[WorldStreamerBehaviour] Integrity imbalance: heldHandles={report.HeldHandles} residents={report.ResidentCells} presented={report.PresentedInstances} reserved={report.TotalReservedBytes} estimated={report.SumOfResidentEstimates}",
						this);
				}
			}
		}

		private MemoryGovernor BuildGovernor(IStreamingManifest manifest)
		{
			long ceiling = settings.MemoryCeilingBytes;

			if (ceiling <= 0)
			{
				ceiling = 0;

				foreach (StreamingCellDescriptor descriptor in manifest.All)
					ceiling += descriptor.EstimatedBytes;

				if (ceiling <= 0)
					ceiling = long.MaxValue;
			}

			return new MemoryGovernor(
				ceiling,
				headroomFactor: settings.MemoryHeadroomFactor);
		}

		private HlodController BuildHlodController(IStreamingManifest manifest)
		{
			var pyramid = new HlodPyramid(manifest);

			float[] thresholds = settings.HlodDistanceThresholds;

			if (thresholds == null || thresholds.Length == 0)
				thresholds = new float[] { 100f };

			var metric = new DistanceBandsLodMetric(thresholds);

			return new HlodController(
				pyramid,
				metric,
				settings.HlodTransition,
				settings.HlodHysteresis,
				settings.HlodTransitionTimeoutPasses);
		}

		private ISpatialIndex<StreamingCellId, AABB3, System.Numerics.Vector3> BuildRegionIndex(
			IStreamingManifest manifest)
		{
			if (manifest is StreamingManifest concrete)
				return concrete.BuildRegionIndex(settings.RegionIndexBackend);

			return manifest.BuildRegionIndex();
		}
	}
}
