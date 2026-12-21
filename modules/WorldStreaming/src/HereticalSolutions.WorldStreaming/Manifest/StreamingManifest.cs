using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// In-memory <see cref="IStreamingManifest"/>: descriptors keyed by id,
	/// insertion-ordered iteration, loose-octree region index.
	/// </summary>
	public sealed class StreamingManifest : IStreamingManifest
	{
		private readonly List<StreamingCellDescriptor> cells;

		private readonly Dictionary<StreamingCellId, int> indexById;

		/// <summary>
		/// Root bounds of the loose octree before growth (the tree grows to
		/// contain inserts; a small positive seed avoids a degenerate root).
		/// </summary>
		private static readonly AABB3 IndexSeedBounds =
			new AABB3(new Vector3(-1f), new Vector3(1f));

		public StreamingManifest(IEnumerable<StreamingCellDescriptor> cells)
		{
			if (cells == null)
				throw new ArgumentNullException(nameof(cells));

			this.cells = new List<StreamingCellDescriptor>(cells);

			indexById = new Dictionary<StreamingCellId, int>(this.cells.Count);

			for (int i = 0; i < this.cells.Count; i++)
			{
				StreamingCellId id = this.cells[i].Id;

				if (indexById.ContainsKey(id))
					throw new ArgumentException(
						$"[StreamingManifest] Duplicate cell id {id}",
						nameof(cells));

				indexById.Add(id, i);
			}
		}

		/// <inheritdoc/>
		public int CellCount => cells.Count;

		/// <inheritdoc/>
		public bool TryGet(StreamingCellId id, out StreamingCellDescriptor descriptor)
		{
			if (indexById.TryGetValue(id, out int index))
			{
				descriptor = cells[index];
				return true;
			}

			descriptor = default;
			return false;
		}

		/// <inheritdoc/>
		public ISpatialIndex<StreamingCellId, AABB3, Vector3> BuildRegionIndex()
		{
			return BuildRegionIndex(StreamingRegionIndexBackend.LooseOctree);
		}

		/// <summary>
		/// Builds the region index over cell bounds with an explicit backend
		/// (spec §4.4: LooseOctree3D for dynamic worlds, StaticBVH for
		/// static manifests). Built fresh per call; the caller owns the
		/// result.
		/// </summary>
		public ISpatialIndex<StreamingCellId, AABB3, Vector3> BuildRegionIndex(
			StreamingRegionIndexBackend backend)
		{
			switch (backend)
			{
				case StreamingRegionIndexBackend.LooseOctree:
				{
					var index = new LooseOctree3D<StreamingCellId>(IndexSeedBounds);

					for (int i = 0; i < cells.Count; i++)
						index.Insert(cells[i].Id, cells[i].Bounds);

					return index;
				}

				case StreamingRegionIndexBackend.StaticBVH:
				{
					var values = new StreamingCellId[cells.Count];
					var bounds = new AABB3[cells.Count];

					for (int i = 0; i < cells.Count; i++)
					{
						values[i] = cells[i].Id;
						bounds[i] = cells[i].Bounds;
					}

					return StaticBVH<StreamingCellId, AABB3, Vector3, AABB3Ops>
						.Build(values, bounds);
				}

				default:
					throw new ArgumentOutOfRangeException(
						nameof(backend),
						$"[StreamingManifest] Unknown region index backend {backend}");
			}
		}

		/// <inheritdoc/>
		public IEnumerable<StreamingCellDescriptor> Level(int lodLevel)
		{
			for (int i = 0; i < cells.Count; i++)
				if (cells[i].LodLevel == lodLevel)
					yield return cells[i];
		}

		/// <inheritdoc/>
		public IEnumerable<StreamingCellDescriptor> All => cells;

		/// <summary>
		/// Enumerates the cells in insertion order (struct enumerator,
		/// allocation-free).
		/// </summary>
		public List<StreamingCellDescriptor>.Enumerator GetEnumerator()
		{
			return cells.GetEnumerator();
		}
	}
}
