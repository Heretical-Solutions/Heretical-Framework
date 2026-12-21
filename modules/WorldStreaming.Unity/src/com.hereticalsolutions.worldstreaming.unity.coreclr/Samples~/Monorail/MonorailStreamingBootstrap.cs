using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity.Samples
{
	/// <summary>
	/// Minimal Monorail sample rig (spec §3 sample driver): a
	/// circular-orbit camera over a procedurally generated placeholder grid
	/// world, streamed through the direct-prefab backend — demonstrating
	/// streaming around a moving camera with an in-memory baked manifest.
	/// The full Monorail harness (real world, AP3 archives) is out of scope for this sample.
	/// </summary>
	/// <remarks>
	/// Composition (all self-contained): the generator builds the world,
	/// manifest and registry in Awake; the streamer is configured with the
	/// direct-prefab loader and a pooled GameObject adapter; the camera
	/// orbits via <see cref="MonorailCameraMover"/> and is registered as a
	/// <see cref="CameraStreamingAnchor"/>.
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/WorldStreaming/Samples/Monorail Streaming Bootstrap")]
	public sealed class MonorailStreamingBootstrap : MonoBehaviour
	{
		[Header("World")]

		[SerializeField]
		[Tooltip("The procedural placeholder world generator.")]
		private MonorailSampleWorldGenerator worldGenerator;

		[Header("Streaming")]

		[SerializeField]
		[Tooltip("The streamer driving the sample.")]
		private WorldStreamerBehaviour streamer;

		[SerializeField]
		[Tooltip("The orbiting camera (a CameraStreamingAnchor is added when missing).")]
		private Camera sampleCamera;

		[Header("Camera anchor")]

		[SerializeField]
		[Tooltip("Load radius (world units) for the sample camera anchor.")]
		private float loadRadius = 70f;

		[SerializeField]
		[Tooltip("Unload hysteresis radius (world units).")]
		private float unloadRadius = 100f;

		[SerializeField]
		[Tooltip("Near-radius safety bubble (world units).")]
		private float nearRadius = 12f;

		private DirectPrefabCellLoader loader;

		private GameObjectInstancePool instancePool;

		private GameObjectInstanceAdapter adapter;

		private StreamingScheduler scheduler;

		/// <summary>The wired scheduler (null until Start ran).</summary>
		public StreamingScheduler Scheduler => scheduler;

		/// <summary>The direct-prefab loader driving the sample.</summary>
		public DirectPrefabCellLoader Loader => loader;

		private void Awake()
		{
			if (worldGenerator == null)
				worldGenerator = GetComponentInChildren<MonorailSampleWorldGenerator>(true);

			if (streamer == null)
				streamer = GetComponentInChildren<WorldStreamerBehaviour>(true);

			if (sampleCamera == null)
				sampleCamera = GetComponentInChildren<Camera>(true);
		}

		private void Start()
		{
			if (worldGenerator == null || streamer == null || sampleCamera == null)
			{
				UnityEngine.Debug.LogError(
					"[MonorailStreamingBootstrap] Missing wiring: worldGenerator, streamer and sampleCamera are required (children are auto-discovered when null)",
					this);

				enabled = false;
				return;
			}

			worldGenerator.Generate();

			loader = new DirectPrefabCellLoader(worldGenerator.Registry);

			var poolRoot = new GameObject("_MonorailInstancePool").transform;
			poolRoot.SetParent(transform, false);
			poolRoot.gameObject.SetActive(false);

			instancePool = new GameObjectInstancePool(poolRoot);

			adapter = new GameObjectInstanceAdapter(instancePool);

			scheduler = streamer.Configure(
				worldGenerator.Manifest,
				loader,
				adapter);

			// Anchor: reuse an existing CameraStreamingAnchor when present,
			// otherwise add one with the sample radii.
			CameraStreamingAnchor anchor =
				sampleCamera.GetComponent<CameraStreamingAnchor>();

			if (anchor == null)
				anchor = sampleCamera.gameObject.AddComponent<CameraStreamingAnchor>();

			anchor.ConfigureRadii(nearRadius, loadRadius, unloadRadius);

			streamer.RegisterAnchor(anchor);
		}

		private void OnDestroy()
		{
			adapter?.Shutdown();
		}
	}
}
