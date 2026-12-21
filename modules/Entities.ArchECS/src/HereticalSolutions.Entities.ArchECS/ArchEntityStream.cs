using System;

using Arch.Core;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Typed chunk-at-a-time stream over the entities of one backend world
	/// that carry the declared component type. The stream is a domain-local
	/// read acceleration: it enumerates the backend's chunk storage with
	/// compile-time typing, so batch iteration and value writes never resolve
	/// components per entity through the backend's registry. Streams address
	/// one world at a time; cross-domain access stays explicit random access
	/// through entity references and the universe, never through a stream.
	/// <para>
	/// Validity contract: a stream reflects the storage of its world as of
	/// each enumeration. Structural mutation (spawn, despawn, component add
	/// or remove) during an enumeration is not guarded by the backend and
	/// invalidates the view: defer structural changes to a drain boundary
	/// (for example a structural command queue processed between phases) and
	/// enumerate only while storage is stable. Component value writes through
	/// the stream's references and spans are supported and visible to every
	/// other reader of the same storage.
	/// </para>
	/// <para>
	/// Row identity is backend-native (<see cref="Entity"/>). Converting a row
	/// to a framework entity reference goes through the entity manager's
	/// registry, which the stream does not expose.
	/// </para>
	/// </summary>
	/// <typeparam name="T">The component type every iterated entity carries.</typeparam>
	public sealed class ArchEntityStream<T>
	{
		private readonly Query query;

		/// <summary>
		/// Creates a stream over the entities of <paramref name="world"/> that
		/// match <paramref name="queryDescription"/>. The description is copied
		/// and compiled here; the caller's description is not modified. The
		/// query must match all of the stream's declared component types: its
		/// all-of signature must contain <typeparamref name="T"/>, because
		/// every iterated chunk is typed as carrying <typeparamref name="T"/>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The query's all-of signature does not contain the declared type.
		/// </exception>
		public ArchEntityStream(World world, QueryDescription queryDescription)
		{
			QueryDescription built = queryDescription;
			built.Build();

			if (!MatchesAll(built))
			{
				throw new ArgumentException(
					"The query must match all of the stream's declared component types.",
					nameof(queryDescription));
			}

			query = world.Query(built);
		}

		private static bool MatchesAll(QueryDescription description)
		{
			ComponentType target = Component<T>.ComponentType;

			foreach (ComponentType componentType in description.All.Components)
			{
				if (componentType.Type == typeof(T))
					return true;
			}

			return false;
		}

		/// <summary>
		/// The number of entities currently matching the stream's query,
		/// counted by walking the matching chunks. Structural mutation
		/// invalidates the result; call it while storage is stable.
		/// </summary>
		public int MatchCount
		{
			get
			{
				int total = 0;
				Enumerator enumerator = GetEnumerator();

				while (enumerator.MoveNext())
					total += enumerator.Current.Count;

				return total;
			}
		}

		/// <summary>
		/// The number of chunks currently matching the stream's query.
		/// Structural mutation invalidates the result.
		/// </summary>
		public int ChunkCount
		{
			get
			{
				int total = 0;
				Enumerator enumerator = GetEnumerator();

				while (enumerator.MoveNext())
					total++;

				return total;
			}
		}

		/// <summary>
		/// Starts a fresh chunk enumeration over the storage as of the call.
		/// Each enumeration reflects the world at the moment its first
		/// <see cref="Enumerator.MoveNext"/> runs; concurrent structural
		/// mutation invalidates it (see the type remarks).
		/// </summary>
		public Enumerator GetEnumerator()
		{
			return new Enumerator(query.GetEnumerator());
		}

		/// <summary>
		/// Batch-reads every matching component value into
		/// <paramref name="destination"/> in chunk order, row order within
		/// each chunk. The operation is all-or-nothing: when the destination
		/// is shorter than the current match count, nothing is written and the
		/// result is false with a zero count. A false result with a nonzero
		/// count means the storage changed during the copy (the validity
		/// contract was broken); <paramref name="copied"/> then discloses how
		/// many values were written.
		/// </summary>
		public bool TryCopyTo(Span<T> destination, out int copied)
		{
			copied = 0;

			int matchCount = MatchCount;

			if (destination.Length < matchCount)
				return false;

			int written = 0;
			Enumerator enumerator = GetEnumerator();

			while (enumerator.MoveNext())
			{
				Span<T> span = enumerator.Current.Span;
				span.CopyTo(destination.Slice(written, span.Length));
				written += span.Length;
			}

			copied = written;
			return written == matchCount;
		}

		/// <summary>
		/// Chunk-at-a-time enumeration of a typed stream. The enumerator is a
		/// value-type cursor over the backend's chunk iterator: it is obtained
		/// from <see cref="ArchEntityStream{T}.GetEnumerator"/> and driven with
		/// <see cref="MoveNext"/>; <see cref="Current"/> is the typed view of
		/// the chunk the cursor sits on, and a default view before the first
		/// successful <see cref="MoveNext"/>.
		/// </summary>
		public ref struct Enumerator
		{
			private QueryChunkEnumerator enumerator;

			private ArchEntityChunkView<T> current;

			internal Enumerator(QueryChunkEnumerator enumerator)
			{
				this.enumerator = enumerator;
				current = default;
			}

			/// <summary>Advances to the next matching chunk. False when exhausted.</summary>
			public bool MoveNext()
			{
				if (enumerator.MoveNext())
				{
					current = new ArchEntityChunkView<T>(enumerator.Current, true);
					return true;
				}

				current = default;
				return false;
			}

			/// <summary>
			/// The typed view of the current chunk. A default (inactive) view
			/// before the first successful <see cref="MoveNext"/> and after
			/// exhaustion.
			/// </summary>
			public ArchEntityChunkView<T> Current => current;
		}
	}

	/// <summary>
	/// Typed chunk-at-a-time stream over the entities of one backend world
	/// that carry both declared component types. The stream is a domain-local
	/// read acceleration: it enumerates the backend's chunk storage with
	/// compile-time typing for two component types at once, so batch iteration
	/// and value writes never resolve components per entity through the
	/// backend's registry. Streams address one world at a time; cross-domain
	/// access stays explicit random access through entity references and the
	/// universe, never through a stream.
	/// <para>
	/// Validity contract: a stream reflects the storage of its world as of
	/// each enumeration. Structural mutation (spawn, despawn, component add
	/// or remove) during an enumeration is not guarded by the backend and
	/// invalidates the view: defer structural changes to a drain boundary and
	/// enumerate only while storage is stable. Component value writes through
	/// the stream's references and spans are supported and visible to every
	/// other reader of the same storage.
	/// </para>
	/// <para>
	/// Row identity is backend-native (<see cref="Entity"/>). Batch copying of
	/// a single type uses the single-type stream; this stream supports typed
	/// iteration over both components.
	/// </para>
	/// </summary>
	/// <typeparam name="T0">The first component type every iterated entity carries.</typeparam>
	/// <typeparam name="T1">The second component type every iterated entity carries.</typeparam>
	public sealed class ArchEntityStream<T0, T1>
	{
		private readonly Query query;

		/// <summary>
		/// Creates a stream over the entities of <paramref name="world"/> that
		/// match <paramref name="queryDescription"/>. The description is copied
		/// and compiled here; the caller's description is not modified. The
		/// query must match all of the stream's declared component types: its
		/// all-of signature must contain both <typeparamref name="T0"/> and
		/// <typeparamref name="T1"/>, because every iterated chunk is typed as
		/// carrying both.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The query's all-of signature does not contain both declared types.
		/// </exception>
		public ArchEntityStream(World world, QueryDescription queryDescription)
		{
			QueryDescription built = queryDescription;
			built.Build();

			if (!MatchesAll(built))
			{
				throw new ArgumentException(
					"The query must match all of the stream's declared component types.",
					nameof(queryDescription));
			}

			query = world.Query(built);
		}

		private static bool MatchesAll(QueryDescription description)
		{
			bool hasT0 = false;
			bool hasT1 = false;

			foreach (ComponentType componentType in description.All.Components)
			{
				if (componentType.Type == typeof(T0))
					hasT0 = true;
				else if (componentType.Type == typeof(T1))
					hasT1 = true;
			}

			return hasT0 && hasT1;
		}

		/// <summary>
		/// The number of entities currently matching the stream's query,
		/// counted by walking the matching chunks. Structural mutation
		/// invalidates the result; call it while storage is stable.
		/// </summary>
		public int MatchCount
		{
			get
			{
				int total = 0;
				Enumerator enumerator = GetEnumerator();

				while (enumerator.MoveNext())
					total += enumerator.Current.Count;

				return total;
			}
		}

		/// <summary>
		/// The number of chunks currently matching the stream's query.
		/// Structural mutation invalidates the result.
		/// </summary>
		public int ChunkCount
		{
			get
			{
				int total = 0;
				Enumerator enumerator = GetEnumerator();

				while (enumerator.MoveNext())
					total++;

				return total;
			}
		}

		/// <summary>
		/// Starts a fresh chunk enumeration over the storage as of the call.
		/// Each enumeration reflects the world at the moment its first
		/// <see cref="Enumerator.MoveNext"/> runs; concurrent structural
		/// mutation invalidates it (see the type remarks).
		/// </summary>
		public Enumerator GetEnumerator()
		{
			return new Enumerator(query.GetEnumerator());
		}

		/// <summary>
		/// Chunk-at-a-time enumeration of a two-type typed stream. The
		/// enumerator is a value-type cursor over the backend's chunk
		/// iterator: it is obtained from
		/// <see cref="ArchEntityStream{T0, T1}.GetEnumerator"/> and driven
		/// with <see cref="MoveNext"/>; <see cref="Current"/> is the typed
		/// view of the chunk the cursor sits on.
		/// </summary>
		public ref struct Enumerator
		{
			private QueryChunkEnumerator enumerator;

			private ArchEntityChunkView<T0, T1> current;

			internal Enumerator(QueryChunkEnumerator enumerator)
			{
				this.enumerator = enumerator;
				current = default;
			}

			/// <summary>Advances to the next matching chunk. False when exhausted.</summary>
			public bool MoveNext()
			{
				if (enumerator.MoveNext())
				{
					current = new ArchEntityChunkView<T0, T1>(enumerator.Current, true);
					return true;
				}

				current = default;
				return false;
			}

			/// <summary>
			/// The typed view of the current chunk. A default (inactive) view
			/// before the first successful <see cref="MoveNext"/> and after
			/// exhaustion.
			/// </summary>
			public ArchEntityChunkView<T0, T1> Current => current;
		}
	}
}