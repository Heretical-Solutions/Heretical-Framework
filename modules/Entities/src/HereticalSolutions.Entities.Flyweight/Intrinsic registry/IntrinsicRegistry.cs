using System;

using System.Collections.Generic;

using System.Reflection;
using System.Threading;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Domain-scoped typed registry of immutable intrinsic records: generation-safe
	/// references, definition identities with retained revisions, SHA-256 content
	/// hashes over canonical component encoding, typed per-component tables with
	/// unboxed read-only reads, component registration with deep-freeze/
	/// canonicalization policies for reference payloads, lifetime leases, and
	/// generation-bumping retirement. Single-consumer: structural operations
	/// (registration, publication, retirement) are boundary operations, and
	/// read-only views are valid until the next structural change.
	///
	/// Snapshot participation: the registry captures its complete semantic
	/// state (component catalog, every published record with its pinned content
	/// hash, and the allocator state), validates a captured snapshot before any
	/// write, restores it exactly into the issuing registry instance, holds
	/// retention leases on a snapshot's declared records, and decodes persisted
	/// payloads through its own component registrations. Operational state
	/// (live reference counts, outstanding leases, table row indices) is never
	/// serialized: a restore invalidates every pre-restore lease, and bindings
	/// plus snapshot retention re-acquire their leases afterward.
	/// </summary>
	public sealed partial class IntrinsicRegistry : IIntrinsicRegistry, IFlyweightRegistrySnapshotSource
	{
		private const uint ReservedComponentId = 0;

		private const int InitialSlotCapacity = 8;

		private static int nextRegistryEpoch;

		private readonly uint registryEpoch;

		private IntrinsicRecordHeader[] headers = new IntrinsicRecordHeader[InitialSlotCapacity];

		private uint[] generations = new uint[InitialSlotCapacity];

		private int[] leaseCounts = new int[InitialSlotCapacity];

		private int slotCount;

		private readonly Stack<int> freeSlots = new Stack<int>();

		private readonly Dictionary<IntrinsicDefinitionId, DefinitionLineage> definitions =
			new Dictionary<IntrinsicDefinitionId, DefinitionLineage>();

		private readonly Dictionary<uint, ComponentRegistration> components =
			new Dictionary<uint, ComponentRegistration>();

		private readonly Dictionary<Type, uint> componentIdsByType = new Dictionary<Type, uint>();

		private readonly Dictionary<long, IntrinsicLease> outstandingLeases =
			new Dictionary<long, IntrinsicLease>();

		private long nextLeaseId = 1;

		public IntrinsicRegistry()
		{
			registryEpoch = (uint)Interlocked.Increment(ref nextRegistryEpoch);
		}

		public void RegisterComponent<T>(uint componentId, string owningDomain, IFlyweightPayloadPolicy payloadPolicy = null)
		{
			if (string.IsNullOrWhiteSpace(owningDomain))
				throw new ArgumentException(
					"A component-ownership domain must be a non-empty, non-whitespace string.",
					nameof(owningDomain));

			if (componentId == ReservedComponentId)
				throw new ArgumentException(
					$"Component schema id {ReservedComponentId} is reserved; component schema ids start at 1.",
					nameof(componentId));

			var componentType = typeof(T);

			if (ContainsLiveEntityReference(componentType))
				throw new ArgumentException(
					$"Component type '{componentType}' carries a live entity reference; intrinsic records represent references to other content as stable content-definition identities, not entity references.");

			var isBuiltInPayload = IsBuiltInPayload(componentType);

			if (isBuiltInPayload && payloadPolicy != null)
				throw new ArgumentException(
					$"Component type '{componentType}' uses the built-in canonical encoding; no payload policy may be supplied for it.",
					nameof(payloadPolicy));

			if (!isBuiltInPayload && payloadPolicy == null)
				throw new ArgumentException(
					$"Reference payload component type '{componentType}' requires a registered deep-freeze/canonicalization policy.",
					nameof(payloadPolicy));

			if (components.TryGetValue(componentId, out var existing))
			{
				if (existing.ComponentType == componentType
					&& existing.OwningDomain == owningDomain
					&& ReferenceEquals(existing.PayloadPolicy, payloadPolicy))
					return;

				throw new ArgumentException(
					$"Component schema id {componentId} is already registered under a conflicting component type, owning domain, or payload policy.",
					nameof(componentId));
			}

			if (componentIdsByType.TryGetValue(componentType, out var existingId))
				throw new ArgumentException(
					$"Component type '{componentType}' is already registered under schema id {existingId}; one component type maps to exactly one schema id.",
					nameof(componentId));

			components[componentId] = new ComponentRegistration
			{
				ComponentId = componentId,
				ComponentType = componentType,
				OwningDomain = owningDomain,
				PayloadPolicy = payloadPolicy,
				Table = new IntrinsicTable<T>(),
				Ordinal = components.Count
			};

			componentIdsByType[componentType] = componentId;
		}

		public IntrinsicRef Publish(IntrinsicDefinitionId definitionId, IReadOnlyList<IntrinsicComponentEntry> components)
		{
			if (definitions.ContainsKey(definitionId))
				throw new InvalidOperationException(
					$"Definition '{definitionId}' is already published; extend it with PublishRevision.");

			return PublishCore(definitionId, components, isNewDefinition: true);
		}

		public IntrinsicRef PublishRevision(IntrinsicDefinitionId definitionId, IReadOnlyList<IntrinsicComponentEntry> components)
		{
			if (!definitions.TryGetValue(definitionId, out var lineage))
				throw new InvalidOperationException(
					$"Definition '{definitionId}' has not been published.");

			var latestSlot = lineage.SlotsByRevision[lineage.LatestRevision];

			var latestHeader = headers[latestSlot];

			if (latestHeader.Lifecycle != IntrinsicRecordLifecycle.Published
				|| latestHeader.DefinitionId != definitionId
				|| latestHeader.Revision != lineage.LatestRevision)
				throw new InvalidOperationException(
					$"Definition '{definitionId}' has no live revision to extend; its latest revision was retired.");

			return PublishCore(definitionId, components, isNewDefinition: false);
		}

		public bool TryResolve(in IntrinsicRef reference, out IntrinsicRecordInfo info)
		{
			info = default;

			if (!TryResolveHeader(reference, out var header, out _))
				return false;

			info = new IntrinsicRecordInfo(
				header.DefinitionId,
				header.Revision,
				header.ContentHash,
				header.OwningDomain);
			return true;
		}

		public bool TryResolve(IntrinsicDefinitionId definitionId, uint revision, out IntrinsicRef reference)
		{
			reference = IntrinsicRef.None;

			if (!definitions.TryGetValue(definitionId, out var lineage))
				return false;

			if (!lineage.SlotsByRevision.TryGetValue(revision, out var slot))
				return false;

			if (slot < 0 || slot >= slotCount)
				return false;

			var header = headers[slot];

			if (header.Lifecycle != IntrinsicRecordLifecycle.Published)
				return false;

			if (header.DefinitionId != definitionId || header.Revision != revision)
				return false;

			reference = new IntrinsicRef(registryEpoch, slot, generations[slot], revision);
			return true;
		}

		public ref readonly T GetComponent<T>(IntrinsicRef reference, uint componentId)
		{
			if (!TryResolveHeader(reference, out var header, out _))
				throw new InvalidOperationException(
					$"Intrinsic reference {reference} does not resolve in this registry.");

			if (!TryFindRow(header, componentId, out var row))
				throw new KeyNotFoundException(
					$"Component schema id {componentId} is not present in record {reference}.");

			if (!components.TryGetValue(componentId, out var registration))
				throw new KeyNotFoundException(
					$"Component schema id {componentId} is not registered.");

			if (registration.ComponentType != typeof(T))
				throw new ArgumentException(
					$"Component schema id {componentId} is registered as '{registration.ComponentType}', not '{typeof(T)}'.");

			var table = (IntrinsicTable<T>)registration.Table;
			return ref table.GetRow(row);
		}

		public bool TryGetComponent<T>(in IntrinsicRef reference, uint componentId, out T value)
		{
			value = default;

			if (!TryResolveHeader(reference, out var header, out _))
				return false;

			if (!TryFindRow(header, componentId, out var row))
				return false;

			if (!components.TryGetValue(componentId, out var registration))
				throw new KeyNotFoundException(
					$"Component schema id {componentId} is not registered.");

			if (registration.ComponentType != typeof(T))
				throw new ArgumentException(
					$"Component schema id {componentId} is registered as '{registration.ComponentType}', not '{typeof(T)}'.");

			var table = (IntrinsicTable<T>)registration.Table;
			value = table.GetRow(row);
			return true;
		}

		public bool TryGetComponentId(Type componentType, out uint componentId)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			return componentIdsByType.TryGetValue(componentType, out componentId);
		}

		public bool TryGetComponentOrdinal(Type componentType, out int ordinal)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			ordinal = -1;

			if (!componentIdsByType.TryGetValue(componentType, out var componentId))
				return false;

			if (!components.TryGetValue(componentId, out var registration))
				return false;

			ordinal = registration.Ordinal;
			return true;
		}

		public bool TryGetComponentType(uint componentId, out Type componentType)
		{
			if (components.TryGetValue(componentId, out var registration))
			{
				componentType = registration.ComponentType;
				return true;
			}

			componentType = null;
			return false;
		}

		/// <summary>
		/// Internal (same-assembly): resolves the full registration behind a
		/// component schema id — component type, owning domain, stable ordinal,
		/// and payload policy — so the catalog builder can reproduce the exact
		/// policy-aware canonical encoding the content hash pins.
		/// </summary>
		internal bool TryGetComponentRegistration(uint componentId, out ComponentRegistration registration)
			=> components.TryGetValue(componentId, out registration);

		public bool TryGetRecordComponentIds(in IntrinsicRef reference, out IReadOnlyList<uint> componentIds)
		{
			componentIds = null;

			if (!TryResolveHeader(reference, out var header, out _))
				return false;

			componentIds = header.ComponentIds;
			return true;
		}

		public IntrinsicLease AcquireLease(in IntrinsicRef reference)
		{
			if (!TryResolveHeader(reference, out _, out var slot))
				throw new InvalidOperationException(
					$"Intrinsic reference {reference} does not resolve in this registry.");

			if (leaseCounts[slot] == int.MaxValue)
				throw new OverflowException(
					$"Record {reference} reached the maximum reference count.");

			var lease = new IntrinsicLease(nextLeaseId++, this, reference);
			leaseCounts[slot]++;
			outstandingLeases[lease.LeaseId] = lease;
			return lease;
		}

		public void ReleaseLease(in IntrinsicLease lease)
		{
			if (!ReferenceEquals(lease.Registry, this))
				throw new InvalidOperationException(
					"The intrinsic lease belongs to a different registry.");

			if (lease.LeaseId <= 0 || !outstandingLeases.TryGetValue(lease.LeaseId, out var outstanding))
				throw new InvalidOperationException(
					$"Intrinsic lease {lease.LeaseId} was already released or was never issued.");

			if (!outstanding.Equals(lease))
				throw new InvalidOperationException(
					$"Intrinsic lease {lease.LeaseId} does not match the issued lease.");

			var slot = lease.Reference.Slot;

			if (generations[slot] != lease.Reference.Generation)
				throw new InvalidOperationException(
					$"Intrinsic lease {lease.LeaseId} is stale: its record's slot generation changed.");

			if (leaseCounts[slot] <= 0)
				throw new InvalidOperationException(
					$"Intrinsic lease release underflowed the reference count for slot {slot}.");

			leaseCounts[slot]--;
			outstandingLeases.Remove(lease.LeaseId);
		}

		public bool TryRetire(in IntrinsicRef reference)
		{
			if (!TryResolveHeader(reference, out _, out var slot))
				return false;

			if (leaseCounts[slot] > 0)
				return false;

			headers[slot].Lifecycle = IntrinsicRecordLifecycle.Retired;
			generations[slot]++;
			leaseCounts[slot] = 0;
			freeSlots.Push(slot);
			return true;
		}

		private IntrinsicRef PublishCore(
			IntrinsicDefinitionId definitionId,
			IReadOnlyList<IntrinsicComponentEntry> components,
			bool isNewDefinition)
		{
			if (components == null || components.Count == 0)
				throw new ArgumentException("A record must carry at least one component.", nameof(components));

			var ordered = new List<(ComponentRegistration Registration, object Value)>(components.Count);
			var seenIds = new HashSet<uint>(components.Count);
			string owningDomain = null;

			foreach (var entry in components)
			{
				if (!seenIds.Add(entry.ComponentId))
					throw new ArgumentException(
						$"Component schema id {entry.ComponentId} appears more than once in the record.",
						nameof(components));

				if (!this.components.TryGetValue(entry.ComponentId, out var registration))
					throw new ArgumentException(
						$"Component schema id {entry.ComponentId} is not registered.",
						nameof(components));

				if (entry.Value == null)
					throw new ArgumentException(
						$"Component schema id {entry.ComponentId} requires a value.",
						nameof(components));

				if (entry.Value.GetType() != registration.ComponentType)
					throw new ArgumentException(
						$"Component schema id {entry.ComponentId} expects '{registration.ComponentType}' but received '{entry.Value.GetType()}'.",
						nameof(components));

				if (owningDomain == null)
					owningDomain = registration.OwningDomain;
				else if (owningDomain != registration.OwningDomain)
					throw new ArgumentException(
						$"Record components must share one component-ownership domain: '{registration.ComponentType}' belongs to '{registration.OwningDomain}' while the record's domain is '{owningDomain}'.",
						nameof(components));

				var frozen = registration.PayloadPolicy != null
					? FreezePayload(registration, entry.Value)
					: entry.Value;

				ordered.Add((registration, frozen));
			}

			ordered.Sort((left, right) => left.Registration.ComponentId.CompareTo(right.Registration.ComponentId));

			var sortedIds = new uint[ordered.Count];
			var canonicalBytes = new byte[ordered.Count][];

			for (int i = 0; i < ordered.Count; i++)
			{
				var registration = ordered[i].Registration;
				var value = ordered[i].Value;

				sortedIds[i] = registration.ComponentId;
				canonicalBytes[i] = registration.PayloadPolicy != null
					? registration.PayloadPolicy.GetCanonicalBytes(value)
					: IntrinsicContentHash.GetBuiltInCanonicalBytes(registration.ComponentType, value);

				if (canonicalBytes[i] == null)
					throw new ArgumentException(
						$"Payload policy for component '{registration.ComponentType}' returned null canonical bytes.",
						nameof(components));
			}

			DefinitionLineage lineage;
			uint revision;

			if (isNewDefinition)
			{
				lineage = new DefinitionLineage();
				revision = 1;
			}
			else
			{
				lineage = definitions[definitionId];
				revision = lineage.LatestRevision + 1;
			}

			var contentHash = IntrinsicContentHash.Compute(definitionId, revision, sortedIds, canonicalBytes);

			int slot = AllocateSlot();
			leaseCounts[slot] = 0;

			var rowIndices = new int[ordered.Count];
			for (int i = 0; i < ordered.Count; i++)
				rowIndices[i] = ordered[i].Registration.Table.AddBoxed(ordered[i].Value);

			headers[slot] = new IntrinsicRecordHeader
			{
				DefinitionId = definitionId,
				Revision = revision,
				ComponentIds = sortedIds,
				RowIndices = rowIndices,
				ContentHash = contentHash,
				OwningDomain = owningDomain,
				Lifecycle = IntrinsicRecordLifecycle.Published
			};

			if (isNewDefinition)
				definitions[definitionId] = lineage;

			lineage.LatestRevision = revision;
			lineage.SlotsByRevision[revision] = slot;

			return new IntrinsicRef(registryEpoch, slot, generations[slot], revision);
		}

		private static object FreezePayload(ComponentRegistration registration, object value)
		{
			var frozen = registration.PayloadPolicy.Freeze(value);

			if (frozen == null || frozen.GetType() != registration.ComponentType)
				throw new ArgumentException(
					$"Payload policy for component '{registration.ComponentType}' returned null or a mismatched type from Freeze.");

			return frozen;
		}

		private int AllocateSlot()
		{
			if (freeSlots.Count > 0)
				return freeSlots.Pop();

			if (slotCount == headers.Length)
			{
				Array.Resize(ref headers, headers.Length * 2);
				Array.Resize(ref generations, generations.Length * 2);
				Array.Resize(ref leaseCounts, leaseCounts.Length * 2);
			}

			return slotCount++;
		}

		private bool TryResolveHeader(in IntrinsicRef reference, out IntrinsicRecordHeader header, out int slot)
		{
			header = default;
			slot = -1;

			if (reference.RegistryEpoch != registryEpoch)
				return false;

			if (reference.Slot < 0 || reference.Slot >= slotCount)
				return false;

			if (generations[reference.Slot] != reference.Generation)
				return false;

			var candidate = headers[reference.Slot];

			if (candidate.Lifecycle != IntrinsicRecordLifecycle.Published)
				return false;

			if (candidate.Revision != reference.Revision)
				return false;

			header = candidate;
			slot = reference.Slot;
			return true;
		}

		private static bool TryFindRow(in IntrinsicRecordHeader header, uint componentId, out int row)
		{
			row = -1;

			var ids = header.ComponentIds;
			int low = 0;
			int high = ids.Length - 1;

			while (low <= high)
			{
				int mid = low + ((high - low) / 2);
				int comparison = ids[mid].CompareTo(componentId);

				if (comparison == 0)
				{
					row = header.RowIndices[mid];
					return true;
				}

				if (comparison < 0)
					low = mid + 1;
				else
					high = mid - 1;
			}

			return false;
		}

		private static bool ContainsLiveEntityReference(Type componentType)
		{
			return ScanForLiveEntityReference(componentType, new HashSet<Type>());
		}

		private static bool ScanForLiveEntityReference(Type type, HashSet<Type> visited)
		{
			if (type == typeof(EntityRef) || type == typeof(UniverseEntityRef))
				return true;

			if (!visited.Add(type))
				return false;

			var elementType = type.GetElementType();

			if (elementType != null && ScanForLiveEntityReference(elementType, visited))
				return true;

			foreach (var genericArgument in type.GetGenericArguments())
			{
				if (ScanForLiveEntityReference(genericArgument, visited))
					return true;
			}

			foreach (var field in type.GetFields(
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (field.FieldType == typeof(string))
					continue;

				if (ScanForLiveEntityReference(field.FieldType, visited))
					return true;
			}

			return false;
		}

		private static bool IsBuiltInPayload(Type componentType)
		{
			if (componentType == typeof(string) || IsUnmanagedType(componentType))
				return true;

			return IsUnmanagedOrStringGraph(componentType);
		}

		private static bool IsUnmanagedType(Type type)
		{
			if (type.IsPointer || type == typeof(IntPtr) || type == typeof(UIntPtr))
				return false;

			if (type.IsPrimitive || type.IsEnum)
				return true;

			if (!type.IsValueType)
				return false;

			foreach (var field in type.GetFields(
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (!IsUnmanagedType(field.FieldType))
					return false;
			}

			return true;
		}

		private static bool IsUnmanagedOrStringGraph(Type type)
		{
			if (type == typeof(string))
				return true;

			if (type.IsPointer || type == typeof(IntPtr) || type == typeof(UIntPtr))
				return false;

			if (IsUnmanagedType(type))
				return true;

			if (!type.IsValueType)
				return false;

			foreach (var field in type.GetFields(
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (!IsUnmanagedOrStringGraph(field.FieldType))
					return false;
			}

			return true;
		}

		private sealed class DefinitionLineage
		{
			public readonly Dictionary<uint, int> SlotsByRevision = new Dictionary<uint, int>();

			public uint LatestRevision;
		}
	}
}