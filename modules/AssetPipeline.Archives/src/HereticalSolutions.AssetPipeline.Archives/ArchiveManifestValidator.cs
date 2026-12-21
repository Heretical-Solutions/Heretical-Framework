using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Bake-time manifest validation passes: duplicate path/guid
	/// detection, dependency cycle rejection (iterative topological walk — safe for
	/// 10k+ deep graphs), dangling reference detection, orphan detection.
	/// </summary>
	public static class ArchiveManifestValidator
	{
		/// <summary>
		/// Validates a manifest. Returns a (possibly empty) list of human-readable
		/// errors; the manifest is valid when the list is empty.
		/// </summary>
		public static List<string> Validate(IReadOnlyArchiveManifest manifest)
		{
			List<string> errors = new List<string>();

			IReadOnlyList<ArchiveEntry> entries = manifest.Entries;
			IReadOnlyList<ChainlinkRecord> chainlinks = manifest.Chainlinks;
			IReadOnlyList<DependencyEdge> dependencies = manifest.Dependencies;

			// ---- entry identity: duplicate paths, duplicate guids, sane lengths ----

			Dictionary<string, int> paths = new Dictionary<string, int>(StringComparer.Ordinal);
			Dictionary<Guid, int> guids = new Dictionary<Guid, int>();

			for (int i = 0; i < entries.Count; i++)
			{
				ArchiveEntry entry = entries[i];

				int existingPathIndex;

				if (paths.TryGetValue(entry.Path, out existingPathIndex))
				{
					errors.Add(string.Format(
						"Duplicate path '{0}' (entries #{1} and #{2}).",
						entry.Path,
						existingPathIndex,
						i));
				}
				else
				{
					paths.Add(entry.Path, i);
				}

				int existingGuidIndex;

				if (guids.TryGetValue(entry.Guid, out existingGuidIndex))
				{
					errors.Add(string.Format(
						"Duplicate guid {0} (entries #{1} and #{2}).",
						entry.Guid,
						existingGuidIndex,
						i));
				}
				else
				{
					guids.Add(entry.Guid, i);
				}

				if (string.IsNullOrEmpty(entry.Path))
					errors.Add("Entry #" + i + " has an empty path.");

				if (entry.RawLength < 0)
					errors.Add("Entry '" + entry.Path + "' has a negative raw length.");

				if (entry.StoredLength < 0)
					errors.Add("Entry '" + entry.Path + "' has a negative stored length.");
			}

			// ---- chainlinks: duplicate names, duplicate priorities, dangling targets ----

			Dictionary<string, int> chainlinkNames = new Dictionary<string, int>(StringComparer.Ordinal);

			for (int i = 0; i < chainlinks.Count; i++)
			{
				ChainlinkRecord chainlink = chainlinks[i];

				int existingNameIndex;

				if (chainlinkNames.TryGetValue(chainlink.Name, out existingNameIndex))
				{
					errors.Add(string.Format(
						"Duplicate chainlink name '{0}' (#{1} and #{2}).",
						chainlink.Name,
						existingNameIndex,
						i));
				}
				else
				{
					chainlinkNames.Add(chainlink.Name, i);
				}

				Dictionary<int, int> seenPriorities = new Dictionary<int, int>();

				for (int v = 0; v < chainlink.Variants.Length; v++)
				{
					ChainlinkVariant variant = chainlink.Variants[v];

					if (seenPriorities.ContainsKey(variant.Priority))
					{
						errors.Add(string.Format(
							"Chainlink '{0}' has duplicate priority {1}.",
							chainlink.Name,
							variant.Priority));
					}
					else
					{
						seenPriorities.Add(variant.Priority, v);
					}

					if (!guids.ContainsKey(variant.Guid))
					{
						errors.Add(string.Format(
							"Chainlink '{0}' targets missing guid {1}.",
							chainlink.Name,
							variant.Guid));
					}
				}
			}

			// ---- dependency edges: dangling targets, cycles ----

			Dictionary<Guid, Guid[]> edgeMap = new Dictionary<Guid, Guid[]>();
			HashSet<Guid> hasIncoming = new HashSet<Guid>();
			HashSet<Guid> hasOutgoing = new HashSet<Guid>();

			for (int i = 0; i < dependencies.Count; i++)
			{
				DependencyEdge edge = dependencies[i];

				if (!guids.ContainsKey(edge.From))
				{
					errors.Add(string.Format(
						"Dependency edge #{0} originates from missing guid {1}.",
						i,
						edge.From));
				}

				for (int d = 0; d < edge.Dependencies.Length; d++)
				{
					Guid target = edge.Dependencies[d];

					if (!guids.ContainsKey(target))
					{
						errors.Add(string.Format(
							"Dependency edge from {0} targets missing guid {1}.",
							edge.From,
							target));
					}

					hasIncoming.Add(target);
				}

				hasOutgoing.Add(edge.From);

				edgeMap[edge.From] = edge.Dependencies;
			}

			DetectCycles(edgeMap, errors);

			// ---- orphans: entries not referenced by any dependency edge at all ----
			// Orphans are allowed (top-level assets are usually orphans by this
			// definition); they are reported as informational entries prefixed with
			// "Orphan:" so bake reports can list them without failing validation.

			for (int i = 0; i < entries.Count; i++)
			{
				Guid guid = entries[i].Guid;

				if (!hasOutgoing.Contains(guid) && !hasIncoming.Contains(guid))
				{
					errors.Add(string.Format(
						"Orphan: entry '{0}' ({1}) has no dependency edges in or out.",
						entries[i].Path,
						guid));
				}
			}

			return errors;
		}

		/// <summary>
		/// Validates and throws <see cref="ArchiveManifestValidationException"/>
		/// when the manifest is invalid. Orphan reports are informational and do
		/// not fail validation.
		/// </summary>
		public static void ValidateAndThrow(IReadOnlyArchiveManifest manifest)
		{
			List<string> errors = Validate(manifest);

			List<string> fatal = null;

			for (int i = 0; i < errors.Count; i++)
			{
				if (!errors[i].StartsWith("Orphan:", StringComparison.Ordinal))
				{
					if (fatal == null)
						fatal = new List<string>();

					fatal.Add(errors[i]);
				}
			}

			if (fatal != null && fatal.Count > 0)
				throw new ArchiveManifestValidationException(fatal.ToArray());
		}

		/// <summary>
		/// Iterative DFS cycle detection (Kahn-free three-color walk). No recursion —
		/// deep graphs cannot blow the stack.
		/// </summary>
		private static void DetectCycles(Dictionary<Guid, Guid[]> edgeMap, List<string> errors)
		{
			Dictionary<Guid, int> color = new Dictionary<Guid, int>(edgeMap.Count);

			List<Guid> nodeStack = new List<Guid>();
			List<int> childIndexStack = new List<int>();

			foreach (KeyValuePair<Guid, Guid[]> pair in edgeMap)
			{
				Guid root = pair.Key;

				if (color.ContainsKey(root))
					continue;

				color.Add(root, 1); // gray
				nodeStack.Add(root);
				childIndexStack.Add(0);

				while (nodeStack.Count > 0)
				{
					int top = nodeStack.Count - 1;
					Guid node = nodeStack[top];
					int childIndex = childIndexStack[top];

					Guid[] children;

					if (!edgeMap.TryGetValue(node, out children) || childIndex >= children.Length)
					{
						color[node] = 2; // black
						nodeStack.RemoveAt(top);
						childIndexStack.RemoveAt(top);
						continue;
					}

					childIndexStack[top] = childIndex + 1;

					Guid child = children[childIndex];

					int childColor;

					if (!color.TryGetValue(child, out childColor))
					{
						color.Add(child, 1);
						nodeStack.Add(child);
						childIndexStack.Add(0);
					}
					else if (childColor == 1)
					{
						errors.Add(string.Format(
							"Dependency cycle detected: {0} → {1} closes a cycle.",
							node,
							child));

						// One report is enough to fail bake validation; keep walking
						// would only spam the same cycle.
						return;
					}
				}
			}
		}
	}
}
