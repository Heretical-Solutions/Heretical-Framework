using System;

using Arch.Core;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Read-oriented typed view of one backend chunk for a single component
	/// type. The view exposes the chunk's entity identities and the chunk's
	/// contiguous component data for the stream's declared type; it never
	/// exposes structural mutation. Component values are reachable by index
	/// and as a span, so batch reads and value writes iterate memory without
	/// per-entity backend lookups. The view is only valid while the underlying
	/// chunk storage is unchanged: structural mutation (spawn, despawn,
	/// component add or remove) invalidates every view of every stream over
	/// the affected world, and component values mutated in place remain
	/// observable through the same view.
	/// </summary>
	public readonly struct ArchEntityChunkView<T>
	{
		private readonly Chunk chunk;

		private readonly bool active;

		internal ArchEntityChunkView(Chunk chunk, bool active)
		{
			this.chunk = chunk;
			this.active = active;
		}

		/// <summary>Number of entity rows in the chunk. Zero for an inactive view.</summary>
		public int Count => active ? chunk.Count : 0;

		/// <summary>
		/// The backend entity identity of the row at <paramref name="index"/>.
		/// Backend-native identity: converting to a framework entity reference
		/// goes through the entity manager's registry, not through the stream.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The index is outside the chunk's row range.
		/// </exception>
		public Entity Entity(int index)
		{
			if (!active)
				throw new ArgumentOutOfRangeException(nameof(index), "The view is not attached to a chunk.");

			if ((uint)index >= (uint)chunk.Count)
				throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the chunk's row range.");

			return chunk.Entity(index);
		}

		/// <summary>
		/// A reference to the component value of the row at
		/// <paramref name="index"/>. Writing through the reference mutates the
		/// backend storage in place; the stream never copies component values.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The index is outside the chunk's row range.
		/// </exception>
		public ref T Get(int index)
		{
			if (!active)
				throw new ArgumentOutOfRangeException(nameof(index), "The view is not attached to a chunk.");

			if ((uint)index >= (uint)chunk.Count)
				throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the chunk's row range.");

			return ref chunk.Get<T>(index);
		}

		/// <summary>
		/// The chunk's contiguous component values for the declared type, in
		/// row order, covering exactly the live rows. Empty when the view is
		/// inactive or the chunk is empty. The backend's chunk span covers the
		/// whole component array including unused capacity rows, so the view
		/// slices it to the chunk's live count; the stream's query guarantees
		/// every iterated chunk carries the declared type.
		/// </summary>
		public Span<T> Span
		{
			get
			{
				if (!active || chunk.Count == 0)
					return Span<T>.Empty;

				return chunk.GetSpan<T>().Slice(0, chunk.Count);
			}
		}

		/// <summary>
		/// The chunk's entity identities for its live rows, in row order.
		/// Empty when the view is inactive or the chunk is empty.
		/// </summary>
		public Span<Entity> EntitySpan =>
			active && chunk.Count > 0 ? chunk.Entities.AsSpan(0, chunk.Count) : Span<Entity>.Empty;
	}

	/// <summary>
	/// Read-oriented typed view of one backend chunk for two component types.
	/// The view exposes the chunk's entity identities and the chunk's
	/// contiguous component data for both declared types; it never exposes
	/// structural mutation. The stream's query guarantees every iterated
	/// chunk carries both types, so each span is always its declared
	/// component array. Structural mutation invalidates every view of every
	/// stream over the affected world.
	/// </summary>
	public readonly struct ArchEntityChunkView<T0, T1>
	{
		private readonly Chunk chunk;

		private readonly bool active;

		internal ArchEntityChunkView(Chunk chunk, bool active)
		{
			this.chunk = chunk;
			this.active = active;
		}

		/// <summary>Number of entity rows in the chunk. Zero for an inactive view.</summary>
		public int Count => active ? chunk.Count : 0;

		/// <summary>
		/// The backend entity identity of the row at <paramref name="index"/>.
		/// Backend-native identity: converting to a framework entity reference
		/// goes through the entity manager's registry, not through the stream.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The index is outside the chunk's row range.
		/// </exception>
		public Entity Entity(int index)
		{
			if (!active)
				throw new ArgumentOutOfRangeException(nameof(index), "The view is not attached to a chunk.");

			if ((uint)index >= (uint)chunk.Count)
				throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the chunk's row range.");

			return chunk.Entity(index);
		}

		/// <summary>
		/// A reference to the first declared component value of the row at
		/// <paramref name="index"/>. Writing through the reference mutates the
		/// backend storage in place.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The index is outside the chunk's row range.
		/// </exception>
		public ref T0 GetT0(int index)
		{
			if (!active)
				throw new ArgumentOutOfRangeException(nameof(index), "The view is not attached to a chunk.");

			if ((uint)index >= (uint)chunk.Count)
				throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the chunk's row range.");

			return ref chunk.Get<T0>(index);
		}

		/// <summary>
		/// A reference to the second declared component value of the row at
		/// <paramref name="index"/>. Writing through the reference mutates the
		/// backend storage in place.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The index is outside the chunk's row range.
		/// </exception>
		public ref T1 GetT1(int index)
		{
			if (!active)
				throw new ArgumentOutOfRangeException(nameof(index), "The view is not attached to a chunk.");

			if ((uint)index >= (uint)chunk.Count)
				throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the chunk's row range.");

			return ref chunk.Get<T1>(index);
		}

		/// <summary>
		/// The chunk's contiguous values of the first declared type, in row
		/// order, covering exactly the live rows. Empty when the view is
		/// inactive or the chunk is empty. The view slices the backend's
		/// capacity-wide chunk span to the chunk's live count.
		/// </summary>
		public Span<T0> SpanT0
		{
			get
			{
				if (!active || chunk.Count == 0)
					return Span<T0>.Empty;

				return chunk.GetSpan<T0>().Slice(0, chunk.Count);
			}
		}

		/// <summary>
		/// The chunk's contiguous values of the second declared type, in row
		/// order, covering exactly the live rows. Empty when the view is
		/// inactive or the chunk is empty. The view slices the backend's
		/// capacity-wide chunk span to the chunk's live count.
		/// </summary>
		public Span<T1> SpanT1
		{
			get
			{
				if (!active || chunk.Count == 0)
					return Span<T1>.Empty;

				return chunk.GetSpan<T1>().Slice(0, chunk.Count);
			}
		}

		/// <summary>
		/// The chunk's entity identities for its live rows, in row order.
		/// Empty when the view is inactive or the chunk is empty.
		/// </summary>
		public Span<Entity> EntitySpan =>
			active && chunk.Count > 0 ? chunk.Entities.AsSpan(0, chunk.Count) : Span<Entity>.Empty;
	}
}