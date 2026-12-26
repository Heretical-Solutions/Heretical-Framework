using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Builds the versioned public intrinsic catalog from an intrinsic registry.
	/// The catalog carries exactly the live published records whose definition
	/// identities the caller declares public — the allow-list is the visibility
	/// decision: a record outside the allow-list is never cataloged and never
	/// replicated (default-deny, so a record can never leak into public catalog
	/// content by omission). Every allow-listed definition must carry at least
	/// one live published revision, otherwise the build fails honestly naming
	/// the definition. Each cataloged record contributes one entry: its exact
	/// definition identity and revision, its pinned content hash, its component
	/// schema (sorted schema ids with the parallel registry-local ordinals),
	/// its owning domain, and its wire representation — the canonical encoding
	/// of every component value, reproduced through the registry's own
	/// component registrations (payload policy when registered, built-in
	/// canonical encoding otherwise), so the entry's bytes correspond exactly to
	/// its pinned content hash. Aliases are assigned deterministically from the
	/// entry order (definition identity ordinally, then revision), so two
	/// processes building the same catalog content assign identical aliases and
	/// compute identical manifest hashes without negotiation.
	/// </summary>
	public static class IntrinsicCatalogBuilder
	{
		/// <summary>
		/// Builds the versioned public intrinsic catalog: every live published
		/// record of an allow-listed definition becomes one catalog entry, with
		/// deterministic aliases and a manifest hash over the canonical encoding.
		/// </summary>
		/// <param name="registry">The registry whose live published records are cataloged.</param>
		/// <param name="publicDefinitions">
		/// The definition identities the caller declares public; the only
		/// definitions the catalog may carry. An empty collection yields an
		/// empty catalog.
		/// </param>
		/// <param name="catalogVersion">
		/// The catalog version the consumer declares; both ends guarantee this
		/// exact version for content-identity references to be valid.
		/// </param>
		/// <returns>The built catalog.</returns>
		/// <exception cref="ArgumentNullException">Any reference argument is null.</exception>
		/// <exception cref="InvalidOperationException">
		/// An allow-listed definition carries no live published record, a
		/// cataloged record references a component schema id the registry no
		/// longer carries, a record component carries no value, or a payload
		/// policy returns null canonical bytes.
		/// </exception>
		public static IntrinsicCatalog Build(
			IntrinsicRegistry registry,
			IReadOnlyCollection<IntrinsicDefinitionId> publicDefinitions,
			uint catalogVersion)
		{
			if (registry == null)
				throw new ArgumentNullException(nameof(registry));

			if (publicDefinitions == null)
				throw new ArgumentNullException(nameof(publicDefinitions));

			var snapshot = registry.CaptureSnapshot();
			var records = snapshot.Records ?? Array.Empty<IntrinsicRecordSnapshot>();

			var publicSet = new HashSet<IntrinsicDefinitionId>(publicDefinitions);
			var matched = new List<IntrinsicRecordSnapshot>();
			var seenDefinitions = new HashSet<IntrinsicDefinitionId>();

			foreach (var record in records)
			{
				var definitionId = new IntrinsicDefinitionId(record.DefinitionId);

				// Default-deny: only explicitly declared-public definitions are
				// cataloged; every other record stays out of public catalog
				// content entirely.
				if (!publicSet.Contains(definitionId))
					continue;

				seenDefinitions.Add(definitionId);
				matched.Add(record);
			}

			foreach (var definitionId in publicSet)
			{
				if (!seenDefinitions.Contains(definitionId))
					throw new InvalidOperationException(
						$"Public definition '{definitionId}' carries no live published record in the registry; the catalog cannot be built.");
			}

			matched.Sort((left, right) =>
			{
				var byDefinition = string.CompareOrdinal(left.DefinitionId, right.DefinitionId);
				return byDefinition != 0 ? byDefinition : left.Revision.CompareTo(right.Revision);
			});

			var entries = new List<IntrinsicCatalogEntry>(matched.Count);

			for (int i = 0; i < matched.Count; i++)
			{
				var record = matched[i];
				var componentIds = record.ComponentIds ?? Array.Empty<uint>();
				var values = record.ComponentValues ?? Array.Empty<object>();
				var ordinals = new int[componentIds.Length];
				var wire = new byte[componentIds.Length][];

				for (int j = 0; j < componentIds.Length; j++)
				{
					if (!registry.TryGetComponentRegistration(componentIds[j], out var registration))
						throw new InvalidOperationException(
							$"Record '{record.DefinitionId}' revision {record.Revision} references component schema id {componentIds[j]}, which the registry no longer carries.");

					var value = j < values.Length ? values[j] : null;

					if (value == null)
						throw new InvalidOperationException(
							$"Record '{record.DefinitionId}' revision {record.Revision} carries no value for component schema id {componentIds[j]}.");

					wire[j] = registration.PayloadPolicy != null
						? registration.PayloadPolicy.GetCanonicalBytes(value)
						: IntrinsicContentHash.GetBuiltInCanonicalBytes(registration.ComponentType, value);

					if (wire[j] == null)
						throw new InvalidOperationException(
							$"Payload policy for component '{registration.ComponentType}' returned null canonical bytes.");

					ordinals[j] = registration.Ordinal;
				}

				entries.Add(new IntrinsicCatalogEntry(
					i + 1,
					new IntrinsicDefinitionId(record.DefinitionId),
					record.Revision,
					record.ContentHash,
					componentIds,
					ordinals,
					record.OwningDomain,
					wire));
			}

			return new IntrinsicCatalog(IntrinsicCatalog.CurrentSchemaVersion, catalogVersion, entries);
		}
	}
}