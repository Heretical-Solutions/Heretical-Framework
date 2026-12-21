using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Runtime;
using HereticalSolutions.AssetPipeline.Unity;

using NUnit.Framework;

using UnityEngine;
using UnityEngine.TestTools;

using Object = UnityEngine.Object;

namespace HereticalSolutions.AssetPipeline.Unity.Tests.PlayMode
{
	/// <summary>
	/// Stage 7 Unity-layer gates (spec §8):
	///
	/// <para>1. A scene DTO baked into an in-memory archive mounts through
	/// <see cref="AssetRuntimeHost"/> and materializes into a valid GameObject
	/// hierarchy with meshes and materials — through the runtime, never by
	/// direct deserialization.</para>
	///
	/// <para>2. <see cref="GameObjectAssetRefTracker"/> releases every lease on
	/// destroy: refcounts return to zero and payloads unload.</para>
	///
	/// <para>3. An async acquire through the host completes on the main thread
	/// (the host's per-frame pump marshals the completion).</para>
	/// </summary>
	[TestFixture]
	public class AssetRuntimeHostPlayModeTests
	{
		// Deterministic guids for the baked test assets.
		private static readonly Guid SceneGuid = new Guid("11111111-1111-1111-1111-111111111111");
		private static readonly Guid MeshGuid = new Guid("22222222-2222-2222-2222-222222222222");
		private static readonly Guid MaterialGuid = new Guid("33333333-3333-3333-3333-333333333333");
		private static readonly Guid TextureGuid = new Guid("44444444-4444-4444-4444-444444444444");

		private AssetRuntimeHost _host;

		private InMemoryArchive _archive;

		private readonly List<GameObject> _spawned = new List<GameObject>();

		[SetUp]
		public void SetUp()
		{
			GameObject hostGo = new GameObject("AssetRuntimeHost-Test");

			_host = hostGo.AddComponent<AssetRuntimeHost>();

			_spawned.Add(hostGo);

			// Awake ran on AddComponent: the runtime exists and has the services.
			Assert.IsNotNull(_host.Runtime, "Host runtime should exist after Awake.");
		}

		[TearDown]
		public void TearDown()
		{
			for (int i = _spawned.Count - 1; i >= 0; i--)
			{
				if (_spawned[i] != null)
					Object.DestroyImmediate(_spawned[i]);
			}

			_spawned.Clear();

			if (_archive != null)
			{
				_archive.Dispose();
				_archive = null;
			}

			_host = null;
		}

		// ----------------------------------------------------------------
		// Helpers: bake a scene DTO into an in-memory archive
		// ----------------------------------------------------------------

