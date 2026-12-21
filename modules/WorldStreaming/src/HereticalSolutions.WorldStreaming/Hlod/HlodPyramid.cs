using System;
using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Read-only HLOD tile pyramid over a manifest (spec §4.4): parent links,
	/// children lists, pyramid depth. Built from the baked descriptors
	/// (<see cref="StreamingCellDescriptor.ParentId"/> /
	/// <see cref="StreamingCellDescriptor.LodLevel"/>); the runtime only
	/// walks it. The pyramid does not own spatial queries — residency
	/// bookkeeping rides the region index backends (LooseOctree3D for
	/// dynamic worlds, StaticBVH for static manifests) and the
	/// <see cref="DesiredSetComputer"/>.
	/// </summary>
	/// <remarks>
	/// Construction mirrors <see cref="StreamingManifestValidator"/>'s
	/// parent rules and throws on invalid structure: unknown parents,
	/// parent levels that do not strictly exceed the child's, and parent
	/// cycles. Cells without a parent link are roots; cells without
	/// children are leaves (a cell may be both — a flat, pyramid-less
	/// manifest remains streamable).
	/// </remarks>
	public sealed class HlodPyramid
	{
		private readonly IStreamingManifest manifest;

		private readonly Dictionary<int, Node> nodes;

		private readonly List<StreamingCellId> roots;

		private readonly int depth;

		public HlodPyramid(IStreamingManifest manifest)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));

			this.manifest = manifest;

			nodes = new Dictionary<int, Node>(manifest.CellCount);

			roots = new List<StreamingCellId>();

			foreach (StreamingCellDescriptor descriptor in manifest.All)
			{
				nodes.Add(
					descriptor.Id.Ordinal,
					new Node(
						descriptor.Id,
						descriptor.ParentId,
						descriptor.Bounds,
						descriptor.LodLevel));
			}

			depth = 0;

			foreach (KeyValuePair<int, Node> pair in nodes)
			{
				Node node = pair.Value;

				if (node.Level > depth)
					depth = node.Level;

				if (node.ParentId.IsNull)
				{
					node.Parent = null;

					roots.Add(node.Id);

					continue;
				}

				if (!nodes.TryGetValue(node.ParentId.Ordinal, out Node parent))
				{
					throw new ArgumentException(
						$"[HlodPyramid] Cell {node.Id} has parent {node.ParentId} that is not in the manifest",
						nameof(manifest));
				}

				if (parent.Level <= node.Level)
				{
					throw new ArgumentException(
						$"[HlodPyramid] Parent {parent.Id} level {parent.Level} must exceed child level {node.Level}",
						nameof(manifest));
				}

				node.Parent = parent;

				parent.Children.Add(node);
			}

			depth++;

			// Cycle check: every parent link strictly increases the level, so
			// 'depth' hops suffice to detect a cycle (any revisit = cycle).
			foreach (KeyValuePair<int, Node> pair in nodes)
			{
				Node current = pair.Value;

				for (int hop = 0; hop <= depth; hop++)
				{
					if (current.Parent == null)
						break;

					current = current.Parent;

					if (current == pair.Value)
					{
						throw new ArgumentException(
							$"[HlodPyramid] Parent chain of {pair.Value.Id} cycles",
							nameof(manifest));
					}
				}
			}
		}

		/// <summary>Pyramid depth: maximum level + 1 (1 for a flat manifest).</summary>
		public int Depth => depth;

		/// <summary>Pyramid roots (level-max cells without a parent link).</summary>
		public IReadOnlyList<StreamingCellId> Roots => roots;

		/// <summary>The manifest this pyramid was built over.</summary>
		public IStreamingManifest Manifest => manifest;

		/// <summary>True when the cell is in the pyramid.</summary>
		public bool Contains(StreamingCellId id)
		{
			return nodes.ContainsKey(id.Ordinal);
		}

		/// <summary>Pyramid level of the cell (-1 when absent).</summary>
		public int GetLevel(StreamingCellId id)
		{
			return nodes.TryGetValue(id.Ordinal, out Node node) ? node.Level : -1;
		}

		/// <summary>World-space bounds recorded for the cell.</summary>
		public bool TryGetBounds(StreamingCellId id, out SpacePartitioning.AABB3 bounds)
		{
			if (nodes.TryGetValue(id.Ordinal, out Node node))
			{
				bounds = node.Bounds;
				return true;
			}

			bounds = default;
			return false;
		}

		/// <summary>
		/// Parent of the cell; <see cref="StreamingCellId.Null"/> at roots
		/// and for absent cells.
		/// </summary>
		public StreamingCellId GetParent(StreamingCellId id)
		{
			return nodes.TryGetValue(id.Ordinal, out Node node) && node.Parent != null
				? node.Parent.Id
				: StreamingCellId.Null;
		}

		/// <summary>
		/// Appends the cell's children (empty when the cell is a leaf or
		/// absent). Not cleared; appended to.
		/// </summary>
		public void GetChildren(StreamingCellId id, List<StreamingCellId> destination)
		{
			if (!nodes.TryGetValue(id.Ordinal, out Node node))
				return;

			for (int i = 0; i < node.Children.Count; i++)
				destination.Add(node.Children[i].Id);
		}

		/// <summary>Number of children of the cell (0 at leaves / absent).</summary>
		public int GetChildCount(StreamingCellId id)
		{
			return nodes.TryGetValue(id.Ordinal, out Node node) ? node.Children.Count : 0;
		}

		/// <summary>True when the cell is a leaf (present, no children).</summary>
		public bool IsLeaf(StreamingCellId id)
		{
			return nodes.TryGetValue(id.Ordinal, out Node node) && node.Children.Count == 0;
		}

		/// <summary>
		/// Appends every descendant of the cell (children recursively;
		/// excludes the cell itself). Not cleared; appended to.
		/// Allocation-free after warmup: reuses an internal traversal stack.
		/// </summary>
		public void GetDescendants(StreamingCellId id, List<StreamingCellId> destination)
		{
			if (!nodes.TryGetValue(id.Ordinal, out Node node))
				return;

			traversalStack.Clear();

			for (int i = 0; i < node.Children.Count; i++)
				traversalStack.Push(node.Children[i]);

			while (traversalStack.Count > 0)
			{
				Node current = traversalStack.Pop();

				destination.Add(current.Id);

				for (int i = 0; i < current.Children.Count; i++)
					traversalStack.Push(current.Children[i]);
			}
		}

		/// <summary>
		/// True when <paramref name="ancestor"/> is a strict ancestor of
		/// <paramref name="id"/> (both present, walking parents reaches it).
		/// </summary>
		public bool IsAncestorOf(StreamingCellId ancestor, StreamingCellId id)
		{
			if (!nodes.TryGetValue(id.Ordinal, out Node node))
				return false;

			Node current = node.Parent;

			while (current != null)
			{
				if (current.Id.Ordinal == ancestor.Ordinal)
					return true;

				current = current.Parent;
			}

			return false;
		}

		private readonly Stack<Node> traversalStack = new Stack<Node>();

		private sealed class Node
		{
			public readonly StreamingCellId Id;

			public readonly StreamingCellId ParentId;

			public readonly SpacePartitioning.AABB3 Bounds;

			public readonly int Level;

			public readonly List<Node> Children = new List<Node>();

			public Node Parent;

			public Node(
				StreamingCellId id,
				StreamingCellId parentId,
				SpacePartitioning.AABB3 bounds,
				int level)
			{
				Id = id;
				ParentId = parentId;
				Bounds = bounds;
				Level = level;
			}
		}
	}
}
