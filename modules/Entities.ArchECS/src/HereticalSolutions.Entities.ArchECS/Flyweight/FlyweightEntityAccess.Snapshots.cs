using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	public sealed partial class FlyweightEntityAccess
	{
		public IReadOnlyList<IntrinsicBindingSnapshot> CaptureBindings()
		{
			var bindings = new List<IntrinsicBindingSnapshot>();

			foreach (var entity in manager.AllRefs)
			{
				if (!TryGetBindingContext(entity, out var context))
					continue;

				// Only resolvable bindings are declared: a binding whose
				// record does not resolve is entity-local state captured with
				// the entity's component state, not registry content the
				// snapshot must retain or validate.
				if (context.State != EFlyweightBindingState.Valid)
					continue;

				var binding = context.Binding;

				bindings.Add(new IntrinsicBindingSnapshot
				{
					EntityId = entity.Id,
					EntityGeneration = entity.Generation,
					EntityWorldId = entity.WorldId,
					RecordRegistryEpoch = binding.Record.RegistryEpoch,
					RecordSlot = binding.Record.Slot,
					RecordGeneration = binding.Record.Generation,
					RecordRevision = binding.Record.Revision,
					Version = binding.Version,
					SuppressionMask = binding.SuppressionMask,
					SuppressionSpill = binding.SuppressionSpill == null
						? null
						: (int[])binding.SuppressionSpill.Clone()
				});
			}

			bindings.Sort((left, right) =>
			{
				var world = left.EntityWorldId.CompareTo(right.EntityWorldId);
				if (world != 0)
					return world;

				var id = left.EntityId.CompareTo(right.EntityId);
				if (id != 0)
					return id;

				return left.EntityGeneration.CompareTo(right.EntityGeneration);
			});

			return bindings;
		}

		public void RebuildBindingLeases()
		{
			// A registry snapshot restore resets the registry's lease state, so
			// every tracked lease is stale. Releasing a stale lease is a
			// contract failure, so stale leases are dropped without error;
			// leases that are still live (this method run outside a restore)
			// are released first so reference counts stay exact.
			//
			// The restore also advances the surface's structural epoch: the
			// epoch never decreases and is never reset by a restore, so derived
			// group and match caches tagged with a pre-restore epoch can never
			// resolve after the restore — even when the restore brings a
			// record's slot and generation back to values a stale cache entry
			// referenced (the monotonic rollback-safe cache epoch).
			structuralEpoch++;

			foreach (var lease in bindings.Values)
			{
				try
				{
					registry.ReleaseLease(lease);
				}
				catch (InvalidOperationException)
				{
					// Stale or never issued: the registry restore invalidated it.
				}
			}

			bindings.Clear();

			foreach (var entity in manager.AllRefs)
			{
				if (!TryGetBindingContext(entity, out var context))
					continue;

				if (context.State != EFlyweightBindingState.Valid)
					continue;

				bindings[entity] = registry.AcquireLease(context.Binding.Record);
			}
		}
	}
}