using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

namespace HereticalSolutions.AssetPipeline.Baking
{
	/// <summary>
	/// Merged, deterministic archive manifest produced from all descriptor /
	/// variant fragments of one archive's sources: entries, dependency
	/// edges, chainlinks — validated before a single byte is written.
	/// </summary>
	public sealed class ArchiveManifestPlan
	{
		/// <summary>Entry records, ordinal-sorted by path.</summary>
		public ManifestEntryRecord[] Entries;

		/// <summary>Dependency edges, ordinal-sorted by (from, to).</summary>
		public ManifestDependencyRecord[] Dependencies;

		/// <summary>Chainlink records, ordinal-sorted by name (variants by priority).</summary>
		public ChainlinkRecord[] Chainlinks;
	}

	/// <summary>One manifest entry record (guid, name, type tag, archive path).</summary>
	public readonly struct ManifestEntryRecord
	{
		/// <summary>Stable asset guid.</summary>
		public readonly Guid Guid;

		/// <summary>Asset name.</summary>
		public readonly string Name;

		/// <summary>Type tag (DTO serializer tag).</summary>
		public readonly string TypeTag;

		/// <summary>VFS path inside the archive.</summary>
		public readonly string Path;

		/// <summary>Measured serialized payload size.</summary>
		public readonly int EstimatedBytes;

		/// <summary>Creates the record.</summary>
		public ManifestEntryRecord(Guid guid, string name, string typeTag, string path, int estimatedBytes)
		{
			Guid = guid;
			Name = name;
			TypeTag = typeTag;
			Path = path;
			EstimatedBytes = estimatedBytes;
		}
	}

	/// <summary>One manifest dependency edge record (single target).</summary>
	public readonly struct ManifestDependencyRecord
	{
		/// <summary>Guid of the dependent asset.</summary>
		public readonly Guid From;

		/// <summary>Guid of the dependency.</summary>
		public readonly Guid To;

		/// <summary>Creates the record.</summary>
		public ManifestDependencyRecord(Guid from, Guid to)
		{
			From = from;
			To = to;
		}
	}