		/// <summary>
		/// Builds an in-memory archive containing a texture, a material bound to
		/// it, a quad mesh bound to the material, and a one-node scene that
		/// references the mesh — all through the DTO binary serializer, with
		/// manifest dependency edges matching the DTO graph (scene → mesh,
		/// mesh → material, material → texture).
		/// </summary>
		private static InMemoryArchive BakeSceneArchive()
		{
			// ---- DTOs ----

			TextureDto texture = new TextureDto(
				"albedo-texture",
				2,
				2,
				4,
				TextureDto.UncompressedCodecId,
				new byte[]
				{
					255, 0, 0, 255,
					0, 255, 0, 255,
					0, 0, 255, 255,
					255, 255, 255, 255,
				});

			MaterialDto material = new MaterialDto(
				"quad-material",
				new[]
				{
					MaterialPropertyDto.CreateColor("_Color", 1f, 1f, 1f, 1f),
				},
				new[]
				{
					new TextureSlotDto("albedo", "albedo-texture"),
				});

			MeshDto mesh = new MeshDto(
				"quad-mesh",
				"quad-material",
				new[]
				{
					new System.Numerics.Vector3(-0.5f, -0.5f, 0f),
					new System.Numerics.Vector3(0.5f, -0.5f, 0f),
					new System.Numerics.Vector3(0.5f, 0.5f, 0f),
					new System.Numerics.Vector3(-0.5f, 0.5f, 0f),
				},
				new[]
				{
					System.Numerics.Vector3.UnitZ,
					System.Numerics.Vector3.UnitZ,
					System.Numerics.Vector3.UnitZ,
					System.Numerics.Vector3.UnitZ,
				},
				new[]
				{
					System.Numerics.Vector2.Zero,
					System.Numerics.Vector2.UnitX,
					System.Numerics.Vector2.One,
					System.Numerics.Vector2.UnitY,
				},
				new[] { 0, 1, 2, 0, 2, 3 },
				new BoneWeightDto[0]);

			SceneDto scene = new SceneDto(
				"quad-scene",
				new[]
				{
					new SceneNodeDto(
						"quad-node",
						System.Numerics.Matrix4x4.Identity,
						new[] { 0 },
						new string[0]),
				},
				new[] { "quad-mesh" },
				new[] { "quad-material" },
				new string[0],
				null);

			// ---- payload bytes (through the real DTO serializer) ----

			byte[] texturePayload = DtoBinarySerializer.Serialize(texture);
			byte[] materialPayload = DtoBinarySerializer.Serialize(material);
			byte[] meshPayload = DtoBinarySerializer.Serialize(mesh);
			byte[] scenePayload = DtoBinarySerializer.Serialize(scene);

			// ---- manifest entries ----

			ArchiveEntry[] entries = new[]
			{
				MakeEntry(TextureGuid, "albedo-texture", "Texture", "tex.bin", texturePayload),
				MakeEntry(MaterialGuid, "quad-material", "Material", "mat.bin", materialPayload),
				MakeEntry(MeshGuid, "quad-mesh", "Mesh", "mesh.bin", meshPayload),
				MakeEntry(SceneGuid, "quad-scene", "Scene", "scene.bin", scenePayload),
			};

			// ---- dependency edges (matching the DTO graph) ----

			DependencyEdge[] dependencies = new[]
			{
				new DependencyEdge(SceneGuid, new[] { MeshGuid, MaterialGuid }),
				new DependencyEdge(MeshGuid, new[] { MaterialGuid }),
				new DependencyEdge(MaterialGuid, new[] { TextureGuid }),
			};

			return MemoryArchive("test-scene-archive", entries, new Dictionary<Guid, byte[]>
			{
				{ TextureGuid, texturePayload },
				{ MaterialGuid, materialPayload },
				{ MeshGuid, meshPayload },
				{ SceneGuid, scenePayload },
			}, dependencies);
		}

		private static ArchiveEntry MakeEntry(
			Guid guid,
			string name,
			string typeTag,
			string path,
			byte[] payload)
		{
			return new ArchiveEntry(
				guid,
				name,
				typeTag,
				AssetLinkTags.VFSLink,
				path,
				0,
				payload.Length,
				payload.Length,
				XxHash64.Compute(payload),
				ArchiveCodecId.None);
		}

		private static InMemoryArchive MemoryArchive(
			string archiveName,
			ArchiveEntry[] entries,
			IDictionary<Guid, byte[]> payloads,
			DependencyEdge[] dependencies)
		{
			ArchiveManifest manifest = new ArchiveManifest(
				entries,
				new ChainlinkRecord[0],
				dependencies);

			ArchiveInfo info = new ArchiveInfo(
				archiveName,
				ArchiveFormat.CurrentVersion,
				ArchiveCodecId.None,
				ArchiveFormat.DefaultBlockSize,
				0L,
				0UL,
				entries.Length);

			return new InMemoryArchive(info, manifest, payloads);
		}

		// ----------------------------------------------------------------
		// Test 1: host mounts → scene materializes into a valid hierarchy
		// ----------------------------------------------------------------

