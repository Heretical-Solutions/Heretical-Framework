using System.Collections.Generic;
using System.IO;

using UnityEngine;

using HereticalSolutions.AssetPipeline;
using HereticalSolutions.AssetPipeline.Unity;

using HereticalSolutions.WorldStreaming;
using HereticalSolutions.WorldStreaming.Unity;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Runtime bootstrap of the monorail streaming scene: loads the baked
	/// manifest (<c>Assets/Streaming/monorail.manifest.json</c>), regenerates
	/// the deterministic level plan (same seed — used for the placement
	/// transform table, the loop waypoints and the guid map), wires the
	/// <see cref="MonorailRuntimeCellLoader"/> +
	/// <see cref="MonorailPlacedInstanceAdapter"/> backend into the
	/// <see cref="WorldStreamerBehaviour"/>, registers the camera anchor and
	/// starts the monorail ride. One click on the built scene boots straight
	/// into streaming.
	/// </summary>
	/// <remarks>
	/// The shared vertex-color material is created here from the sample's
	/// <c>Heretical/Samples/VertexColorUnlit</c> shader (MeshDto colors →
	/// <c>Mesh.colors</c> via the framework's mesh materializer; the shader
	/// multiplies them straight through). The baked per-asset material
	/// products are deliberately not acquired — every mesh in the sample
	/// shares the one unlit vertex-color look.
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/Samples/Monorail Streaming Rig")]
	public sealed class MonorailStreamingRig : MonoBehaviour
	{
		[Header("Wiring")]

		[SerializeField]
		[Tooltip("Asset runtime host mounting the five baked .ap3 archives.")]
		private AssetRuntimeHost host;

		[SerializeField]
		[Tooltip("The world streamer to configure.")]
		private WorldStreamerBehaviour streamer;

		[SerializeField]
		[Tooltip("Follow camera (carries the streaming anchor).")]
		private Camera followCamera;

		[SerializeField]
		[Tooltip("The monorail loop driver.")]
		private MonorailLoopDriver driver;

		[SerializeField]
		[Tooltip("Active-world root (presented instances are parented here).")]
		private Transform worldRoot;

		[SerializeField]
		[Tooltip("Inactive pool root (hidden instances are parked here).")]
		private Transform poolRoot;

		[Header("Data")]

		[SerializeField]
		[Tooltip("Project-relative path of the baked streaming manifest.")]
		private string manifestPath = "Assets/Streaming/monorail.manifest.json";

		[SerializeField]
		[Tooltip("Project-relative raw folder holding the tracked .fbx sources (guid sidecars).")]
		private string rawFolder = "Assets/Games/Samples/World streaming monorail sample/Assets/Raw";

		[Header("Anchor radii (meters)")]

		[SerializeField]
		private float nearRadius = 24f;

		[SerializeField]
		private float loadRadius = 96f;

		[SerializeField]
		private float unloadRadius = 160f;

		private MonorailRuntimeCellLoader loader;

		private MonorailPlacedInstanceAdapter adapter;

		private IAssetRef<Mesh> carMeshLease;

		private Material vertexColorMaterial;

		/// <summary>The configured streamer.</summary>
		public WorldStreamerBehaviour Streamer
		{
			get { return streamer; }
		}

		/// <summary>The loader (null until Start).</summary>
		public MonorailRuntimeCellLoader Loader
		{
			get { return loader; }
		}

		/// <summary>The presenter (null until Start).</summary>
		public MonorailPlacedInstanceAdapter Adapter
		{
			get { return adapter; }
		}

		/// <summary>The assembled level plan (null until Start).</summary>
		public MonorailLevelPlan Plan { get; private set; }

		/// <summary>
		/// Programmatic wiring (used by the scene factory and the PlayMode
		/// smoke test; the inspector path keeps using the serialized fields).
		/// </summary>
		public void Wire(
			AssetRuntimeHost host,
			WorldStreamerBehaviour streamer,
			Camera followCamera,
			MonorailLoopDriver driver,
			Transform worldRoot,
			Transform poolRoot)
		{
			this.host = host;
			this.streamer = streamer;
			this.followCamera = followCamera;
			this.driver = driver;
			this.worldRoot = worldRoot;
			this.poolRoot = poolRoot;
		}

		private void Start()
		{
			if (host == null || streamer == null || followCamera == null
				|| driver == null || worldRoot == null || poolRoot == null)
			{
				Debug.LogError(
					"[MonorailStreamingRig] Missing wiring (host, streamer, followCamera, driver, worldRoot, poolRoot are required).");

				enabled = false;

				return;
			}

			if (!File.Exists(manifestPath))
			{
				Debug.LogError(
					"[MonorailStreamingRig] Manifest not found: '" + manifestPath
					+ "' — run Heretical/Samples/World Streaming Monorail/Bake Streaming Manifest first.");

				enabled = false;

				return;
			}

			if (host.Runtime == null)
			{
				Debug.LogError(
					"[MonorailStreamingRig] Asset runtime is null — the host must Awake before this Start (script order is fine in practice; check the archives mounted).");

				enabled = false;

				return;
			}

			// ---- deterministic plan + product keys ----

			Dictionary<string, System.Guid> productGuids =
				MonorailLevelLayout.ReadMeshProductGuids(rawFolder);

			Plan = MonorailLevelLayout.Generate(rawFolder, productGuids);

			MonorailPlacementTable placements = MonorailPlacementTable.Build(
				Plan,
				(variant, lod) => productGuids[
					"/" + variant + ".lod" + lod.ToString(System.Globalization.CultureInfo.InvariantCulture)]
					.ToString("D"));

			// ---- shared vertex-color material ----

			Shader shader = Shader.Find("Heretical/Samples/VertexColorUnlit");

			if (shader == null)
			{
				Debug.LogWarning(
					"[MonorailStreamingRig] Shader 'Heretical/Samples/VertexColorUnlit' not found — falling back to 'Universal Render Pipeline/Unlit' (vertex colors will NOT show).");

				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}

			vertexColorMaterial = new Material(shader)
			{
				name = "MonorailVertexColor",
			};

			// ---- streaming backend ----

			loader = new MonorailRuntimeCellLoader(host.Runtime);

			adapter = new MonorailPlacedInstanceAdapter(
				worldRoot,
				poolRoot,
				vertexColorMaterial,
				placements);

			string json = File.ReadAllText(manifestPath);

			StreamingManifest manifest = StreamingManifestSerializer.Deserialize(json);

			streamer.Configure(manifest, loader, adapter);

			// ---- anchor on the follow camera ----

			CameraStreamingAnchor anchor = followCamera.GetComponent<CameraStreamingAnchor>();

			if (anchor == null)
				anchor = followCamera.gameObject.AddComponent<CameraStreamingAnchor>();

			anchor.ConfigureRadii(nearRadius, loadRadius, unloadRadius);

			streamer.RegisterAnchor(anchor);

			// ---- the monorail car (mesh from the monorail archive) ----

			System.Guid carGuid = productGuids["/monorail_car.lod0"];

			carMeshLease = host.Runtime.Acquire<Mesh>(carGuid);

			if (carMeshLease != null && driver.CarRoot != null)
			{
				var car = new GameObject("MonorailCar");

				car.transform.SetParent(driver.CarRoot, false);

				car.transform.localPosition = Vector3.zero;

				MeshFilter filter = car.AddComponent<MeshFilter>();

				filter.sharedMesh = carMeshLease.Value;

				MeshRenderer renderer = car.AddComponent<MeshRenderer>();

				renderer.sharedMaterial = vertexColorMaterial;
			}
			else
			{
				Debug.LogWarning(
					"[MonorailStreamingRig] Could not acquire the monorail car mesh — is monorail.ap3 mounted?");
			}

			driver.Configure(Plan);

			Debug.Log(
				"[MonorailStreamingRig] Streaming online: " + manifest.CellCount
				+ " cells, " + Plan.Placements.Length + " placements, loop "
				+ driver.TotalLength.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)
				+ " m.");
		}

		private void OnDestroy()
		{
			adapter?.Shutdown();

			carMeshLease?.Dispose();

			if (vertexColorMaterial != null)
			{
				if (Application.isPlaying)
					Destroy(vertexColorMaterial);
				else
					DestroyImmediate(vertexColorMaterial);
			}
		}
	}
}
