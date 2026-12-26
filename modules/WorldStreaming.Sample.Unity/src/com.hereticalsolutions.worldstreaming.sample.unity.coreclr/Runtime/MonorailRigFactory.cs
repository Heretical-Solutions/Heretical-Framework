using UnityEngine;

using HereticalSolutions.AssetPipeline.Unity;

using HereticalSolutions.WorldStreaming;
using HereticalSolutions.WorldStreaming.Unity;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Programmatic construction of the monorail streaming scene's object
	/// graph — shared by the editor scene builder (which then saves
	/// <c>Scenes/Monorail.unity</c>) and the PlayMode smoke test (which
	/// builds the same rig in-memory). No editor APIs; safe in play mode.
	/// </summary>
	public static class MonorailRigFactory
	{
		/// <summary>Project-relative paths of the five baked archives.</summary>
		public static readonly string[] ArchivePaths =
		{
			"Assets/Games/Samples/World streaming monorail sample/Assets/Baked/houses.ap3",
			"Assets/Games/Samples/World streaming monorail sample/Assets/Baked/trees.ap3",
			"Assets/Games/Samples/World streaming monorail sample/Assets/Baked/roads.ap3",
			"Assets/Games/Samples/World streaming monorail sample/Assets/Baked/landmarks.ap3",
			"Assets/Games/Samples/World streaming monorail sample/Assets/Baked/monorail.ap3",
		};

		/// <summary>Result handles of <see cref="Build"/>.</summary>
		public sealed class Rig
		{
			public GameObject Root;

			public AssetRuntimeHost Host;

			public WorldStreamerBehaviour Streamer;

			public MonorailStreamingRig Bootstrap;

			public MonorailLoopDriver Driver;

			public Camera Camera;
		}

		/// <summary>
		/// Builds the full rig under one inactive-to-be root: asset runtime
		/// host (5 archives), world streamer + bootstrap, follow camera with
		/// streaming anchor, car root + driver, world/pool roots, a
		/// directional light and a static ground plane.
		/// </summary>
		public static Rig Build()
		{
			var rig = new Rig();

			var root = new GameObject("MonorailStreamingSample");

			rig.Root = root;

			// ---- asset runtime host ----
			// Created INACTIVE: AddComponent fires Awake immediately in play
			// mode, and the host mounts its archives in Awake — so the
			// archive paths must be set before activation.
			var hostObject = new GameObject("AssetRuntimeHost");

			hostObject.transform.SetParent(root.transform, false);

			hostObject.SetActive(false);

			rig.Host = hostObject.AddComponent<AssetRuntimeHost>();

			ConfigureArchives(rig.Host);

			hostObject.SetActive(true);

			// ---- world + pool roots ----

			var worldRoot = new GameObject("StreamedWorld");

			worldRoot.transform.SetParent(root.transform, false);

			var poolRoot = new GameObject("InstancePool");

			poolRoot.transform.SetParent(root.transform, false);

			poolRoot.SetActive(false);

			// ---- streamer ----

			var streamerObject = new GameObject("WorldStreamer");

			streamerObject.transform.SetParent(root.transform, false);

			rig.Streamer = streamerObject.AddComponent<WorldStreamerBehaviour>();

			WorldStreamerSettings settings = rig.Streamer.Settings;

			settings.MaxOpsStartedPerPass = 8;
			settings.MaxInFlight = 8;
			settings.MaxNewBytesPerPass = 64L * 1024L * 1024L;
			settings.MaxMainThreadMsPerPass = 4f;
			settings.UseMemoryGovernor = true;
			settings.MemoryCeilingBytes = 32L * 1024L * 1024L;
			settings.MemoryHeadroomFactor = 0.9f;
			settings.EvictionGracePasses = 2;
			settings.UseHlod = true;
			settings.HlodTransition = HlodTransitionMode.ChildrenFirst;
			settings.HlodHysteresis = 0.1f;
			settings.HlodTransitionTimeoutPasses = 60;

			// LOD bands tuned to the 16 m chunk layout (documented on
			// MonorailLevelLayout.Lod0Distance): full detail inside ~3 chunks,
			// 32 m HLOD tiles to ~9 chunks, 64 m tiles beyond.
			settings.HlodDistanceThresholds = new float[]
			{
				MonorailLevelLayout.Lod0Distance,
				MonorailLevelLayout.Lod1Distance,
			};

			settings.RegionIndexBackend = StreamingRegionIndexBackend.StaticBVH;
			settings.ValidateManifestOnConfigure = true;

			// ---- camera + anchor ----

			var cameraObject = new GameObject("FollowCamera");

			cameraObject.transform.SetParent(root.transform, false);

			rig.Camera = cameraObject.AddComponent<Camera>();

			rig.Camera.fieldOfView = 55f;

			rig.Camera.nearClipPlane = 0.3f;

			rig.Camera.farClipPlane = 800f;

			cameraObject.tag = "MainCamera";

			cameraObject.AddComponent<CameraStreamingAnchor>();

			// ---- monorail car + driver ----

			var carRoot = new GameObject("MonorailCarRoot");

			carRoot.transform.SetParent(root.transform, false);

			rig.Driver = carRoot.AddComponent<MonorailLoopDriver>();

			rig.Driver.CarRoot = carRoot.transform;

			rig.Driver.FollowCamera = rig.Camera;

			// ---- bootstrap ----

			rig.Bootstrap = streamerObject.AddComponent<MonorailStreamingRig>();

			rig.Bootstrap.Wire(
				rig.Host,
				rig.Streamer,
				rig.Camera,
				rig.Driver,
				worldRoot.transform,
				poolRoot.transform);

			// ---- light ----

			var lightObject = new GameObject("Directional Light");

			lightObject.transform.SetParent(root.transform, false);

			Light light = lightObject.AddComponent<Light>();

			light.type = LightType.Directional;

			light.intensity = 1.1f;

			lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

			// ---- ground pad (visual anchor under the city) ----

			GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);

			ground.name = "Ground";

			ground.transform.SetParent(root.transform, false);

			// Unity's plane primitive is 10×10 m at scale 1.
			ground.transform.localScale = new Vector3(54f, 1f, 54f);

			ground.transform.localPosition = new Vector3(0f, -0.05f, 0f);

			return rig;
		}

		private static void ConfigureArchives(AssetRuntimeHost host)
		{
			// The host's archive list is a serialized private array — set it
			// through reflection so the same factory works in play mode (no
			// SerializedObject available outside the editor).
			System.Reflection.FieldInfo field = typeof(AssetRuntimeHost).GetField(
				"_archivePaths",
				System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

			if (field == null)
			{
				Debug.LogError("[MonorailRigFactory] AssetRuntimeHost._archivePaths not found.");

				return;
			}

			var mountType = typeof(AssetRuntimeHost).GetNestedType(
				"ArchiveMount",
				System.Reflection.BindingFlags.Public);

			System.Array mounts = System.Array.CreateInstance(mountType, ArchivePaths.Length);

			System.Reflection.FieldInfo pathField = mountType.GetField("Path");

			System.Reflection.FieldInfo priorityField = mountType.GetField("Priority");

			for (int i = 0; i < ArchivePaths.Length; i++)
			{
				object mount = System.Activator.CreateInstance(mountType);

				pathField.SetValue(mount, ArchivePaths[i]);

				priorityField.SetValue(mount, 0);

				mounts.SetValue(mount, i);
			}

			field.SetValue(host, mounts);
		}
	}
}
