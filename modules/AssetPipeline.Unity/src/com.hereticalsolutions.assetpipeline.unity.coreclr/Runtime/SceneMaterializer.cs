using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

using UnityQuaternion = UnityEngine.Quaternion;
using UnityVector3 = UnityEngine.Vector3;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// Materializes <see cref="SceneDto"/> payloads into a GameObject hierarchy
	/// (spec §4.4, §8): recursive node instantiation with transform/component
	/// application, referencing materialized meshes/materials by name through
	/// the context runtime — the key "through the manager" property. Nothing is
	/// deserialized directly; every dependency is an
	/// <see cref="IAssetRef{T}"/> lease taken on the runtime the scene asset
	/// itself was acquired from (chainlink-aware name resolution included).
	///
	/// <para>The produced hierarchy keeps its payload leases alive via a
	/// <see cref="GameObjectAssetRefTracker"/> on the root: every mesh/material
	/// lease taken during materialization is handed to the tracker, and the
	/// scene lease itself is held by the caller (see
	/// <see cref="AssetRuntimeHost.InstantiateScene(string)"/> which tracks both).
	/// Destroying the root releases every lease, dropping refcounts to zero and
	/// unloading the payloads.</para>
	///
	/// <para>Conversion: System.Numerics is right-handed, Unity is left-handed —
	/// translations and the rotation basis are Z-negated to match the mesh
	/// materializer's vertex conversion.</para>
	/// </summary>
	public sealed class SceneMaterializer : IAssetMaterializer<ISceneDto, GameObject>
	{
		/// <inheritdoc/>
		public string TypeTag
		{
			get { return DtoBinarySerializer.TypeTagFor(EDtoKind.Scene); }
		}

		/// <inheritdoc/>
		public GameObject Materialize(ISceneDto dto, IMaterializeContext context)
		{
			if (dto == null)
				throw new System.ArgumentNullException(nameof(dto));

			if (context == null)
				throw new System.ArgumentNullException(nameof(context));

			// ---- pre-acquire meshes and materials through the runtime ----

			GameObjectAssetRefTracker tracker;

			Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(System.StringComparer.Ordinal);
			Dictionary<string, Material> materials = new Dictionary<string, Material>(System.StringComparer.Ordinal);

			List<IAssetRef<object>> leases = new List<IAssetRef<object>>();

			try
			{
				for (int i = 0; i < dto.MeshNames.Length; i++)
				{
					string meshName = dto.MeshNames[i];

					if (string.IsNullOrEmpty(meshName) || meshes.ContainsKey(meshName))
						continue;

					IAssetRef<Mesh> meshRef = context.Runtime.Acquire<Mesh>(meshName);

					if (meshRef == null)
					{
						throw new AssetRuntimeException(
							"Scene '" + (dto.Name ?? string.Empty) + "' references mesh '"
							+ meshName + "' which is not registered in the runtime.");
					}

					leases.Add(new UntypedLease<Mesh>(meshRef));

					meshes[meshName] = meshRef.Value;
				}

				for (int i = 0; i < dto.MaterialNames.Length; i++)
				{
					string materialName = dto.MaterialNames[i];

					if (string.IsNullOrEmpty(materialName) || materials.ContainsKey(materialName))
						continue;

					IAssetRef<Material> materialRef = context.Runtime.Acquire<Material>(materialName);

					if (materialRef == null)
					{
						throw new AssetRuntimeException(
							"Scene '" + (dto.Name ?? string.Empty) + "' references material '"
							+ materialName + "' which is not registered in the runtime.");
					}

					leases.Add(new UntypedLease<Material>(materialRef));

					materials[materialName] = materialRef.Value;
				}
			}
			catch
			{
				// Roll back every lease taken before the failure escaped.
				for (int i = leases.Count - 1; i >= 0; i--)
					leases[i].Dispose();

				throw;
			}

			// ---- build the hierarchy ----

			GameObject root = new GameObject(
				string.IsNullOrEmpty(dto.Name) ? "Scene" : dto.Name);

			tracker = root.AddComponent<GameObjectAssetRefTracker>();

			for (int i = 0; i < leases.Count; i++)
				tracker.Track(leases[i]);

			// Mesh name → the material name bound to it (MeshDto.MaterialName).
			// Populated when meshes are materialized; a mesh with no binding
			// falls back to the scene's first material, then to nothing.
			Dictionary<string, string> meshMaterialNames = new Dictionary<string, string>(System.StringComparer.Ordinal);

			for (int i = 0; i < dto.MeshNames.Length; i++)
			{
				string meshName = dto.MeshNames[i];

				if (string.IsNullOrEmpty(meshName))
					continue;

				// The mesh's cached payload is the materialized Mesh, so the
				// DTO is no longer directly acquirable typed — acquire untyped
				// and read the binding when the DTO is still around (it is not
				// when the mesh was already materialized: the binding was baked
				// into the mesh's material slot then; fall back positionally).
				IAssetRecord meshRecord;

				IAssetRef<object> meshDtoRef = null;

				if (context.Runtime.TryGet(meshName, out meshRecord))
					meshDtoRef = context.Runtime.Acquire(meshRecord.Guid);

				if (meshDtoRef != null)
				{
					using (meshDtoRef)
					{
						IMeshDto meshDto = meshDtoRef.Value as IMeshDto;

						if (meshDto != null && !string.IsNullOrEmpty(meshDto.MaterialName))
							meshMaterialNames[meshName] = meshDto.MaterialName;
					}
				}
			}

			// Node name → DTO node (fast lookup for children).
			Dictionary<string, SceneNodeDto> nodesByName =
				new Dictionary<string, SceneNodeDto>(System.StringComparer.Ordinal);

			for (int i = 0; i < dto.Nodes.Length; i++)
			{
				SceneNodeDto node = dto.Nodes[i];

				if (!string.IsNullOrEmpty(node.Name))
					nodesByName[node.Name] = node;
			}

			// Roots: nodes not listed as any other node's child.
			HashSet<string> childNames = new HashSet<string>(System.StringComparer.Ordinal);

			for (int i = 0; i < dto.Nodes.Length; i++)
			{
				string[] children = dto.Nodes[i].Children;

				if (children == null)
					continue;

				for (int c = 0; c < children.Length; c++)
				{
					if (!string.IsNullOrEmpty(children[c]))
						childNames.Add(children[c]);
				}
			}

			for (int i = 0; i < dto.Nodes.Length; i++)
			{
				SceneNodeDto node = dto.Nodes[i];

				if (string.IsNullOrEmpty(node.Name) || childNames.Contains(node.Name))
					continue;

				InstantiateNode(node, dto, root.transform, meshes, materials, meshMaterialNames, nodesByName);
			}

			return root;
		}

		private static void InstantiateNode(
			SceneNodeDto node,
			ISceneDto scene,
			Transform parent,
			Dictionary<string, Mesh> meshes,
			Dictionary<string, Material> materials,
			Dictionary<string, string> meshMaterialNames,
			Dictionary<string, SceneNodeDto> nodesByName)
		{
			GameObject go = new GameObject(string.IsNullOrEmpty(node.Name) ? "Node" : node.Name);

			go.transform.SetParent(parent, false);

			ApplyLocalTransform(go.transform, node.LocalTransform);

			// ---- meshes ----

			int[] meshIndices = node.MeshIndices;

			if (meshIndices != null && meshIndices.Length > 0)
			{
				for (int i = 0; i < meshIndices.Length; i++)
				{
					int index = meshIndices[i];

					if (index < 0 || index >= scene.MeshNames.Length)
						continue;

					string meshName = scene.MeshNames[index];

					Mesh mesh;

					if (!meshes.TryGetValue(meshName, out mesh))
						continue;

					GameObject meshChild = new GameObject(meshName);

					meshChild.transform.SetParent(go.transform, false);

					MeshFilter filter = meshChild.AddComponent<MeshFilter>();

					filter.sharedMesh = mesh;

					MeshRenderer renderer = meshChild.AddComponent<MeshRenderer>();

					string materialName;

					Material material = null;

					if (meshMaterialNames.TryGetValue(meshName, out materialName)
						&& materials.TryGetValue(materialName, out material))
					{
						renderer.sharedMaterial = material;
					}
					else if (scene.MaterialNames.Length > 0
						&& materials.TryGetValue(scene.MaterialNames[0], out material))
					{
						// Positional fallback: bind the first material when the
						// mesh carries no binding of its own.
						renderer.sharedMaterial = material;
					}
				}
			}

			// ---- children ----

			string[] children = node.Children;

			if (children == null)
				return;

			for (int i = 0; i < children.Length; i++)
			{
				string childName = children[i];

				SceneNodeDto child;

				if (string.IsNullOrEmpty(childName) || !nodesByName.TryGetValue(childName, out child))
					continue;

				InstantiateNode(child, scene, go.transform, meshes, materials, meshMaterialNames, nodesByName);
			}
		}

		private static void ApplyLocalTransform(Transform transform, System.Numerics.Matrix4x4 matrix)
		{
			// RH → LH: negate the Z row/column of the basis and the Z
			// translation, then re-extract TRS.
			UnityVector3 position = new UnityVector3(matrix.M41, matrix.M42, -matrix.M43);

			UnityVector3 right = new UnityVector3(matrix.M11, matrix.M12, -matrix.M13);
			UnityVector3 up = new UnityVector3(matrix.M21, matrix.M22, -matrix.M23);
			UnityVector3 forward = new UnityVector3(-matrix.M31, -matrix.M32, matrix.M33);

			UnityVector3 scale = new UnityVector3(right.magnitude, up.magnitude, forward.magnitude);

			if (scale.x > 1e-8f) right /= scale.x;
			if (scale.y > 1e-8f) up /= scale.y;
			if (scale.z > 1e-8f) forward /= scale.z;

			transform.localPosition = position;
			transform.localScale = scale;

			if (right.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f)
			{
				transform.localRotation = UnityQuaternion.LookRotation(forward, up);
			}
		}

		/// <summary>
		/// Boxes a typed lease into <see cref="IAssetRef{Object}"/> shape for the
		/// tracker's list. Disposing the adapter disposes the wrapped lease
		/// exactly once.
		/// </summary>
		private sealed class UntypedLease<T> : IAssetRef<object>
		{
			private IAssetRef<T> _inner;

			public UntypedLease(IAssetRef<T> inner)
			{
				_inner = inner;
			}

			public System.Guid Guid
			{
				get { return _inner.Guid; }
			}

			public bool IsValid
			{
				get { return _inner != null && _inner.IsValid; }
			}

			public object Value
			{
				get { return _inner.Value; }
			}

			public void Dispose()
			{
				IAssetRef<T> inner = _inner;

				if (inner == null)
					return;

				_inner = null;

				inner.Dispose();
			}
		}
	}
}
