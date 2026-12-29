using System;

using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	public sealed partial class IntrinsicRegistry
	{
		public uint GetRegistryEpoch() => registryEpoch;

		public IntrinsicRegistrySnapshot CaptureSnapshot()
		{
			var registrations = new List<IntrinsicComponentRegistrationSnapshot>(components.Count);

			foreach (var registration in components.Values)
			{
				registrations.Add(new IntrinsicComponentRegistrationSnapshot
				{
					ComponentId = registration.ComponentId,
					ComponentType = TypeName(registration.ComponentType),
					Ordinal = registration.Ordinal,
					OwningDomain = registration.OwningDomain,
					HasPayloadPolicy = registration.PayloadPolicy != null
				});
			}

			registrations.Sort((left, right) => left.ComponentId.CompareTo(right.ComponentId));

			var records = new List<IntrinsicRecordSnapshot>();

			for (int slot = 0; slot < slotCount; slot++)
			{
				var header = headers[slot];

				if (header.Lifecycle != IntrinsicRecordLifecycle.Published)
					continue;

				var values = new object[header.ComponentIds.Length];

				for (int i = 0; i < header.ComponentIds.Length; i++)
				{
					var registration = components[header.ComponentIds[i]];
					values[i] = registration.Table.Rows.GetValue(header.RowIndices[i]);
				}

				records.Add(new IntrinsicRecordSnapshot
				{
					Slot = slot,
					Generation = generations[slot],
					DefinitionId = header.DefinitionId.Value,
					Revision = header.Revision,
					ComponentIds = (uint[])header.ComponentIds.Clone(),
					ComponentValues = values,
					ContentHash = (byte[])header.ContentHash.Clone(),
					OwningDomain = header.OwningDomain
				});
			}

			var capturedGenerations = new uint[slotCount];
			Array.Copy(generations, 0, capturedGenerations, 0, slotCount);

			return new IntrinsicRegistrySnapshot
			{
				SchemaVersion = IntrinsicRegistrySnapshot.CurrentSchemaVersion,
				RegistryEpoch = registryEpoch,
				Registrations = registrations.ToArray(),
				Records = records.ToArray(),
				SlotCount = slotCount,
				Generations = capturedGenerations,
				FreeSlots = freeSlots.ToArray()
			};
		}

		public bool TryValidateSnapshot(in IntrinsicRegistrySnapshot snapshot, out string failureReason)
			=> ValidateSnapshotCore(snapshot, out failureReason);

		public bool TryRestoreSnapshot(in IntrinsicRegistrySnapshot snapshot, out string failureReason)
		{
			if (!ValidateSnapshotCore(snapshot, out failureReason))
				return false;

			RestoreSnapshotCore(snapshot);
			return true;
		}

		public bool TryAcquireSnapshotLeases(
			in IntrinsicRegistrySnapshot snapshot,
			out IntrinsicLease[] leases,
			out string failureReason)
		{
			leases = Array.Empty<IntrinsicLease>();
			failureReason = null;

			if (snapshot == null)
			{
				failureReason = "The intrinsic registry snapshot is null.";
				return false;
			}

			var records = snapshot.Records;

			if (records == null)
			{
				failureReason = "The intrinsic registry snapshot must carry its records.";
				return false;
			}

			// Pre-check: every declared record must resolve in the live
			// registry before any lease is acquired, so the acquisition is
			// all-or-nothing.
			foreach (var record in records)
			{
				if (record == null)
				{
					failureReason = "The intrinsic registry snapshot carries a null record.";
					return false;
				}

				var reference = new IntrinsicRef(
					snapshot.RegistryEpoch,
					record.Slot,
					record.Generation,
					record.Revision);

				if (!TryResolveHeader(reference, out _, out _))
				{
					failureReason = $"Record slot {record.Slot} generation {record.Generation} revision {record.Revision} does not resolve in this registry; snapshot retention requires every declared record to be live.";
					return false;
				}
			}

			var acquired = new List<IntrinsicLease>(records.Length);

			foreach (var record in records)
			{
				var reference = new IntrinsicRef(
					snapshot.RegistryEpoch,
					record.Slot,
					record.Generation,
					record.Revision);

				acquired.Add(AcquireLease(reference));
			}

			leases = acquired.ToArray();
			return true;
		}

		public bool TryDecodeSnapshotRecords(
			in IntrinsicRegistrySnapshot snapshot,
			string encodedComponentValues,
			out string failureReason)
		{
			if (snapshot == null)
			{
				failureReason = "The intrinsic registry snapshot is null.";
				return false;
			}

			return snapshot.TryDecodeComponentValues(
				encodedComponentValues,
				ResolveDecodeComponentType,
				out failureReason);
		}

		private bool ValidateSnapshotCore(
			in IntrinsicRegistrySnapshot snapshot,
			out string failureReason)
		{
			failureReason = null;

			if (snapshot == null)
			{
				failureReason = "The intrinsic registry snapshot is null.";
				return false;
			}

			if (snapshot.SchemaVersion != IntrinsicRegistrySnapshot.CurrentSchemaVersion)
			{
				failureReason = $"The intrinsic registry snapshot carries schema version {snapshot.SchemaVersion}; this registry restores schema version {IntrinsicRegistrySnapshot.CurrentSchemaVersion}.";
				return false;
			}

			if (snapshot.RegistryEpoch != registryEpoch)
			{
				failureReason = $"The intrinsic registry snapshot was issued by registry epoch {snapshot.RegistryEpoch}; this registry is epoch {registryEpoch}. A registry snapshot restores into the registry instance that captured it.";
				return false;
			}

			if (snapshot.Registrations == null
				|| snapshot.Records == null
				|| snapshot.Generations == null
				|| snapshot.FreeSlots == null)
			{
				failureReason = "The intrinsic registry snapshot must carry its registrations, records, generations, and free slots.";
				return false;
			}

			if (snapshot.SlotCount < 0 || snapshot.Generations.Length != snapshot.SlotCount)
			{
				failureReason = "The intrinsic registry snapshot allocator state is inconsistent: the generation count must equal the slot count.";
				return false;
			}

			// Catalog compatibility: every captured registration must exist
			// identically in this registry. Additional live registrations are
			// tolerated (the catalog is append-only; captured entries remain
			// valid), but a captured entry that changed or is absent fails.
			foreach (var captured in snapshot.Registrations)
			{
				if (captured == null)
				{
					failureReason = "The intrinsic registry snapshot carries a null component registration.";
					return false;
				}

				if (captured.ComponentId == 0)
				{
					failureReason = "Component schema id 0 is reserved; component schema ids start at 1.";
					return false;
				}

				if (!components.TryGetValue(captured.ComponentId, out var registration))
				{
					failureReason = $"Component schema id {captured.ComponentId} is not registered in this registry.";
					return false;
				}

				var registeredTypeName = TypeName(registration.ComponentType);

				if (registeredTypeName != captured.ComponentType)
				{
					failureReason = $"Component schema id {captured.ComponentId} is registered as '{registeredTypeName}'; the snapshot declares '{captured.ComponentType}'.";
					return false;
				}

				if (registration.Ordinal != captured.Ordinal)
				{
					failureReason = $"Component schema id {captured.ComponentId} is registered at ordinal {registration.Ordinal}; the snapshot declares ordinal {captured.Ordinal}.";
					return false;
				}

				if (registration.OwningDomain != captured.OwningDomain)
				{
					failureReason = $"Component schema id {captured.ComponentId} belongs to domain '{registration.OwningDomain}'; the snapshot declares '{captured.OwningDomain}'.";
					return false;
				}

				if ((registration.PayloadPolicy != null) != captured.HasPayloadPolicy)
				{
					failureReason = $"Component schema id {captured.ComponentId} payload-policy registration does not match the snapshot declaration.";
					return false;
				}
			}

			// Records: identity, allocator agreement, catalog agreement,
			// ownership agreement, and the pinned content hash recomputed
			// from the captured component values.
			var capturedSlots = new HashSet<int>();
			var capturedDefinitionRevisions = new HashSet<(string, uint)>();

			foreach (var record in snapshot.Records)
			{
				if (record == null)
				{
					failureReason = "The intrinsic registry snapshot carries a null record.";
					return false;
				}

				if (string.IsNullOrWhiteSpace(record.DefinitionId))
				{
					failureReason = $"Record slot {record.Slot} must carry a non-empty intrinsic definition identity.";
					return false;
				}

				if (record.Revision == 0)
				{
					failureReason = $"Record slot {record.Slot} must carry a revision of at least 1.";
					return false;
				}

				if (record.Slot < 0 || record.Slot >= snapshot.SlotCount)
				{
					failureReason = $"Record slot {record.Slot} is outside the snapshot's slot range [0, {snapshot.SlotCount}).";
					return false;
				}

				if (!capturedSlots.Add(record.Slot))
				{
					failureReason = $"Record slot {record.Slot} is declared more than once in the snapshot.";
					return false;
				}

				if (snapshot.Generations[record.Slot] != record.Generation)
				{
					failureReason = $"Record slot {record.Slot} declares generation {record.Generation}; the snapshot allocator state holds generation {snapshot.Generations[record.Slot]}.";
					return false;
				}

				if (record.ComponentIds == null || record.ComponentIds.Length == 0)
				{
					failureReason = $"Record slot {record.Slot} must carry at least one component schema id.";
					return false;
				}

				if (record.ComponentValues == null || record.ComponentValues.Length != record.ComponentIds.Length)
				{
					failureReason = $"Record slot {record.Slot} component values must be present and parallel to its component schema ids.";
					return false;
				}

				if (record.ContentHash == null || record.ContentHash.Length == 0)
				{
					failureReason = $"Record slot {record.Slot} must carry its pinned content hash.";
					return false;
				}

				if (string.IsNullOrWhiteSpace(record.OwningDomain))
				{
					failureReason = $"Record slot {record.Slot} must carry a non-empty owning component-ownership domain.";
					return false;
				}

				var definitionId = new IntrinsicDefinitionId(record.DefinitionId);

				if (!capturedDefinitionRevisions.Add((record.DefinitionId, record.Revision)))
				{
					failureReason = $"Intrinsic definition '{record.DefinitionId}' revision {record.Revision} is declared more than once in the snapshot.";
					return false;
				}

				var canonical = new byte[record.ComponentIds.Length][];

				for (int i = 0; i < record.ComponentIds.Length; i++)
				{
					var componentId = record.ComponentIds[i];

					if (i > 0 && componentId <= record.ComponentIds[i - 1])
					{
						failureReason = $"Record slot {record.Slot} component schema ids must be sorted ascending and unique.";
						return false;
					}

					if (componentId == 0)
					{
						failureReason = "Component schema id 0 is reserved; component schema ids start at 1.";
						return false;
					}

					if (!components.TryGetValue(componentId, out var registration))
					{
						failureReason = $"Component schema id {componentId} of record slot {record.Slot} is not registered in this registry.";
						return false;
					}

					var value = record.ComponentValues[i];

					if (value == null)
					{
						failureReason = $"Component schema id {componentId} of record slot {record.Slot} requires a value.";
						return false;
					}

					if (value.GetType() != registration.ComponentType)
					{
						failureReason = $"Component schema id {componentId} of record slot {record.Slot} expects '{registration.ComponentType}' but the snapshot carries '{value.GetType()}'. " +
							$"Records are never restored against a substitute type or default value.";
						return false;
					}

					if (registration.OwningDomain != record.OwningDomain)
					{
						failureReason = $"Component schema id {componentId} belongs to domain '{registration.OwningDomain}'; record slot {record.Slot} declares '{record.OwningDomain}'. Record components must share one component-ownership domain.";
						return false;
					}

					canonical[i] = registration.PayloadPolicy != null
						? registration.PayloadPolicy.GetCanonicalBytes(value)
						: IntrinsicContentHash.GetBuiltInCanonicalBytes(registration.ComponentType, value);

					if (canonical[i] == null)
					{
						failureReason = $"Payload policy for component '{registration.ComponentType}' of record slot {record.Slot} returned null canonical bytes.";
						return false;
					}
				}

				var recomputed = IntrinsicContentHash.Compute(
					definitionId,
					record.Revision,
					record.ComponentIds,
					canonical);

				if (!recomputed.AsSpan().SequenceEqual(record.ContentHash))
				{
					failureReason = $"Record slot {record.Slot} (definition '{record.DefinitionId}' revision {record.Revision}) fails its pinned content hash: the captured component values do not reproduce the declared hash. A missing or mismatched record fails validation — the restore never substitutes defaults.";
					return false;
				}
			}

			// Allocator sanity: free slots are unique, in range, and hold no
			// captured record, so restoration cannot alias live or stale
			// references.
			var seenFreeSlots = new HashSet<int>();

			foreach (var freeSlot in snapshot.FreeSlots)
			{
				if (freeSlot < 0 || freeSlot >= snapshot.SlotCount)
				{
					failureReason = $"Free slot {freeSlot} is outside the snapshot's slot range [0, {snapshot.SlotCount}).";
					return false;
				}

				if (!seenFreeSlots.Add(freeSlot))
				{
					failureReason = $"Free slot {freeSlot} is declared more than once in the snapshot allocator state.";
					return false;
				}

				if (capturedSlots.Contains(freeSlot))
				{
					failureReason = $"Free slot {freeSlot} holds a captured record; the allocator state cannot alias live references.";
					return false;
				}
			}

			return true;
		}

		private void RestoreSnapshotCore(in IntrinsicRegistrySnapshot snapshot)
		{
			var capacity = Math.Max(snapshot.SlotCount, InitialSlotCapacity);

			headers = new IntrinsicRecordHeader[capacity];
			generations = new uint[capacity];
			leaseCounts = new int[capacity];
			slotCount = snapshot.SlotCount;

			Array.Copy(snapshot.Generations, 0, generations, 0, snapshot.SlotCount);

			freeSlots.Clear();

			// The captured free-slot stack is top-first; pushing bottom-first
			// rebuilds the same stack order, so slot reuse follows the captured
			// allocation sequence exactly.
			for (int i = snapshot.FreeSlots.Length - 1; i >= 0; i--)
				freeSlots.Push(snapshot.FreeSlots[i]);

			// Lineage is derived from the captured (published) records: retired
			// revisions are not snapshot content, so a definition extends from
			// its latest captured revision after the restore.
			definitions.Clear();

			foreach (var record in snapshot.Records)
			{
				var definitionId = new IntrinsicDefinitionId(record.DefinitionId);

				if (!definitions.TryGetValue(definitionId, out var lineage))
				{
					lineage = new DefinitionLineage();
					definitions[definitionId] = lineage;
				}

				lineage.SlotsByRevision[record.Revision] = record.Slot;

				if (record.Revision > lineage.LatestRevision)
					lineage.LatestRevision = record.Revision;
			}

			foreach (var record in snapshot.Records)
			{
				var definitionId = new IntrinsicDefinitionId(record.DefinitionId);
				var rowIndices = new int[record.ComponentIds.Length];

				for (int i = 0; i < record.ComponentIds.Length; i++)
				{
					var registration = components[record.ComponentIds[i]];
					rowIndices[i] = registration.Table.AddBoxed(record.ComponentValues[i]);
				}

				headers[record.Slot] = new IntrinsicRecordHeader
				{
					DefinitionId = definitionId,
					Revision = record.Revision,
					ComponentIds = (uint[])record.ComponentIds.Clone(),
					RowIndices = rowIndices,
					ContentHash = (byte[])record.ContentHash.Clone(),
					OwningDomain = record.OwningDomain,
					Lifecycle = IntrinsicRecordLifecycle.Published
				};

				leaseCounts[record.Slot] = 0;
			}

			// Operational lease state is not semantic: the restore invalidates
			// every pre-restore lease (bindings and snapshot retention
			// re-acquire after the transaction); the lease counter restarts.
			outstandingLeases.Clear();
			nextLeaseId = 1;
		}

		private Type ResolveDecodeComponentType(uint componentId)
			=> components.TryGetValue(componentId, out var registration) ? registration.ComponentType : null;

		private static string TypeName(Type componentType)
			=> componentType?.FullName ?? componentType?.Name;
	}
}