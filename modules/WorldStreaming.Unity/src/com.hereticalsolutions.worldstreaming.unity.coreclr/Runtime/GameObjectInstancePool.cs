using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Simple per-key GameObject pool for the
	/// <see cref="GameObjectInstanceAdapter"/> (spec §4.6: "pooling absorbs
	/// load/unload cycles"). Instances are rented INACTIVE, returned to a
	/// per-key stack on release, and instantiated on demand. Internal to the
	/// assembly: ObjectPoolsV2 has no clean standalone asmdef (verified), so
	/// this layer ships its own minimal pool instead of referencing the
	/// module.
	/// </summary>
	/// <remarks>
	/// Returned instances keep their world position/rotation (only
	/// activation state is pooled); re-renting sets the transform from the
	/// caller. A rented instance that was destroyed externally is tolerated
	/// on release (compared with <c>== null</c> Unity semantics) and simply
	/// not pooled.
	/// </remarks>
	public sealed class GameObjectInstancePool
	{
		private readonly Dictionary<GameObject, Stack<GameObject>> poolsByPrefab =
			new Dictionary<GameObject, Stack<GameObject>>();

		private readonly Transform poolRoot;

		private int liveInstances;

		public GameObjectInstancePool(Transform poolRoot = null)
		{
			this.poolRoot = poolRoot;
		}

		/// <summary>Number of instances currently rented out.</summary>
		public int LiveInstanceCount => liveInstances;

		/// <summary>Total pooled (idle) instance count across all keys.</summary>
		public int IdleInstanceCount
		{
			get
			{
				int total = 0;

				foreach (KeyValuePair<GameObject, Stack<GameObject>> pair in poolsByPrefab)
					total += pair.Value.Count;

				return total;
			}
		}

		/// <summary>
		/// Rents an instance of <paramref name="prefab"/> (from the pool when
		/// one is idle, freshly instantiated otherwise), placing it at the
		/// given world transform. The instance is returned INACTIVE —
		/// activation is the adapter's job.
		/// </summary>
		public GameObject Rent(
			GameObject prefab,
			Vector3 position,
			Quaternion rotation)
		{
			GameObject instance;

			if (poolsByPrefab.TryGetValue(prefab, out Stack<GameObject> pool)
				&& pool.Count > 0)
			{
				instance = pool.Pop();

				if (instance == null)
				{
					// Pooled instance destroyed externally — fall through to
					// a fresh instantiation.
					instance = InstantiateFresh(prefab);
				}
			}
			else
			{
				instance = InstantiateFresh(prefab);
			}

			Transform instanceTransform = instance.transform;

			instanceTransform.SetPositionAndRotation(position, rotation);

			liveInstances++;

			return instance;
		}

		/// <summary>
		/// Returns a rented instance to its prefab's pool and deactivates
		/// it. Instances that were destroyed externally are skipped.
		/// </summary>
		public void Return(GameObject prefab, GameObject instance)
		{
			if (instance == null)
				return;

			liveInstances--;

			instance.SetActive(false);

			if (poolRoot != null)
				instance.transform.SetParent(poolRoot, true);

			if (!poolsByPrefab.TryGetValue(prefab, out Stack<GameObject> pool))
			{
				pool = new Stack<GameObject>();
				poolsByPrefab.Add(prefab, pool);
			}

			pool.Push(instance);
		}

		/// <summary>
		/// Destroys every pooled idle instance. Rented instances are the
		/// caller's responsibility.
		/// </summary>
		public void ClearIdle()
		{
			foreach (KeyValuePair<GameObject, Stack<GameObject>> pair in poolsByPrefab)
			{
				Stack<GameObject> pool = pair.Value;

				while (pool.Count > 0)
				{
					GameObject instance = pool.Pop();

					if (instance != null)
						Object.Destroy(instance);
				}
			}

			poolsByPrefab.Clear();
		}

		private GameObject InstantiateFresh(GameObject prefab)
		{
			GameObject instance = Object.Instantiate(prefab);

			instance.SetActive(false);

			if (poolRoot != null)
				instance.transform.SetParent(poolRoot, true);

			return instance;
		}
	}
}