	/// <summary>
	/// Merges manifest fragments into a validated archive manifest plan.
	/// Deterministic: identical fragment sets produce identical plans regardless
	/// of fragment emission order.
	/// </summary>
	public static class ArchiveManifestBuilder
	{
		/// <summary>
		/// Merges the fragments. Throws <see cref="BakeValidationException"/> on
		/// duplicate paths, duplicate guids, duplicate chainlink names or
		/// priorities, missing chainlink targets, or dangling dependency targets.
		/// </summary>
		public static ArchiveManifestPlan Build(IReadOnlyList<IManifestFragmentDto> fragments)
		{
			var errors = new List<string>();

			var entries = new List<ManifestFragmentEntryDto>();
			var dependencies = new List<ManifestFragmentDependencyDto>();
			var chainlinks = new List<ManifestFragmentChainlinkDto>();

			for (int i = 0; i < fragments.Count; i++)
			{
				IManifestFragmentDto fragment = fragments[i];

				entries.AddRange(fragment.Entries);
				dependencies.AddRange(fragment.Dependencies);
				chainlinks.AddRange(fragment.Chainlinks);
			}

			// ---- duplicate paths / guids ----

			var pathToIndex = new Dictionary<string, int>(StringComparer.Ordinal);
			var guidSet = new HashSet<Guid>();

			for (int i = 0; i < entries.Count; i++)
			{
				int existing;

				if (pathToIndex.TryGetValue(entries[i].Path, out existing))
				{
					errors.Add("Duplicate archive path '" + entries[i].Path
						+ "' (entries #" + existing + " and #" + i + ").");
				}
				else
				{
					pathToIndex.Add(entries[i].Path, i);
				}

				if (!guidSet.Add(entries[i].Guid))
					errors.Add("Duplicate entry guid " + entries[i].Guid + " (entry '" + entries[i].Path + "').");
			}

			// ---- chainlinks: merge by name; priorities unique; targets exist ----

			var variantsByName = new Dictionary<string, List<ChainlinkVariant>>(StringComparer.Ordinal);

			for (int i = 0; i < chainlinks.Count; i++)
			{
				List<ChainlinkVariant> variants;

				if (!variantsByName.TryGetValue(chainlinks[i].Name, out variants))
				{
					variants = new List<ChainlinkVariant>();

					variantsByName.Add(chainlinks[i].Name, variants);
				}

				variants.Add(new ChainlinkVariant(chainlinks[i].Priority, chainlinks[i].Guid));
			}

			var chainlinkRecords = new List<ChainlinkRecord>(variantsByName.Count);

			foreach (KeyValuePair<string, List<ChainlinkVariant>> pair in variantsByName)
			{
				var priorities = new HashSet<int>();

				List<ChainlinkVariant> variants = pair.Value;

				for (int v = 0; v < variants.Count; v++)
				{
					if (!priorities.Add(variants[v].Priority))
					{
						errors.Add("Chainlink '" + pair.Key + "' has duplicate priority "
							+ variants[v].Priority + ".");
					}

					if (!guidSet.Contains(variants[v].Guid))
					{
						errors.Add("Chainlink '" + pair.Key + "' targets missing guid "
							+ variants[v].Guid + ".");
					}
				}

				// Sort variants by priority (lower wins).
				variants.Sort(CompareVariants);

				chainlinkRecords.Add(new ChainlinkRecord(pair.Key, variants.ToArray()));
			}

			chainlinkRecords.Sort(CompareChainlinks);

			// ---- dependencies: dangling targets ----

			for (int i = 0; i < dependencies.Count; i++)
			{
				if (!guidSet.Contains(dependencies[i].From))
				{
					errors.Add("Dependency edge #" + i + " originates from missing guid "
						+ dependencies[i].From + ".");
				}

				if (!guidSet.Contains(dependencies[i].To))
				{
					errors.Add("Dependency edge from " + dependencies[i].From
						+ " targets missing guid " + dependencies[i].To + ".");
				}
			}

			if (errors.Count > 0)
				throw new BakeValidationException(errors.ToArray());

			// ---- deterministic output ordering ----

			entries.Sort(CompareEntries);

			dependencies.Sort(CompareDependencies);

			// Collapse fragment records into the plan's shape.
			var mergedDependencies = new ManifestDependencyRecord[dependencies.Count];

			for (int i = 0; i < dependencies.Count; i++)
			{
				mergedDependencies[i] = new ManifestDependencyRecord(
					dependencies[i].From,
					dependencies[i].To);
			}

			var plan = new ArchiveManifestPlan
			{
				Entries = ToEntryRecords(entries),
				Dependencies = mergedDependencies,
				Chainlinks = chainlinkRecords.ToArray(),
			};

			return plan;
		}

		private static ManifestEntryRecord[] ToEntryRecords(List<ManifestFragmentEntryDto> entries)
		{
			var result = new ManifestEntryRecord[entries.Count];

			for (int i = 0; i < entries.Count; i++)
			{
				result[i] = new ManifestEntryRecord(
					entries[i].Guid,
					entries[i].Name,
					entries[i].TypeTag,
					entries[i].Path,
					entries[i].EstimatedBytes);
			}

			return result;
		}

		private static int CompareEntries(ManifestFragmentEntryDto a, ManifestFragmentEntryDto b)
		{
			return string.CompareOrdinal(a.Path, b.Path);
		}

		private static int CompareDependencies(ManifestFragmentDependencyDto a, ManifestFragmentDependencyDto b)
		{
			int from = string.CompareOrdinal(a.From.ToString("N"), b.From.ToString("N"));

			if (from != 0)
				return from;

			return string.CompareOrdinal(a.To.ToString("N"), b.To.ToString("N"));
		}

		private static int CompareVariants(ChainlinkVariant a, ChainlinkVariant b)
		{
			if (a.Priority != b.Priority)
				return a.Priority.CompareTo(b.Priority);

			return string.CompareOrdinal(a.Guid.ToString("N"), b.Guid.ToString("N"));
		}

		private static int CompareChainlinks(ChainlinkRecord a, ChainlinkRecord b)
		{
			return string.CompareOrdinal(a.Name, b.Name);
		}
	}
}