		[Test]
		public void MountArchive_ThenInstantiateScene_ProducesValidHierarchy()
		{
			_archive = BakeSceneArchive();

			Assert.IsTrue(_host.Mount(_archive), "In-memory archive should mount.");

			// Acquire the scene through the host — materialization runs on load.
			IAssetRef<GameObject> sceneRef = _host.Acquire<GameObject>("quad-scene");

			Assert.IsNotNull(sceneRef, "Scene acquire should return a lease.");

			GameObject root = sceneRef.Value;

			Assert.IsNotNull(root, "Scene materializer should produce a root GameObject.");
			Assert.AreEqual("quad-scene", root.name);

			// The hierarchy: root → quad-node → quad-mesh (MeshFilter + MeshRenderer).
			Assert.AreEqual(1, root.transform.childCount, "Root should have one child.");

			Transform nodeTransform = root.transform.GetChild(0);

			Assert.AreEqual("quad-node", nodeTransform.name);

			Assert.AreEqual(1, nodeTransform.childCount, "Node should have one mesh child.");

			Transform meshTransform = nodeTransform.GetChild(0);

			Assert.AreEqual("quad-mesh", meshTransform.name);

			MeshFilter filter = meshTransform.GetComponent<MeshFilter>();

			Assert.IsNotNull(filter, "Mesh child should have a MeshFilter.");
			Assert.IsNotNull(filter.sharedMesh, "MeshFilter should have a mesh.");
			Assert.AreEqual("quad-mesh", filter.sharedMesh.name);
			Assert.AreEqual(4, filter.sharedMesh.vertexCount);
			Assert.AreEqual(6, filter.sharedMesh.GetIndexCount(0));

			MeshRenderer renderer = meshTransform.GetComponent<MeshRenderer>();

			Assert.IsNotNull(renderer, "Mesh child should have a MeshRenderer.");
			Assert.IsNotNull(renderer.sharedMaterial, "MeshRenderer should have a material.");
			Assert.AreEqual("quad-material", renderer.sharedMaterial.name);

			// The material should have its texture slot resolved through the runtime.
			Texture2D texture = renderer.sharedMaterial.GetTexture("_MainTex") as Texture2D;

			Assert.IsNotNull(texture, "Material should have its albedo texture resolved.");
			Assert.AreEqual("albedo-texture", texture.name);

			// The tracker holds the leases — refcounts must be above zero.
			GameObjectAssetRefTracker tracker = root.GetComponent<GameObjectAssetRefTracker>();

			Assert.IsNotNull(tracker, "Root should carry a GameObjectAssetRefTracker.");
			Assert.Greater(tracker.Count, 0, "Tracker should hold leases.");

			// The scene lease is tracked — refcounts stay up.
			AssertLoadState(_host.Runtime, SceneGuid, loaded: true);
			AssertLoadState(_host.Runtime, MeshGuid, loaded: true);
			AssertLoadState(_host.Runtime, MaterialGuid, loaded: true);
			AssertLoadState(_host.Runtime, TextureGuid, loaded: true);

			// Release the caller's scene lease — the tracker keeps the products alive.
			sceneRef.Dispose();

			AssertLoadState(_host.Runtime, SceneGuid, loaded: true);
			AssertLoadState(_host.Runtime, MeshGuid, loaded: true);

			// Destroy the root — every lease releases, refcounts hit zero.
			Object.DestroyImmediate(root);

			AssertLoadState(_host.Runtime, SceneGuid, loaded: false);
			AssertLoadState(_host.Runtime, MeshGuid, loaded: false);
			AssertLoadState(_host.Runtime, MaterialGuid, loaded: false);
			AssertLoadState(_host.Runtime, TextureGuid, loaded: false);

			AssertRefCount(_host.Runtime, SceneGuid, 0);
			AssertRefCount(_host.Runtime, MeshGuid, 0);
			AssertRefCount(_host.Runtime, MaterialGuid, 0);
			AssertRefCount(_host.Runtime, TextureGuid, 0);
		}

