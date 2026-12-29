using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Ring-buffer store of per-tick universe snapshots for one
	/// <see cref="EntityUniverse"/>: the universe-wide capture barrier and
	/// restore transaction composed over each domain's per-domain
	/// <see cref="SnapshotRingBuffer"/> (the single-manager snapshot engine,
	/// composed unchanged — its declared coverage, copy policy, and reconcile
	/// semantics apply to every domain world).
	///
	/// Capture barrier: a capture proceeds only when the universe is
	/// quiescent — the structural command queue is drained and no in-flight
	/// operation exists (no tombstoned record mid-despawn, no Creating or
	/// Detaching membership). A non-quiescent capture throws before any state
	/// is written. Capture then captures every registered domain's world at
	/// the tick through the domain's ring, and stores the composed
	/// <see cref="UniverseSnapshot"/>. A domain capture that fails (for
	/// example an undeclared reference-type component value) propagates before
	/// the universe snapshot is stored; per-domain rings may already hold the
	/// tick, and restoring that tick fails honestly because the universe ring
	/// holds nothing.
	///
	/// Restore transaction: restore validates the snapshot schema version and
	/// universe id, validates the complete restore plan (every captured domain
	/// still registered with the captured world identity, every captured
	/// ownership registration and projected-component definition still present
	/// identically, every captured bridge-projection source domain still
	/// registered, and the captured canonical references, memberships, ledger
	/// entries, and allocator state internally consistent) before any write,
	/// then applies the captured canonical universe state and reconciles every
	/// captured domain through its ring. A failed restore never reports
	/// success: it returns false when any validation, reconcile, or component
	/// write fails, and throws when a required domain respawn fails (the
	/// single-manager respawn contract). A failed restore may leave partially
	/// reconciled state — the universe must not be trusted until a subsequent
	/// restore succeeds or the universe is replaced from a clean instance.
	/// Validation-phase failures (version, universe id, plan, evicted tick)
	/// write nothing.
	///
	/// Restoring the tick that is already active is a documented rebuild and
	/// is idempotent, mirroring the single-manager contract. Restore clears
	/// the structural command queue — the captured queue state is empty
	/// because the capture barrier requires a drained queue. Bridge projection
	/// mappings are outside the snapshot contract: bridge instances are
	/// caller-owned live objects whose registrations persist through restore
	/// and whose mappings the next bridge sync reconciles.
	///
	/// Eviction: the store retains the last <see cref="Capacity"/> captured
	/// ticks of the universe ring; each domain ring retains its own last
	/// <see cref="Capacity"/> ticks. Captures run in lockstep over every
	/// domain, so both retentions advance together; <see cref="Prune"/> and
	/// <see cref="Clear"/> drop both. Restoring an evicted or pruned tick
	/// fails honestly without writing anything.
	///
	/// Copy policy for component values is per domain: register translators or
	/// shareable declarations through
	/// <see cref="RegisterCopyTranslator"/> and
	/// <see cref="AllowSharedComponent"/>, which forward to the domain's ring;
	/// the single-manager copy policy then applies unchanged at universe
	/// capture and restore.
	///
	/// Flyweight participation: attach intrinsic registries through
	/// <see cref="AttachFlyweightRegistry"/> and binding surfaces through
	/// <see cref="AttachFlyweightBindingSource"/>. Capture snapshots every
	/// attached registry's complete semantic state and holds retention leases
	/// on the snapshot's declared records until that snapshot is overwritten,
	/// evicted, pruned, or cleared. Restore validates every declared registry
	/// section (schema, catalog compatibility, pinned content hashes, allocator
	/// sanity) and every binding declaration before any write, rebuilds each
	/// registry exactly before applying the canonical state, and after the
	/// domain reconcile rebuilds the binding surfaces' retention leases and
	/// re-acquires snapshot retention for every retained tick. Operational
	/// registry state (live reference counts, outstanding leases, table row
	/// indices) is never serialized; a restore invalidates every pre-restore
	/// lease.
	///
	/// Single-threaded contract: the universe is not thread-safe; drive
	/// capture, restore, and replay from one thread.
	/// </summary>
	public sealed class UniverseSnapshotStore
	{
		/// <summary>
		/// The schema version stamped into every captured snapshot and
		/// required by every restore. A snapshot carrying any other version is
		/// rejected before any write.
		/// </summary>
		public const int CurrentSchemaVersion = 1;

		private readonly EntityUniverse _universe;
		private readonly int _capacity;
		private readonly Dictionary<uint, UniverseSnapshot> _byTick = new Dictionary<uint, UniverseSnapshot>();
		private readonly Queue<uint> _evictionOrder = new Queue<uint>();
		private readonly Dictionary<int, SnapshotRingBuffer> _domainRings = new Dictionary<int, SnapshotRingBuffer>();
		private readonly List<uint> _pruneScratch = new List<uint>();
		private readonly List<IFlyweightRegistrySnapshotSource> _flyweightRegistrySources =
			new List<IFlyweightRegistrySnapshotSource>();
		private readonly List<(int DomainId, IFlyweightBindingSnapshotSource Source)> _flyweightBindingSources =
			new List<(int DomainId, IFlyweightBindingSnapshotSource Source)>();
		private readonly Dictionary<uint, IntrinsicLease[]> _flyweightRetention =
			new Dictionary<uint, IntrinsicLease[]>();

		public UniverseSnapshotStore(EntityUniverse universe, int capacity = 64)
		{
			_universe = universe ?? throw new ArgumentNullException(nameof(universe));
			_capacity = Math.Max(1, capacity);
		}

		/// <summary>Maximum number of retained universe ticks.</summary>
		public int Capacity => _capacity;

		/// <summary>The oldest universe tick still retained. 0 when empty.</summary>
		public uint OldestTick => _evictionOrder.Count > 0 ? _evictionOrder.Peek() : 0;

		/// <summary>The newest captured universe tick. 0 when empty.</summary>
		public uint NewestTick { get; private set; }

		/// <summary>
		/// Registers a deep-copy translator for a reference-type component
		/// type in a domain: the translator receives the live (or captured)
		/// boxed value and must return an isolated copy; it is applied at
		/// capture and again at restore by the domain's ring, so live state and
		/// stored snapshots never alias each other through that type. An
		/// unknown domain is a programmer error and throws.
		/// </summary>
		public void RegisterCopyTranslator(int domainId, Type componentType, Func<object, object> copy)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (copy == null)
				throw new ArgumentNullException(nameof(copy));

			GetOrCreateDomainRing(domainId).RegisterCopyTranslator(componentType, copy);
		}

		/// <summary>
		/// Declares a component type immutable/shareable in a domain: its
		/// reference is captured and restored by reference, shared between the
		/// snapshot and live state by design. An unknown domain is a programmer
		/// error and throws.
		/// </summary>
		public void AllowSharedComponent(int domainId, Type componentType)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			GetOrCreateDomainRing(domainId).AllowSharedComponent(componentType);
		}

		/// <summary>
		/// Attaches an intrinsic registry as a flyweight snapshot participant:
		/// every capture snapshots the registry's complete semantic state
		/// (component catalog, every published record with its pinned content
		/// hash, and the allocator state), holds retention leases on the
		/// snapshot's declared records until that snapshot is overwritten,
		/// evicted, pruned, or cleared, and every restore validates and rebuilds
		/// the registry before any universe write. A snapshot restores into the
		/// registry instance that captured it (the registry epoch check), so a
		/// registry snapshot loaded against a different registry instance fails
		/// honestly before any write. Attaching the same source twice is a
		/// programmer error and throws.
		/// </summary>
		public void AttachFlyweightRegistry(IFlyweightRegistrySnapshotSource source)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			foreach (var existing in _flyweightRegistrySources)
			{
				if (ReferenceEquals(existing, source))
					throw new ArgumentException(
						"The flyweight registry snapshot source is already attached.",
						nameof(source));
			}

			_flyweightRegistrySources.Add(source);
		}

		/// <summary>
		/// Attaches a flyweight binding snapshot source to a domain: every
		/// capture declares the domain's resolvable bindings (exact record
		/// references, binding versions, and suppression state) so the snapshot
		/// names which registry records it retains and validates; every restore
		/// rebuilds the source's binding retention leases after the registry
		/// restore invalidated them. The source must be the domain's flyweight
		/// binding surface and must share the registry instance attached through
		/// <see cref="AttachFlyweightRegistry"/>. A source may be attached to
		/// only one domain, and the same source twice, is a programmer error
		/// and throws.
		/// </summary>
		public void AttachFlyweightBindingSource(int domainId, IFlyweightBindingSnapshotSource source)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			foreach (var existing in _flyweightBindingSources)
			{
				if (ReferenceEquals(existing.Source, source))
					throw new ArgumentException(
						"The flyweight binding snapshot source is already attached.",
						nameof(source));

				if (existing.DomainId == domainId)
					throw new ArgumentException(
						$"A flyweight binding snapshot source is already attached to domain {domainId}.",
						nameof(domainId));
			}

			_flyweightBindingSources.Add((domainId, source));
		}

		/// <summary>
		/// Captures the complete declared universe state at the tick, behind
		/// the capture barrier: throws when the universe is disposed or the
		/// universe is not quiescent (a pending structural command, a
		/// despawn in progress, or an in-flight deferred attach/detach).
		/// Throws when a domain's reference-type component value has no
		/// declared copy policy — the throw happens before the universe
		/// snapshot is stored, so the universe ring is left unchanged.
		/// Flyweight participation: every attached intrinsic registry's
		/// semantic state is captured with retention leases on its declared
		/// records, and every attached binding source's resolvable bindings are
		/// declared; a retention failure releases the leases already acquired
		/// and propagates before the snapshot is stored.
		/// </summary>
		public void Capture(uint tick)
		{
			if (_universe.IsDisposed)
			{
				throw new InvalidOperationException(
					$"The universe is disposed; universe capture is not permitted.");
			}

			var violation = _universe.GetCaptureBarrierViolation();
			if (violation != null)
				throw new InvalidOperationException(violation);

			var domainIds = _universe.GetRegisteredDomainIds();
			var rings = new List<SnapshotRingBuffer>(domainIds.Count);

			foreach (var domainId in domainIds)
			{
				var ring = GetOrCreateDomainRing(domainId);
				rings.Add(ring);
				ring.Capture(tick);
			}

			var snapshot = _universe.CollectSnapshotData(tick);
			var domains = new UniverseDomainSnapshot[domainIds.Count];

			for (int i = 0; i < domainIds.Count; i++)
			{
				if (!rings[i].TryGet(tick, out var world))
				{
					throw new InvalidOperationException(
						$"The domain {domainIds[i]} ring does not hold the just-captured tick {tick}.");
				}

				domains[i] = new UniverseDomainSnapshot
				{
					DomainId = domainIds[i],
					World = world
				};
			}

			snapshot.Domains = domains;

			// Flyweight capture: every attached registry's complete semantic
			// state plus retention leases on its declared records, and every
			// attached binding source's declarations. The capture runs behind
			// the same quiescent barrier; a retention failure releases the
			// leases already acquired and propagates before the snapshot is
			// stored.
			var retention = CaptureFlyweightSections(snapshot);

			Store(tick, snapshot);

			if (retention.Length > 0)
				_flyweightRetention[tick] = retention;
		}

		/// <summary>
		/// Fetch a retained universe snapshot. False when the tick has been
		/// evicted or pruned. Retained records are caller-held ring data and
		/// remain queryable after the universe is disposed; capture and
		/// restore are refused.
		/// </summary>
		public bool TryGet(uint tick, out UniverseSnapshot snapshot)
			=> _byTick.TryGetValue(tick, out snapshot);

		/// <summary>
		/// Restore the universe to the snapshot at the given tick: the
		/// validation phase (schema version, universe id, complete restore
		/// plan, per-domain retention, and the flyweight sections — registry
		/// catalog compatibility, pinned content hashes, allocator sanity, and
		/// binding-declaration resolution) runs before any write, then every
		/// participating registry is rebuilt exactly, the captured canonical
		/// state is applied, every captured domain is reconciled through its
		/// ring, and the binding surfaces rebuild their retention leases.
		/// False when the universe is disposed, the tick was evicted, the
		/// schema version or universe id does not match, the restore plan is
		/// invalid, a flyweight section fails validation, a registry restore
		/// fails, or any reconcile step fails; throws when a required domain
		/// respawn failed. A flyweight validation or registry-restore failure
		/// writes nothing; a reconcile failure may leave partially reconciled
		/// state — the universe must not be trusted until a subsequent restore
		/// succeeds. Restoring the active tick is an idempotent rebuild.
		/// </summary>
		public bool Restore(uint tick)
		{
			if (_universe.IsDisposed)
				return false;

			if (!_byTick.TryGetValue(tick, out var snapshot))
				return false;

			// Validation phase: nothing is written before the whole plan
			// validates, so a rejected restore leaves the universe untouched.
			if (snapshot.SchemaVersion != CurrentSchemaVersion)
				return false;

			if (snapshot.UniverseId != _universe.UniverseId)
				return false;

			if (snapshot.CanonicalEntities == null || snapshot.Domains == null)
				return false;

			if (!_universe.ValidateRestorePlan(snapshot))
				return false;

			// Materialize the per-domain plan: every captured domain must hold
			// its own world snapshot at this tick.
			foreach (var domain in snapshot.Domains)
			{
				if (!_domainRings.TryGetValue(domain.DomainId, out var ring))
					return false;

				if (!ring.TryGet(tick, out _))
					return false;
			}

			// Flyweight validation: every declared registry section pairs with
			// an attached source and validates against it, and every binding
			// declaration resolves in a declared record set. This runs before
			// any write, so a missing record, a content-hash mismatch, or a
			// catalog incompatibility leaves the universe untouched.
			if (!ValidateFlyweightSections(snapshot))
				return false;

			// Flyweight registry restore: every participating registry is
			// rebuilt exactly (records at their captured slots and generations,
			// allocator state restored so stale references keep failing) before
			// any universe write. A registry restore failure writes nothing.
			foreach (var section in snapshot.FlyweightRegistries ?? Array.Empty<IntrinsicRegistrySnapshot>())
			{
				var source = FindFlyweightRegistrySource(section.RegistryEpoch);

				if (source == null)
					return false;

				if (!source.TryRestoreSnapshot(section, out _))
					return false;
			}

			// Apply: the captured canonical universe state, then each domain's
			// reconcile. A reconcile failure makes the result honestly false;
			// a failed respawn throws (the single-manager contract).
			_universe.ApplyRestoreData(snapshot);

			bool allOk = true;

			foreach (var domain in snapshot.Domains)
			{
				if (!_domainRings[domain.DomainId].Restore(tick))
					allOk = false;
			}

			// Post-restore validation: every captured canonical entity is
			// registered and every membership resolves in its domain.
			foreach (var entitySnap in snapshot.CanonicalEntities)
			{
				if (!_universe.IsCanonicalRegistered(entitySnap.Entity))
				{
					allOk = false;
					continue;
				}

				foreach (var membership in entitySnap.Memberships)
				{
					if (!_universe.TryResolveLive(entitySnap.Entity, membership.DomainId, out _))
					{
						allOk = false;
						break;
					}
				}
			}

			// Flyweight lease reconstruction: the registry restore reset the
			// registries' lease state, so every binding surface rebuilds its
			// retention leases from the restored bindings, and the store
			// re-acquires snapshot retention for every retained tick.
			RebuildFlyweightBindingLeases();
			ReacquireFlyweightRetention();

			return allOk;
		}

		/// <summary>
		/// Restore a loaded snapshot record through the settled restore
		/// transaction: the record (schema version, universe id, and complete
		/// restore plan), the injectability of every captured domain, and the
		/// flyweight sections (registry pairing, catalog compatibility, pinned
		/// content hashes, allocator sanity, and binding-declaration
		/// resolution) are validated before any ring write, and the record's
		/// captured domains must cover every domain registered on the universe
		/// (mirroring the capture's all-registered-domains invariant — a forged
		/// or truncated record naming fewer domains than the universe registers
		/// is rejected before any ring write). The record and its per-domain
		/// world snapshots are then retained under the same overwrite/eviction
		/// rules as a capture, and the captured canonical state is applied and
		/// every domain is reconciled through the settled restore path — one
		/// reconcile engine and one copy-policy path as an in-ring restore.
		/// Returns false when the universe is disposed, the record is rejected,
		/// or any reconcile step fails; throws when a required domain respawn
		/// fails (the settled respawn contract). A validation-phase failure
		/// writes nothing.
		/// </summary>
		internal bool RestoreLoadedSnapshot(UniverseSnapshot snapshot)
		{
			if (_universe.IsDisposed)
				return false;

			if (snapshot == null
				|| snapshot.SchemaVersion != CurrentSchemaVersion
				|| snapshot.UniverseId != _universe.UniverseId
				|| snapshot.CanonicalEntities == null
				|| snapshot.Domains == null)
				return false;

			if (!_universe.ValidateRestorePlan(snapshot))
				return false;

			var registeredDomainIds = _universe.GetRegisteredDomainIds();

			foreach (var registeredDomainId in registeredDomainIds)
			{
				bool covered = false;

				foreach (var domain in snapshot.Domains)
				{
					if (domain.DomainId == registeredDomainId)
					{
						covered = true;
						break;
					}
				}

				if (!covered)
					return false;
			}

			// Pre-check injectability before any ring write: every captured
			// domain must be registered and its world record must be storable.
			foreach (var domain in snapshot.Domains)
			{
				if (!_universe.TryGetRegisteredDomain(domain.DomainId, out _))
					return false;

				var world = domain.World;
				if (world == null || world.Entities == null || world.Tick != snapshot.Tick)
					return false;

				for (int i = 0; i < world.Entities.Length; i++)
					if (world.Entities[i].Components == null)
						return false;
			}

			// Flyweight validation before any ring write: a loaded record whose
			// registry sections do not pair with attached sources, whose
			// content hashes do not verify, or whose binding declarations do
			// not resolve is rejected before the record is retained.
			if (!ValidateFlyweightSections(snapshot))
				return false;

			// Retain the loaded record and its per-domain world snapshots under
			// the same overwrite/eviction rules as a capture.
			Store(snapshot.Tick, snapshot);

			foreach (var domain in snapshot.Domains)
			{
				if (!GetOrCreateDomainRing(domain.DomainId).TryStore(snapshot.Tick, domain.World))
					return false;
			}

			// The settled restore transaction: validation, apply, reconcile.
			return Restore(snapshot.Tick);
		}

		/// <summary>
		/// Drop all universe snapshots and per-domain world snapshots older
		/// than <paramref name="oldestKeepTick"/>, releasing their flyweight
		/// retention leases.
		/// </summary>
		public void Prune(uint oldestKeepTick)
		{
			_pruneScratch.Clear();
			foreach (var tick in _evictionOrder)
			{
				if (tick < oldestKeepTick)
					_pruneScratch.Add(tick);
			}

			foreach (var tick in _pruneScratch)
			{
				_byTick.Remove(tick);
				ReleaseRetention(tick);
			}

			if (_pruneScratch.Count > 0)
			{
				var remaining = _evictionOrder.ToArray();
				_evictionOrder.Clear();
				foreach (var tick in remaining)
				{
					if (tick >= oldestKeepTick)
						_evictionOrder.Enqueue(tick);
				}
			}

			foreach (var ring in _domainRings.Values)
				ring.Prune(oldestKeepTick);
		}

		/// <summary>
		/// Clear every retained universe snapshot and every per-domain world
		/// snapshot, releasing all flyweight retention leases.
		/// </summary>
		public void Clear()
		{
			_byTick.Clear();
			_evictionOrder.Clear();
			NewestTick = 0;
			ReleaseAllRetention();

			foreach (var ring in _domainRings.Values)
				ring.Clear();
		}

		private SnapshotRingBuffer GetOrCreateDomainRing(int domainId)
		{
			if (_domainRings.TryGetValue(domainId, out var existing))
				return existing;

			if (!_universe.TryGetRegisteredDomain(domainId, out var manager))
			{
				throw new InvalidOperationException(
					$"Domain {domainId} is not registered with universe {_universe.UniverseId}.");
			}

			var ring = new SnapshotRingBuffer(manager, _capacity);
			_domainRings[domainId] = ring;
			return ring;
		}

		private void Store(uint tick, UniverseSnapshot snapshot)
		{
			if (_byTick.ContainsKey(tick))
			{
				ReleaseRetention(tick);
				_byTick[tick] = snapshot; // re-capture of the same tick overwrites
			}
			else
			{
				_byTick[tick] = snapshot;
				_evictionOrder.Enqueue(tick);

				while (_evictionOrder.Count > _capacity)
				{
					var evicted = _evictionOrder.Dequeue();
					_byTick.Remove(evicted);
					ReleaseRetention(evicted);
				}
			}

			if (tick > NewestTick)
				NewestTick = tick;
		}

		private IntrinsicLease[] CaptureFlyweightSections(UniverseSnapshot snapshot)
		{
			var retention = new List<IntrinsicLease>();

			try
			{
				if (_flyweightRegistrySources.Count > 0)
				{
					var registries = new List<IntrinsicRegistrySnapshot>(_flyweightRegistrySources.Count);

					foreach (var source in _flyweightRegistrySources)
					{
						var section = source.CaptureSnapshot();

						if (!source.TryAcquireSnapshotLeases(section, out var leases, out var failureReason))
							throw new InvalidOperationException(
								$"Flyweight snapshot retention failed for registry epoch {section.RegistryEpoch}: {failureReason}");

						registries.Add(section);
						retention.AddRange(leases);
					}

					registries.Sort((left, right) => left.RegistryEpoch.CompareTo(right.RegistryEpoch));
					snapshot.FlyweightRegistries = registries.ToArray();
				}
				else
				{
					snapshot.FlyweightRegistries = Array.Empty<IntrinsicRegistrySnapshot>();
				}

				if (_flyweightBindingSources.Count > 0)
				{
					var bindings = new List<IntrinsicDomainBindingSnapshot>(_flyweightBindingSources.Count);

					foreach (var bindingSource in _flyweightBindingSources)
					{
						if (!_universe.TryGetRegisteredDomain(bindingSource.DomainId, out _))
							throw new InvalidOperationException(
								$"A flyweight binding snapshot source is attached to domain {bindingSource.DomainId}, which is not registered with universe {_universe.UniverseId}.");

						var captured = bindingSource.Source.CaptureBindings();
						var declarations = new IntrinsicBindingSnapshot[captured.Count];

						for (int i = 0; i < captured.Count; i++)
							declarations[i] = captured[i];

						bindings.Add(new IntrinsicDomainBindingSnapshot
						{
							DomainId = bindingSource.DomainId,
							Bindings = declarations
						});
					}

					bindings.Sort((left, right) => left.DomainId.CompareTo(right.DomainId));
					snapshot.FlyweightBindings = bindings.ToArray();
				}
				else
				{
					snapshot.FlyweightBindings = Array.Empty<IntrinsicDomainBindingSnapshot>();
				}
			}
			catch
			{
				// Release the retention leases acquired before the failure;
				// none of them is stale (no registry restore ran).
				foreach (var lease in retention)
					lease.Registry.ReleaseLease(lease);

				throw;
			}

			return retention.ToArray();
		}

		private bool ValidateFlyweightSections(UniverseSnapshot snapshot)
		{
			var sections = snapshot.FlyweightRegistries;
			var seenEpochs = new HashSet<uint>();

			for (int i = 0; i < (sections?.Length ?? 0); i++)
			{
				var section = sections[i];

				if (section == null)
					return false;

				var source = FindFlyweightRegistrySource(section.RegistryEpoch);

				if (source == null)
					return false;

				if (!seenEpochs.Add(section.RegistryEpoch))
					return false;

				if (!source.TryValidateSnapshot(section, out _))
					return false;
			}

			var capturedDomains = new HashSet<int>();

			for (int i = 0; i < (snapshot.Domains?.Length ?? 0); i++)
				capturedDomains.Add(snapshot.Domains[i].DomainId);

			var seenBindings = new HashSet<(long, int, int)>();

			for (int i = 0; i < (snapshot.FlyweightBindings?.Length ?? 0); i++)
			{
				var domainSection = snapshot.FlyweightBindings[i];

				if (domainSection == null)
					return false;

				if (!capturedDomains.Contains(domainSection.DomainId))
					return false;

				var bindings = domainSection.Bindings;

				for (int j = 0; j < (bindings?.Length ?? 0); j++)
				{
					var binding = bindings[j];

					if (binding == null)
						return false;

					if (!seenBindings.Add((binding.EntityId, binding.EntityGeneration, binding.EntityWorldId)))
						return false;

					if (!ResolvesInDeclaredRecords(sections, binding))
						return false;
				}
			}

			return true;
		}

		private static bool ResolvesInDeclaredRecords(
			IntrinsicRegistrySnapshot[] sections,
			IntrinsicBindingSnapshot binding)
		{
			if (sections == null)
				return false;

			foreach (var section in sections)
			{
				if (section == null || section.RegistryEpoch != binding.RecordRegistryEpoch)
					continue;

				var records = section.Records;

				for (int i = 0; i < (records?.Length ?? 0); i++)
				{
					var record = records[i];

					if (record == null)
						continue;

					if (record.Slot == binding.RecordSlot
						&& record.Generation == binding.RecordGeneration
						&& record.Revision == binding.RecordRevision)
						return true;
				}
			}

			return false;
		}

		internal IFlyweightRegistrySnapshotSource FindFlyweightRegistrySource(uint registryEpoch)
		{
			foreach (var source in _flyweightRegistrySources)
			{
				if (source.GetRegistryEpoch() == registryEpoch)
					return source;
			}

			return null;
		}

		private static IntrinsicRegistrySnapshot FindSection(
			IntrinsicRegistrySnapshot[] sections,
			uint registryEpoch)
		{
			if (sections == null)
				return null;

			foreach (var section in sections)
			{
				if (section != null && section.RegistryEpoch == registryEpoch)
					return section;
			}

			return null;
		}

		private void ReleaseRetention(uint tick)
		{
			if (!_flyweightRetention.TryGetValue(tick, out var leases))
				return;

			_flyweightRetention.Remove(tick);

			foreach (var lease in leases)
				lease.Registry.ReleaseLease(lease);
		}

		private void ReleaseAllRetention()
		{
			foreach (var leases in _flyweightRetention.Values)
			{
				foreach (var lease in leases)
					lease.Registry.ReleaseLease(lease);
			}

			_flyweightRetention.Clear();
		}

		private void RebuildFlyweightBindingLeases()
		{
			foreach (var bindingSource in _flyweightBindingSources)
				bindingSource.Source.RebuildBindingLeases();
		}

		private void ReacquireFlyweightRetention()
		{
			// The registry restore reset the registries' lease state, so every
			// held retention lease is stale. Drop the held arrays without
			// releasing (releasing a stale lease is a contract failure) and
			// re-acquire retention from each retained snapshot's declared
			// record sets. A tick whose declared records were erased by the
			// restore holds no retention: its records no longer exist, and its
			// future restore still works from the snapshot payloads.
			_flyweightRetention.Clear();

			if (_flyweightRegistrySources.Count == 0)
				return;

			foreach (var tick in _byTick.Keys)
			{
				if (!_byTick.TryGetValue(tick, out var snapshot))
					continue;

				var scratch = new List<IntrinsicLease>();
				var acquired = true;

				foreach (var source in _flyweightRegistrySources)
				{
					var section = FindSection(snapshot.FlyweightRegistries, source.GetRegistryEpoch());

					if (section == null)
						continue;

					if (!source.TryAcquireSnapshotLeases(section, out var leases, out _))
					{
						acquired = false;
						break;
					}

					scratch.AddRange(leases);
				}

				if (acquired)
				{
					if (scratch.Count > 0)
						_flyweightRetention[tick] = scratch.ToArray();
				}
				else
				{
					foreach (var lease in scratch)
						lease.Registry.ReleaseLease(lease);
				}
			}
		}
	}
}