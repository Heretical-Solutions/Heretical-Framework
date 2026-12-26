using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.WorldStreaming;
using HereticalSolutions.WorldStreaming.Unity;

using UnityVector3 = UnityEngine.Vector3;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Placement-aware presenter for the monorail sample: instantiates each
	/// cell entry as a lightweight <see cref="MeshFilter"/>/<see cref="MeshRenderer"/>
	/// pair using the shared vertex-color material, at the EXACT baked
	/// placement transform (position + yaw) recovered through the
	/// <see cref="MonorailPlacementTable"/>.
	/// </summary>
	/// <remarks>
	/// <para>Why not <c>GameObjectInstanceAdapter</c>: the framework adapter
	/// pairs payloads positionally, parents them under the prefab's root and
	/// applies NO per-placement transform (the baked world-bounds CENTER only)
	/// — rotated road segments would render unrotated and every placement of
	/// a shared variant would collapse onto one spot. The sample needs the
	/// placement transform table, which is exactly the seam
	/// <see cref="IAssetInstanceAdapter"/> exists for (framework untouched).</para>
	///
	/// <para>Presentation identity is <see cref="MonorailInstanceKey"/>
	/// (content key + world bounds): instances are pooled per content key
	/// and REFCOUNTED per identity, so a landmark present in four cells is
	/// instantiated exactly once and disappears only when its last cell
	/// unloads (spec §2.1).</para>
	///
	/// <para>Handedness: the layout stores positions in its own convention
	/// (Z already negated) and the mesh materializer negates Z again for the
	/// RH → LH conversion — the two negations cancel, so layout coordinates
	/// are used verbatim and the yaw maps to <see cref="Quaternion.Euler"/>
	/// (0, yaw, 0) unchanged.</para>
	/// </remarks>
	public sealed class MonorailPlacedInstanceAdapter : IAssetInstanceAdapter
	{
		private sealed class ActiveInstance
		{
			public GameObject Instance;

			public int RefCount;
		}

		private readonly Transform activeRoot;

		private readonly Transform poolRoot;

		private readonly Material material;

		private readonly MonorailPlacementTable placements;

		private readonly Dictionary<MonorailInstanceKey, ActiveInstance> active =
			new Dictionary<MonorailInstanceKey, ActiveInstance>();

		private readonly Dictionary<string, Stack<GameObject>> free =
			new Dictionary<string, Stack<GameObject>>(System.StringComparer.Ordinal);

		public MonorailPlacedInstanceAdapter(
			Transform activeRoot,
			Transform poolRoot,
			Material material,
			MonorailPlacementTable placements)
		{
			this.activeRoot = activeRoot;
			this.poolRoot = poolRoot;
			this.material = material;
			this.placements = placements;
		}

		/// <summary>Live presented instances (distinct placements on screen).</summary>
		public int PresentedCount
		{
			get { return active.Count; }
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			MonorailRuntimeCellLoader.MonorailCellContent loaded =
				content as MonorailRuntimeCellLoader.MonorailCellContent;

			if (loaded == null)
			{
				Debug.LogWarning(
					"[MonorailPlacedInstanceAdapter] Cell " + cell.Id
					+ ": unexpected content type "
					+ (content != null ? content.GetType().Name : "<null>")
					+ " (cell presents empty)");

				return;
			}

			StreamingAssetEntry[] entries = loaded.Entries;

			System.Collections.Generic.IReadOnlyList<object> instances = loaded.Instances;

			for (int i = 0; i < entries.Length && i < instances.Count; i++)
			{
				Mesh mesh = instances[i] as Mesh;

				if (mesh == null)
					continue;

				StreamingAssetEntry entry = entries[i];

				var key = new MonorailInstanceKey(
					entry.Key,
					entry.WorldBounds.Min,
					entry.WorldBounds.Max);

				ActiveInstance existing;

				if (active.TryGetValue(key, out existing))
				{
					// Multi-cell placement (landmark): already on screen.
					existing.RefCount++;

					continue;
				}

				MonorailPlacementTable.Entry transform;

				if (!placements.TryGet(in key, out transform))
				{
					Debug.LogWarning(
						"[MonorailPlacedInstanceAdapter] No placement for key " + entry.Key
						+ " in cell " + cell.Id + " (skipping instance)");

					continue;
				}

				GameObject instance = Rent(entry.Key, mesh);

				Transform instanceTransform = instance.transform;

				instanceTransform.SetParent(activeRoot, false);

				instanceTransform.localPosition = new UnityVector3(
					transform.Position.X,
					transform.Position.Y,
					transform.Position.Z);

				instanceTransform.localRotation = Quaternion.Euler(0f, transform.YawDegrees, 0f);

				active.Add(
					key,
					new ActiveInstance
					{
						Instance = instance,
						RefCount = 1,
					});
			}
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			StreamingAssetEntry[] entries = cell.Descriptor.Assets;

			if (entries == null)
				return;

			for (int i = 0; i < entries.Length; i++)
			{
				StreamingAssetEntry entry = entries[i];

				if (entry.Role != StreamingAssetRole.Geometry
					&& entry.Role != StreamingAssetRole.Proxy)
				{
					continue;
				}

				var key = new MonorailInstanceKey(
					entry.Key,
					entry.WorldBounds.Min,
					entry.WorldBounds.Max);

				ActiveInstance existing;

				if (!active.TryGetValue(key, out existing))
					continue;

				existing.RefCount--;

				if (existing.RefCount > 0)
					continue;

				active.Remove(key);

				Return(entry.Key, existing.Instance);
			}
		}

		/// <summary>
		/// Releases the instance registries. The GameObjects are owned by the
		/// rig root (active/pool roots are its children) and are destroyed
		/// with it — Shutdown deliberately does NOT reparent them (during
		/// teardown the roots are already being destroyed, and reparenting
		/// dying objects is an error).
		/// </summary>
		public void Shutdown()
		{
			active.Clear();

			free.Clear();
		}

		private GameObject Rent(string contentKey, Mesh mesh)
		{
			Stack<GameObject> stack;

			if (free.TryGetValue(contentKey, out stack) && stack.Count > 0)
			{
				GameObject reused = stack.Pop();

				reused.SetActive(true);

				return reused;
			}

			var instance = new GameObject("streamed:" + (mesh != null ? mesh.name : contentKey));

			MeshFilter filter = instance.AddComponent<MeshFilter>();

			filter.sharedMesh = mesh;

			MeshRenderer renderer = instance.AddComponent<MeshRenderer>();

			renderer.sharedMaterial = material;

			return instance;
		}

		private void Return(string contentKey, GameObject instance)
		{
			if (instance == null)
				return;

			Stack<GameObject> stack;

			if (!free.TryGetValue(contentKey, out stack))
			{
				stack = new Stack<GameObject>();
				free.Add(contentKey, stack);
			}

			Transform instanceTransform = instance.transform;

			instanceTransform.SetParent(poolRoot, false);

			instanceTransform.localPosition = UnityVector3.zero;

			instance.SetActive(false);

			stack.Push(instance);
		}
	}
}
