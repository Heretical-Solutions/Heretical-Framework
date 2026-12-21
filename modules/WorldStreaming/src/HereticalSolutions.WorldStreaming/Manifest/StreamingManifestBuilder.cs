using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Mutable builder for an in-memory <see cref="StreamingManifest"/>.
	/// Cell ids not yet assigned (ordinal &lt;= 0) are interned in insertion
	/// order at build time.
	/// </summary>
	public sealed class StreamingManifestBuilder
	{
		private readonly List<StreamingCellDescriptor> cells =
			new List<StreamingCellDescriptor>();

		private readonly Dictionary<string, int> internedNames =
			new Dictionary<string, int>();

		private int nextOrdinal = 1;

		/// <summary>
		/// Interns a name to a stable cell id (baker convenience). Repeated
		/// calls with the same name return the same id.
		/// </summary>
		public StreamingCellId Intern(string name)
		{
			if (name == null)
				return StreamingCellId.Null;

			if (internedNames.TryGetValue(name, out int ordinal))
				return new StreamingCellId(ordinal, name);

			ordinal = nextOrdinal++;

			internedNames.Add(name, ordinal);

			return new StreamingCellId(ordinal, name);
		}

		/// <summary>Adds a cell descriptor.</summary>
		public StreamingManifestBuilder Add(in StreamingCellDescriptor descriptor)
		{
			cells.Add(descriptor);

			return this;
		}

		/// <summary>Adds a cell, interning its id and parent id by name.</summary>
		public StreamingManifestBuilder Add(
			string name,
			string parentName,
			int lodLevel,
			in AABB3 bounds,
			float screenErrorMetric,
			long estimatedBytes,
			StreamingAssetEntry[] assets,
			StreamingCellFlags flags)
		{
			StreamingCellId id = Intern(name);
			StreamingCellId parentId = parentName != null
				? Intern(parentName)
				: StreamingCellId.Null;

			cells.Add(new StreamingCellDescriptor
			{
				Id = id,
				ParentId = parentId,
				LodLevel = lodLevel,
				Bounds = bounds,
				ScreenErrorMetric = screenErrorMetric,
				EstimatedBytes = estimatedBytes,
				Assets = assets,
				Flags = flags,
			});

			return this;
		}

		/// <summary>
		/// Builds the manifest. Unassigned ids (ordinal &lt;= 0) are interned
		/// in insertion order. Does not validate — call
		/// <see cref="StreamingManifestValidator.Validate"/> on the result.
		/// </summary>
		public StreamingManifest Build()
		{
			var result = new List<StreamingCellDescriptor>(cells.Count);

			var assigned = new HashSet<int>();

			foreach (int internedOrdinal in internedNames.Values)
				assigned.Add(internedOrdinal);

			for (int i = 0; i < cells.Count; i++)
				if (cells[i].Id.Ordinal > 0)
					assigned.Add(cells[i].Id.Ordinal);

			int ordinal = 1;

			for (int i = 0; i < cells.Count; i++)
			{
				StreamingCellDescriptor descriptor = cells[i];

				if (descriptor.Id.Ordinal <= 0)
				{
					while (assigned.Contains(ordinal))
						ordinal++;

					descriptor.Id = new StreamingCellId(ordinal, descriptor.Id.Name);

					assigned.Add(ordinal);
				}

				result.Add(descriptor);
			}

			return new StreamingManifest(result);
		}
	}
}
