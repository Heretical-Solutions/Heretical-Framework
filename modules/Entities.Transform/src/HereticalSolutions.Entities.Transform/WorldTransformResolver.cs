using System;

using System.Collections.Generic;

using System.Numerics;

using HereticalSolutions.Entities.Hierarchy;

namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Per-frame world-transform resolution over an <see cref="IEcsHierarchy"/>
	/// and an <see cref="ILocalTransformProvider"/>: each pass memoizes one
	/// composition per entity (local matrix times the parent's resolved world
	/// matrix, row-vector convention — the parent chain resolves once, not
	/// once per query), and snapshots are change-versioned so unchanged
	/// entities keep their version across passes. An entity without a local
	/// transform contributes identity (a grouping node still propagates its
	/// ancestors' chain). Snapshots persist across passes for entities outside
	/// the current provider set; <see cref="TryRemoveEntity"/> is the explicit
	/// eviction point for despawned entities. A defensive identity seed bounds
	/// resolution against a corrupted parent chain even though the hierarchy
	/// contract rejects cycles at construction.
	/// </summary>
	public sealed class WorldTransformResolver : IEcsWorldTransformResolver
	{
		private readonly IEcsHierarchy hierarchy;

		private readonly ILocalTransformProvider provider;

		private readonly Dictionary<EntityRef, Matrix4x4> resolutionCache =
			new Dictionary<EntityRef, Matrix4x4>();

		private readonly Dictionary<EntityRef, WorldTransformSnapshot> snapshots =
			new Dictionary<EntityRef, WorldTransformSnapshot>();

		private readonly Dictionary<EntityRef, uint> versions =
			new Dictionary<EntityRef, uint>();

		public WorldTransformResolver(
			IEcsHierarchy hierarchy,
			ILocalTransformProvider provider)
		{
			this.hierarchy = hierarchy ?? throw new ArgumentNullException(nameof(hierarchy));
			this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
		}

		public void ResolveAll()
		{
			resolutionCache.Clear();

			foreach (var entity in provider.GetTransformEntities())
				Resolve(entity);
		}

		public bool TryGetWorldTransform(EntityRef entity, out WorldTransformSnapshot snapshot)
		{
			return snapshots.TryGetValue(entity, out snapshot);
		}

		public bool TryRemoveEntity(EntityRef entity)
		{
			if (!entity.IsValid)
				return false;

			resolutionCache.Remove(entity);
			snapshots.Remove(entity);
			versions.Remove(entity);

			return true;
		}

		private Matrix4x4 Resolve(EntityRef entity)
		{
			if (resolutionCache.TryGetValue(entity, out Matrix4x4 cached))
				return cached;

			// Defensive cycle guard: seed identity before recursing so a
			// corrupted parent chain can never recurse infinitely.
			resolutionCache[entity] = Matrix4x4.Identity;

			Matrix4x4 result = Matrix4x4.Identity;

			if (provider.TryGetLocalTransform(entity, out LocalTransform local))
				result = local.ToMatrix();

			EntityRef parent = hierarchy.GetParent(entity);

			if (parent.IsValid)
				result = result * Resolve(parent);

			resolutionCache[entity] = result;

			versions.TryGetValue(entity, out uint version);

			bool changed = !snapshots.TryGetValue(entity, out WorldTransformSnapshot existing)
				|| existing.Matrix != result;

			if (changed)
			{
				version++;

				versions[entity] = version;
			}

			snapshots[entity] = new WorldTransformSnapshot(result, version);

			return result;
		}
	}
}