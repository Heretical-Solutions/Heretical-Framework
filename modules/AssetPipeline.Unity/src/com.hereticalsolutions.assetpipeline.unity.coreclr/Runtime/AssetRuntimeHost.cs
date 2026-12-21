using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Processing;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Runtime;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// The Unity-side composition root for the asset pipeline (spec §8): a
	/// MonoBehaviour that owns an <see cref="AssetRuntime"/>, ticks its async
	/// completion pump per frame, mounts the archives listed in the inspector,
	/// and exposes mount/acquire/scene-instantiation to gameplay code.
	///
	/// <para>Wiring (Awake): the runtime is created, the DTO payload
	/// deserializers and the Unity materializers are registered for the four
	/// baked DTO type tags (mesh/material/texture/scene), then every entry of
	/// <see cref="ArchivePaths"/> is mounted. Override
	/// <see cref="RegisterServices"/> to add custom deserializers/materializers
	/// before the inspector archives mount.</para>
	///
	/// <para>Lifetime: the host disposes the archives it mounted (and owns) on
	/// <c>OnDestroy</c>. The runtime itself is a POCO and is abandoned to the
	/// GC; outstanding leases a caller failed to release keep their payloads
	/// alive — by then the manager is unreachable, so the leak is caller-shaped,
	/// not host-shaped.</para>
	/// </summary>
	public class AssetRuntimeHost : MonoBehaviour
	{
		/// <summary>
		/// One inspector row: a baked archive path plus its mount priority
		/// (higher wins same-name resolution). Paths may be absolute or relative
		/// to the project folder.
		/// </summary>
		[System.Serializable]
		public sealed class ArchiveMount
		{
			[Tooltip("Path to the baked archive (absolute, or relative to the project folder).")]
			public string Path;

			[Tooltip("Mount priority; higher wins same-name resolution.")]
			public int Priority;
		}

		[Header("Runtime")]

		[Tooltip("Content root that OSLink payloads resolve against (AssetRuntimeSettings.ContentRoot). Leave empty to disable OS links.")]
		[SerializeField]
		private string _contentRoot = null;

		[Header("Archives (mounted on Awake, in order)")]

		[SerializeField]
		private ArchiveMount[] _archivePaths = new ArchiveMount[0];

		private AssetRuntime _runtime;

		private readonly List<IAssetArchive> _mountedArchives = new List<IAssetArchive>();

		/// <summary>
		/// The runtime this host owns. Null before <c>Awake</c>.
		/// </summary>
		public IAssetRuntime Runtime
		{
			get { return _runtime; }
		}

		/// <summary>Number of archives currently mounted through this host.</summary>
		public int MountedCount
		{
			get { return _mountedArchives.Count; }
		}

		/// <summary>
		/// Creates and wires the runtime, then mounts the inspector archives.
		/// </summary>
		protected virtual void Awake()
		{
			_runtime = new AssetRuntime(
				new AssetRuntimeSettings
				{
					ContentRoot = string.IsNullOrEmpty(_contentRoot) ? null : _contentRoot,
				});

			RegisterServices(_runtime);

			for (int i = 0; i < _archivePaths.Length; i++)
			{
				ArchiveMount mount = _archivePaths[i];

				if (mount == null || string.IsNullOrEmpty(mount.Path))
					continue;

				MountArchive(mount.Path, mount.Priority);
			}
		}

		/// <summary>
		/// Registers the payload deserializers and materializers (spec §4.4).
		/// The DTO deserializer handles every baked DTO type tag; each Unity
		/// materializer converts its DTO into the engine product. Override to
		/// add custom tags — call the base implementation first.
		/// </summary>
		protected virtual void RegisterServices(IAssetRuntime runtime)
		{
			// Payload deserializers: DTO type tags → typed DTOs.
			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Mesh),
				DtoPayloadDeserializer.Instance);

			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Material),
				DtoPayloadDeserializer.Instance);

			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Texture),
				DtoPayloadDeserializer.Instance);

			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Scene),
				DtoPayloadDeserializer.Instance);

			// Materializers: DTO → engine object (spec §4.4). Engine objects are
			// always materialized on the main thread — the runtime's hook runs
			// on the ticking thread after deserialization.
			runtime.RegisterMaterializer<IMeshDto, Mesh>(new MeshMaterializer());
			runtime.RegisterMaterializer<IMaterialDto, Material>(new MaterialMaterializer());
			runtime.RegisterMaterializer<ITextureDto, Texture2D>(new TextureMaterializer());
			runtime.RegisterMaterializer<ISceneDto, GameObject>(new SceneMaterializer());
		}

		/// <summary>
		/// Ticks the runtime's async completion pump (spec §4.3: completions are
		/// marshalled through a posted-callback pump the host ticks per frame).
		/// </summary>
		protected virtual void Update()
		{
			_runtime.TickAsyncCompletions();
		}

		/// <summary>
		/// Disposes the archives this host mounted. Outstanding caller leases are
		/// not force-released — they keep their payloads alive by design.
		/// </summary>
		protected virtual void OnDestroy()
		{
			for (int i = _mountedArchives.Count - 1; i >= 0; i--)
				_mountedArchives[i].Dispose();

			_mountedArchives.Clear();

			_runtime = null;
		}

		/// <summary>
		/// Opens and mounts a baked archive file. The host owns the opened
		/// archive and disposes it on destroy. Returns false (with a logged
		/// error) when the file does not exist or the mount is rejected.
		/// </summary>
		public bool MountArchive(string path, int priority = 0)
		{
			if (_runtime == null)
			{
				Debug.LogError("[AssetPipeline] MountArchive called before Awake.");
				return false;
			}

			string resolvedPath = ResolvePath(path);

			if (!System.IO.File.Exists(resolvedPath))
			{
				Debug.LogError(
					"[AssetPipeline] Archive not found: '" + path + "' (resolved: '" + resolvedPath + "').");

				return false;
			}

			IAssetArchive archive = new FileArchiveSource().Open(ArchiveLocator.FromFile(resolvedPath));

			bool mounted;

			try
			{
				mounted = _runtime.Mount(archive, priority);
			}
			catch (AssetMountException exception)
			{
				Debug.LogError(
					"[AssetPipeline] Mount of '" + path + "' rejected: " + exception.Message);

				archive.Dispose();

				return false;
			}

			if (!mounted)
			{
				Debug.LogWarning("[AssetPipeline] Archive '" + path + "' was already mounted.");

				archive.Dispose();

				return false;
			}

			_mountedArchives.Add(archive);

			return true;
		}

		/// <summary>
		/// Mounts an already-open archive (ownership stays with the caller; the
		/// host does not dispose it). Thin pass-through to the runtime.
		/// </summary>
		public bool Mount(IAssetArchive archive, int priority = 0)
		{
			return _runtime.Mount(archive, priority);
		}

		/// <summary>
		/// Acquires a typed lease by name (chainlink-aware). Pass-through to the
		/// runtime.
		/// </summary>
		public IAssetRef<T> Acquire<T>(string name)
		{
			return _runtime.Acquire<T>(name);
		}

		/// <summary>
		/// Starts an async acquire by name. Completion is marshalled through the
		/// host's per-frame pump (<see cref="Update"/>), so
		/// <see cref="IAsyncAssetRef{T}.IsCompleted"/> flips on the main thread.
		/// </summary>
		public IAsyncAssetRef<T> AcquireAsync<T>(string name)
		{
			return _runtime.AcquireAsync<T>(name);
		}

		/// <summary>
		/// Instantiates a baked scene by name: acquires the scene through the
		/// runtime (which materializes the GameObject hierarchy through the
		/// <see cref="SceneMaterializer"/> — meshes/materials resolved through
		/// the manager, never deserialized directly), tracks the scene lease on
		/// the instantiated root, and returns it. Destroying the root releases
		/// every lease. Returns null when the scene is not registered.
		/// </summary>
		public GameObject InstantiateScene(string sceneName, Transform parent = null)
		{
			IAssetRef<GameObject> sceneRef = _runtime.Acquire<GameObject>(sceneName);

			if (sceneRef == null)
			{
				Debug.LogError(
					"[AssetPipeline] Scene '" + sceneName + "' is not registered (mounted).");

				return null;
			}

			GameObject root = sceneRef.Value;

			// Hand the scene lease to the root's tracker so the hierarchy holds
			// every payload it uses (its own product lease plus the mesh /
			// material leases the scene materializer tracked).
			GameObjectAssetRefTracker tracker =
				root.GetComponent<GameObjectAssetRefTracker>();

			if (tracker == null)
				tracker = root.AddComponent<GameObjectAssetRefTracker>();

			tracker.Track(sceneRef);

			if (parent != null)
				root.transform.SetParent(parent, false);

			return root;
		}

		/// <summary>
		/// Starts an async scene instantiation. The callback fires on the main
		/// thread (from the host's pump) with the instantiated root, or null
		/// when the scene is not registered or the acquire faulted. The
		/// returned handle owns the lease until the callback transfers it to
		/// the root's tracker.
		/// </summary>
		public IAsyncAssetRef<GameObject> InstantiateSceneAsync(
			string sceneName,
			System.Action<GameObject> onCompleted,
			Transform parent = null)
		{
			IAsyncAssetRef<GameObject> handle = _runtime.AcquireAsync<GameObject>(sceneName);

			if (handle == null)
			{
				if (onCompleted != null)
					onCompleted(null);

				return null;
			}

			QueueSceneCompletion(handle, onCompleted, parent);

			return handle;
		}

		private void QueueSceneCompletion(
			IAsyncAssetRef<GameObject> handle,
			System.Action<GameObject> onCompleted,
			Transform parent)
		{
			StartCoroutine(WaitAndComplete(handle, onCompleted, parent));
		}

		private System.Collections.IEnumerator WaitAndComplete(
			IAsyncAssetRef<GameObject> handle,
			System.Action<GameObject> onCompleted,
			Transform parent)
		{
			// The pump (Update) flips IsCompleted; this coroutine observes it on
			// the main thread one frame later at the latest.
			while (!handle.IsCompleted && !handle.IsCanceled && handle.Error == null)
				yield return null;

			GameObject root = null;

			if (handle.IsCompleted)
			{
				IAssetRef<GameObject> sceneRef = handle.Result();

				root = sceneRef.Value;

				GameObjectAssetRefTracker tracker =
					root.GetComponent<GameObjectAssetRefTracker>();

				if (tracker == null)
					tracker = root.AddComponent<GameObjectAssetRefTracker>();

				tracker.Track(sceneRef);

				if (parent != null)
					root.transform.SetParent(parent, false);
			}
			else
			{
				Debug.LogError(
					"[AssetPipeline] Async scene instantiation failed for '"
					+ (handle.Guid.ToString("N")) + "': "
					+ (handle.Error != null ? handle.Error.Message : "cancelled."));

				handle.Dispose();
			}

			if (onCompleted != null)
				onCompleted(root);
		}

		private static string ResolvePath(string path)
		{
			if (System.IO.Path.IsPathRooted(path))
				return path;

			// Relative paths resolve against the project folder (the current
			// directory for both the editor and play-mode tests).
			return System.IO.Path.GetFullPath(path);
		}
	}
}