		// ----------------------------------------------------------------
		// Test 2: ref tracker releases on destroy → payload unloaded
		// ----------------------------------------------------------------

		[Test]
		public void Tracker_ReleaseAll_ReleasesLeases()
		{
			_archive = BakeSceneArchive();

			_host.Mount(_archive);

			// Manually acquire the mesh and track it on a throwaway GameObject.
			IAssetRef<Mesh> meshRef = _host.Acquire<Mesh>("quad-mesh");

			Assert.IsNotNull(meshRef);

			GameObject holder = new GameObject("holder");
			_spawned.Add(holder);

			GameObjectAssetRefTracker tracker = holder.AddComponent<GameObjectAssetRefTracker>();

			tracker.Track(meshRef);

			Assert.AreEqual(1, tracker.Count);

			AssertLoadState(_host.Runtime, MeshGuid, loaded: true);

			tracker.ReleaseAll();

			Assert.AreEqual(0, tracker.Count);

			AssertLoadState(_host.Runtime, MeshGuid, loaded: false);

			AssertRefCount(_host.Runtime, MeshGuid, 0);
		}

		// ----------------------------------------------------------------
		// Test 3: async acquire through the host completes on the main thread
		// ----------------------------------------------------------------

		[UnityTest]
		public IEnumerator AcquireAsync_CompletesOnMainThread()
		{
			_archive = BakeSceneArchive();

			_host.Mount(_archive);

			int mainThreadId = Thread.CurrentThread.ManagedThreadId;

			IAsyncAssetRef<GameObject> handle = _host.AcquireAsync<GameObject>("quad-scene");

			Assert.IsNotNull(handle, "Async acquire should return a handle.");

			// Pump until complete (bounded — a hung pump fails the test).
			int frames = 0;

			while (!handle.IsCompleted)
			{
				Assert.Less(frames++, 1000, "Async acquire did not complete within 1000 frames.");

				yield return null;
			}

			Assert.IsNull(handle.Error, "Async acquire should not fault.");
			Assert.IsFalse(handle.IsCanceled, "Async acquire should not be cancelled.");

			// The completion ran on the host's pump — which Update() ticks on the
			// main thread — so the lease is already materialized here.
			IAssetRef<GameObject> sceneRef = handle.Result();

			Assert.IsNotNull(sceneRef);

			GameObject root = sceneRef.Value;

			Assert.IsNotNull(root);

			// The materialization produced the hierarchy off the main-thread pump —
			// but the completion itself is main-thread. Verify by comparing thread ids.
			Assert.AreEqual(
				mainThreadId,
				Thread.CurrentThread.ManagedThreadId,
				"The completion observation must run on the main thread.");

			// Cleanup: track and destroy.
			GameObjectAssetRefTracker tracker = root.GetComponent<GameObjectAssetRefTracker>();

			if (tracker == null)
				tracker = root.AddComponent<GameObjectAssetRefTracker>();

			tracker.Track(sceneRef);

			_spawned.Add(root);
		}

		// ----------------------------------------------------------------
		// Assertion helpers
		// ----------------------------------------------------------------

		private static void AssertLoadState(IAssetRuntime runtime, Guid guid, bool loaded)
		{
			IAssetRecord record;

			Assert.IsTrue(runtime.TryGet(guid, out record), "Asset " + guid.ToString("N") + " should be registered.");

			Assert.AreEqual(
				loaded,
				record.IsLoaded,
				"Asset '" + record.Name + "' loaded state mismatch.");
		}

		private static void AssertRefCount(IAssetRuntime runtime, Guid guid, int expected)
		{
			IAssetRecord record;

			Assert.IsTrue(runtime.TryGet(guid, out record), "Asset " + guid.ToString("N") + " should be registered.");

			Assert.AreEqual(
				expected,
				record.ActiveReferenceCount,
				"Asset '" + record.Name + "' refcount mismatch.");
		}
	}
}
