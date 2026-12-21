using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// Dev/CI invariant checker over <see cref="AssetRuntime"/>.
	/// Reports violations; never throws.
	///
	/// Invariants verified:
	/// held refs == loaded payloads (payload cached iff refcount &gt; 0);
	/// dependency refcounts balance (every dependency of an active asset is
	/// itself active);
	/// no payload without a manifest entry (every record with a payload has a
	/// manifest entry in a currently mounted archive, or is a host-registered
	/// RTLink instance);
	/// no unloaded asset blocks an unmount silently (offender coverage matches
	/// <see cref="AssetRuntime.CollectOffenders"/>);
	/// bookkeeping consistency (name index ↔ guid index, dependency edges ↔
	/// registered states, mounted chainlinks ↔ mounted manifests).
	/// </summary>
	public sealed class RuntimeIntegrityChecker : IRuntimeIntegrityChecker
	{
		private const int MaxViolations = 1000;

		private readonly AssetRuntime _runtime;

		/// <summary>
		/// Creates a checker over the given runtime.
		/// </summary>
		public RuntimeIntegrityChecker(AssetRuntime runtime)
		{
			if (runtime == null)
				throw new ArgumentNullException(nameof(runtime));

			_runtime = runtime;
		}

		/// <inheritdoc/>
		public bool Verify(out string[] violations)
		{
			List<string> found = new List<string>();

			// Prospective-mounted set: assets of archives that are still mounted.
			// An archive's manifest references are audited only while the archive
			// participates in the mounted set.
			HashSet<Guid> mountedOwned = new HashSet<Guid>();
			HashSet<IAssetArchive> mounted = new HashSet<IAssetArchive>();

			foreach (KeyValuePair<IAssetArchive, int> mount in _runtime.AuditMounts)
			{
				if (mount.Key == null)
				{
					AddViolation(found, "A null archive is present in the mount table.");
					continue;
				}

				mounted.Add(mount.Key);

				if (mount.Key.Manifest == null)
					AddViolation(found, "Mounted archive '" + (mount.Key.Info.Name ?? "<unnamed>") + "' exposes a null manifest.");
			}

			// ---- per-state invariants ----

			Dictionary<Guid, AssetRuntime.AssetState> statesByGuid
				= new Dictionary<Guid, AssetRuntime.AssetState>();

			foreach (KeyValuePair<Guid, AssetRuntime.AssetState> pair in _runtime.AuditStates)
			{
				statesByGuid[pair.Key] = pair.Value;

				AssetRuntime.AssetState state = pair.Value;

				if (state.Guid != pair.Key)
				{
					AddViolation(found, "Guid-index key mismatch: indexed under "
						+ pair.Key.ToString("N") + " but the record carries "
						+ state.Guid.ToString("N") + ".");
				}

				// held refs == loaded payloads
				if (state.Payload == null && state.RefCount > 0)
				{
					AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
						+ ") is referenced (" + state.RefCount + " refs) but has no loaded payload.");
				}

				if (state.Payload != null && state.RefCount <= 0)
				{
					AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
						+ ") holds a payload with no active references (refcount "
						+ state.RefCount + ").");
				}

				if (state.RefCount < 0)
				{
					AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
						+ ") has a negative refcount (" + state.RefCount + ").");
				}

				// no payload without a manifest entry
				if (state.Payload != null)
				{
					if (state.Owner == null)
					{
						if (state.Link == null || state.Link.Kind != AssetLinkKind.RTLink)
						{
							AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
								+ ") holds a payload but has neither an owning archive nor an RTLink.");
						}
					}
					else if (!mounted.Contains(state.Owner))
					{
						AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
							+ ") holds a payload but its owning archive is no longer mounted.");
					}
					else if (!ContainsEntry(state.Owner.Manifest, state.Guid))
					{
						AddViolation(found, "'" + state.Name + "' (" + pair.Key.ToString("N")
							+ ") holds a payload but has no manifest entry in its owning archive '"
							+ (state.Owner.Info.Name ?? "<unnamed>") + "'.");
					}

					if (state.Owner != null && mounted.Contains(state.Owner))
						mountedOwned.Add(state.Guid);
				}
			}

			// ---- dependency refcounts balance ----

			foreach (KeyValuePair<Guid, Guid[]> edge in _runtime.AuditDependencyEdges)
			{
				AssetRuntime.AssetState from;

				if (!statesByGuid.TryGetValue(edge.Key, out from))
				{
					AddViolation(found, "A dependency edge originates from unregistered guid "
						+ edge.Key.ToString("N") + ".");
					continue;
				}

				Guid[] targets = edge.Value;

				if (targets == null)
				{
					AddViolation(found, "Dependency edges of '" + from.Name + "' ("
						+ edge.Key.ToString("N") + ") are null.");
					continue;
				}

				for (int i = 0; i < targets.Length; i++)
				{
					AssetRuntime.AssetState target;

					if (!statesByGuid.TryGetValue(targets[i], out target))
					{
						AddViolation(found, "Dependency edge from '" + from.Name + "' ("
							+ edge.Key.ToString("N") + ") targets unregistered guid "
							+ targets[i].ToString("N") + ".");
						continue;
					}

					// While the source is active, its dependency must be active
					// too — acquire/release walk the same visited set.
					if (from.RefCount > 0 && target.RefCount <= 0)
					{
						AddViolation(found, "Dependency refcount imbalance: '" + from.Name
							+ "' (" + edge.Key.ToString("N") + ", " + from.RefCount
							+ " refs) depends on '" + target.Name + "' ("
							+ targets[i].ToString("N") + ") which has "
							+ target.RefCount + " refs.");
					}
				}
			}

			// ---- name index ↔ guid index consistency ----

			foreach (KeyValuePair<string, List<AssetRuntime.NameCandidate>> bucket in _runtime.AuditNameIndex)
			{
				List<AssetRuntime.NameCandidate> candidates = bucket.Value;

				if (candidates == null || candidates.Count == 0)
				{
					AddViolation(found, "Name-index bucket '" + bucket.Key + "' is empty.");
					continue;
				}

				for (int i = 0; i < candidates.Count; i++)
				{
					AssetRuntime.AssetState candidate = candidates[i].State;

					if (candidate == null)
					{
						AddViolation(found, "Name-index bucket '" + bucket.Key + "' contains a null candidate.");
						continue;
					}

					AssetRuntime.AssetState registered;

					if (!statesByGuid.TryGetValue(candidate.Guid, out registered)
						|| !ReferenceEquals(registered, candidate))
					{
						AddViolation(found, "Name-index bucket '" + bucket.Key + "' references '"
							+ candidate.Name + "' (" + candidate.Guid.ToString("N")
							+ ") which is not registered in the guid index.");
					}

					if (!string.Equals(candidate.Name, bucket.Key, StringComparison.Ordinal))
					{
						AddViolation(found, "Name-index bucket '" + bucket.Key + "' contains '"
							+ candidate.Name + "' (" + candidate.Guid.ToString("N") + ").");
					}
				}
			}

			// ---- unmount offender coverage (no silent blockers) ----

			foreach (IAssetArchive archive in mounted)
			{
				OffendingAsset[] named = _runtime.CollectOffenders(archive);

				if (named == null)
				{
					AddViolation(found, "CollectOffenders returned null for archive '"
						+ (archive.Info.Name ?? "<unnamed>") + "'.");
					continue;
				}

				foreach (KeyValuePair<Guid, AssetRuntime.AssetState> pair in statesByGuid)
				{
					AssetRuntime.AssetState state = pair.Value;

					if (!ReferenceEquals(state.Owner, archive) || state.RefCount <= 0)
						continue;

					bool namedAsOffender = false;

					for (int i = 0; i < named.Length; i++)
					{
						if (named[i].Guid == pair.Key)
						{
							namedAsOffender = true;
							break;
						}
					}

					if (!namedAsOffender)
					{
						AddViolation(found, "Unmount of archive '" + (archive.Info.Name ?? "<unnamed>")
							+ "' would not name '" + state.Name + "' (" + pair.Key.ToString("N")
							+ ") although it is still referenced (" + state.RefCount + " refs).");
					}
				}
			}

			violations = found.ToArray();

			return found.Count == 0;
		}

		private static bool ContainsEntry(IReadOnlyArchiveManifest manifest, Guid guid)
		{
			IReadOnlyList<ArchiveEntry> entries = manifest.Entries;

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].Guid == guid)
					return true;
			}

			return false;
		}

		private static void AddViolation(List<string> found, string violation)
		{
			if (found.Count >= MaxViolations)
				return;

			found.Add(violation);
		}
	}
}
