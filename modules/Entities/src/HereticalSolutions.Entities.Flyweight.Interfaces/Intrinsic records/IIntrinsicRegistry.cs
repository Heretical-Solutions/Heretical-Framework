using System;

using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Domain-scoped typed registry of immutable intrinsic records. Records are
	/// published as deeply immutable revisions of a definition; every component
	/// type belongs to exactly one component-ownership domain and a record's
	/// components must all belong to that same domain. Component registration
	/// precedes publication and assigns each component type its stable schema
	/// id, owning domain, and — for reference payloads — the required
	/// deep-freeze/canonicalization policy. Publication validates schema,
	/// domain, and payload contracts, freezes policy payloads so later caller
	/// mutation cannot alter the record, and computes the record's content
	/// hash; publishing a new revision never mutates a previous revision, and
	/// old revisions are retained until explicitly retired. Leases retain
	/// records against retirement; retirement bumps the slot generation so
	/// stale references stay invalid. The registry is single-consumer:
	/// structural operations (registration, publication, retirement) are
	/// boundary operations, and read-only views are valid until the next
	/// structural change.
	/// </summary>
	public interface IIntrinsicRegistry
	{
		/// <summary>
		/// Register a component type under its stable schema id, its owning
		/// domain, and — for reference payloads — the required
		/// deep-freeze/canonicalization policy. Unmanaged value types and
		/// strings need no policy; supplying one for them is a contract error.
		/// Conflicting schema ids, conflicting ownership, and live entity
		/// references anywhere in the component's value graph are programmer
		/// errors. Registration is idempotent for an identical re-registration
		/// of the same schema id.
		/// </summary>
		void RegisterComponent<T>(uint componentId, string owningDomain, IFlyweightPayloadPolicy payloadPolicy = null);

		/// <summary>
		/// Publish the first immutable revision of a new definition. The
		/// definition must not have been published before; use
		/// <see cref="PublishRevision"/> to extend an existing definition.
		/// </summary>
		IntrinsicRef Publish(IntrinsicDefinitionId definitionId, IReadOnlyList<IntrinsicComponentEntry> components);

		/// <summary>
		/// Publish the next immutable revision of an existing definition while
		/// its latest revision is live. The previous revision is retained, not
		/// mutated; references to it keep resolving its exact content.
		/// </summary>
		IntrinsicRef PublishRevision(IntrinsicDefinitionId definitionId, IReadOnlyList<IntrinsicComponentEntry> components);

		/// <summary>
		/// Resolve a reference to its record metadata. Fails for references
		/// that are invalid, foreign to this registry, stale (slot generation
		/// mismatch), retired, or naming a revision the slot no longer holds.
		/// </summary>
		bool TryResolve(in IntrinsicRef reference, out IntrinsicRecordInfo info);

		/// <summary>
		/// Resolve the live reference of one definition revision. Fails when
		/// the definition or revision is unknown or its record was retired.
		/// </summary>
		bool TryResolve(IntrinsicDefinitionId definitionId, uint revision, out IntrinsicRef reference);

		/// <summary>
		/// Read one component of a resolved record directly from the registry's
		/// typed storage without boxing. The returned read-only view is valid
		/// until the next structural change. The reference is passed by value so
		/// the returned view can be handed onward as a read-only reference to
		/// the caller's own execution phase. The component must be registered
		/// under the requested type and present in the record; an unresolvable
		/// reference, an absent component, or a type mismatch is a contract
		/// error.
		/// </summary>
		ref readonly T GetComponent<T>(IntrinsicRef reference, uint componentId);

		/// <summary>
		/// Read one component of a resolved record as a copy. Returns false
		/// when the reference does not resolve or the record does not carry the
		/// component — an ordinary resolution outcome, not a contract error.
		/// An unregistered schema id or a type mismatch is a contract error.
		/// </summary>
		bool TryGetComponent<T>(in IntrinsicRef reference, uint componentId, out T value);

		/// <summary>
		/// Resolve a registered component type to its stable schema id. Fails
		/// for types that are not registered.
		/// </summary>
		bool TryGetComponentId(Type componentType, out uint componentId);

		/// <summary>
		/// Resolve a registered component type to its stable registry-local
		/// ordinal: its zero-based position in registration order. Ordinals are
		/// assigned when a component registers and never change for the
		/// registry's lifetime (registration is append-only); they identify
		/// components in compact per-entity metadata such as suppression masks.
		/// Fails for types that are not registered.
		/// </summary>
		bool TryGetComponentOrdinal(Type componentType, out int ordinal);

		/// <summary>
		/// Resolve a registered schema id to its component type. Fails for ids
		/// that are not registered.
		/// </summary>
		bool TryGetComponentType(uint componentId, out Type componentType);

		/// <summary>
		/// Read the sorted component schema ids of a resolved record. The
		/// returned list is owned by the registry and must not be mutated.
		/// Fails for references that do not resolve.
		/// </summary>
		bool TryGetRecordComponentIds(in IntrinsicRef reference, out IReadOnlyList<uint> componentIds);

		/// <summary>
		/// Acquire a lifetime lease on a record, retaining it against
		/// retirement. Fails for references that do not resolve, and is a
		/// contract failure when the record's reference count would overflow.
		/// </summary>
		IntrinsicLease AcquireLease(in IntrinsicRef reference);

		/// <summary>
		/// Release a lease through its registry. Releasing an unissued,
		/// duplicate, stale, or foreign lease is a contract failure.
		/// </summary>
		void ReleaseLease(in IntrinsicLease lease);

		/// <summary>
		/// Retire a record when it has no live references: no outstanding
		/// leases (and, once bindings exist, no live bindings). Retirement
		/// bumps the slot generation so every stale reference stays invalid and
		/// frees the slot for reuse. Retiring a record that is still leased is
		/// refused.
		/// </summary>
		bool TryRetire(in IntrinsicRef reference);
	}
}