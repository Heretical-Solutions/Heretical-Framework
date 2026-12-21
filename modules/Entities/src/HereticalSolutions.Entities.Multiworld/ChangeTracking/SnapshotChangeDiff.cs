using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Derives change records from two world snapshots: entities present only
	/// in the later snapshot are spawns, entities present only in the earlier
	/// one are despawns, and per-entity component sets yield adds, removals,
	/// and value changes. Comparison is deterministic: entities are processed
	/// in snapshot order (sorted by entity id), component adds/changes in the
	/// later snapshot's component order, removals in the earlier snapshot's
	/// component order. Value comparison uses the supplied comparer or boxed
	/// default equality.
	/// </summary>
	internal static class SnapshotChangeDiff
	{
		internal struct DiffEntry
		{
			public EntityRef Entity;
			public Type ComponentType;
			public EEntityChangeKind Kind;
		}

		internal static List<DiffEntry> Collect(
			WorldSnapshot before,
			WorldSnapshot after,
			IEqualityComparer<object> componentComparer)
		{
			var comparer = componentComparer ?? EqualityComparer<object>.Default;
			var diffs = new List<DiffEntry>();

			for (int i = 0; i < after.Entities.Length; i++)
			{
				var afterEntity = after.Entities[i];

				if (!before.TryGetEntity(afterEntity.Ref, out var beforeEntity))
				{
					diffs.Add(NewDiff(afterEntity.Ref, null, EEntityChangeKind.EntitySpawned));
					continue;
				}

				for (int j = 0; j < afterEntity.Components.Length; j++)
				{
					var afterComponent = afterEntity.Components[j];

					if (!TryFindValue(beforeEntity.Components, afterComponent.Type, out var beforeValue))
						diffs.Add(NewDiff(afterEntity.Ref, afterComponent.Type, EEntityChangeKind.ComponentAdded));
					else if (!comparer.Equals(beforeValue, afterComponent.Value))
						diffs.Add(NewDiff(afterEntity.Ref, afterComponent.Type, EEntityChangeKind.ComponentChanged));
				}

				for (int j = 0; j < beforeEntity.Components.Length; j++)
				{
					var beforeComponent = beforeEntity.Components[j];

					if (!TryFindValue(afterEntity.Components, beforeComponent.Type, out _))
						diffs.Add(NewDiff(afterEntity.Ref, beforeComponent.Type, EEntityChangeKind.ComponentRemoved));
				}
			}

			for (int i = 0; i < before.Entities.Length; i++)
			{
				var beforeEntity = before.Entities[i];

				if (!after.TryGetEntity(beforeEntity.Ref, out _))
					diffs.Add(NewDiff(beforeEntity.Ref, null, EEntityChangeKind.EntityDespawned));
			}

			return diffs;
		}

		private static DiffEntry NewDiff(EntityRef entity, Type componentType, EEntityChangeKind kind)
		{
			return new DiffEntry
			{
				Entity = entity,
				ComponentType = componentType,
				Kind = kind,
			};
		}

		private static bool TryFindValue(CapturedComponent[] components, Type componentType, out object value)
		{
			value = null;

			for (int i = 0; i < components.Length; i++)
			{
				if (components[i].Type == componentType)
				{
					value = components[i].Value;
					return true;
				}
			}

			return false;
		}
	}
}