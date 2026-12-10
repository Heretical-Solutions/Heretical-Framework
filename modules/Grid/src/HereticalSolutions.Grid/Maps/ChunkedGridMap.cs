using System;
using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Chunked cell map with lifecycle states, dirty tracking, and events.
	/// Queries outside residency return false — never fabricate data.
	/// </summary>
	public class ChunkedGridMap<TCell> : IChunkedGridMap<TCell> where TCell : struct
	{
		private sealed class Chunk
		{
			public TCell[] Cells;
			public ChunkState State;
			public bool Dirty;
		}

		private readonly int chunkSize;
		private readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
		private readonly Stack<TCell[]> arrayPool = new Stack<TCell[]>();

		public event Action<ChunkCoordinates, ChunkState> OnChunkStateChanged;

		public ChunkedGridMap(int chunkSize = 32)
		{
			if (chunkSize < 1)
				throw new ArgumentOutOfRangeException(nameof(chunkSize));

			this.chunkSize = chunkSize;
		}

		public int ChunkSize => chunkSize;

		#region Cell access

		public bool TryGet(GridCoordinates coords, out TCell cell)
		{
			cell = default;

			if (!chunks.TryGetValue(ChunkOf(coords).Pack(), out var chunk))
				return false;

			if (chunk.State != ChunkState.Loaded && chunk.State != ChunkState.Active)
				return false;

			var local = LocalOf(coords);

			cell = chunk.Cells[local.ToIndex(chunkSize)];

			return true;
		}

		public bool TrySet(GridCoordinates coords, in TCell cell)
		{
			if (!chunks.TryGetValue(ChunkOf(coords).Pack(), out var chunk))
				return false;

			if (chunk.State != ChunkState.Loaded && chunk.State != ChunkState.Active)
				return false;

			var local = LocalOf(coords);

			chunk.Cells[local.ToIndex(chunkSize)] = cell;
			chunk.Dirty = true;

			return true;
		}

		public bool IsAvailable(GridCoordinates coords)
		{
			return chunks.TryGetValue(ChunkOf(coords).Pack(), out var chunk)
				&& (chunk.State == ChunkState.Loaded || chunk.State == ChunkState.Active);
		}

		#endregion

		#region Chunk lifecycle

		public ChunkState GetChunkState(ChunkCoordinates coords)
		{
			return chunks.TryGetValue(coords.Pack(), out var chunk)
				? chunk.State
				: ChunkState.Unloaded;
		}

		public bool IsChunkResident(ChunkCoordinates coords)
		{
			return chunks.TryGetValue(coords.Pack(), out var chunk)
				&& (chunk.State == ChunkState.Loaded || chunk.State == ChunkState.Active);
		}

		public void LoadChunk(ChunkCoordinates coords)
		{
			if (chunks.TryGetValue(coords.Pack(), out var existing))
			{
				if (existing.State == ChunkState.Unloaded)
					SetState(coords, existing, ChunkState.Loading);

				return;
			}

			var chunk = new Chunk
			{
				Cells = arrayPool.Count > 0 ? arrayPool.Pop() : new TCell[chunkSize * chunkSize],
				State = ChunkState.Loading,
				Dirty = false,
			};

			chunks.Add(coords.Pack(), chunk);

			Raise(coords, ChunkState.Loading);

			// Synchronous policy: Loading transitions straight to Loaded. Async policies
			// are a later layer (the state machine already supports them).
			SetState(coords, chunk, ChunkState.Loaded);
		}

		public void ActivateChunk(ChunkCoordinates coords)
		{
			if (chunks.TryGetValue(coords.Pack(), out var chunk) && chunk.State == ChunkState.Loaded)
				SetState(coords, chunk, ChunkState.Active);
		}

		public bool UnloadChunk(ChunkCoordinates coords)
		{
			if (!chunks.TryGetValue(coords.Pack(), out var chunk))
				return false;

			if (chunk.State != ChunkState.Loaded && chunk.State != ChunkState.Active)
				return false;

			// Terminal-state notification (state is already Unloaded semantically at this
			// point; the event lets consumers flush content before cells are recycled).
			Raise(coords, ChunkState.Unloaded);

			chunks.Remove(coords.Pack());

			Array.Clear(chunk.Cells, 0, chunk.Cells.Length);
			arrayPool.Push(chunk.Cells);

			return true;
		}

		public IEnumerable<ChunkCoordinates> ResidentChunks
		{
			get
			{
				foreach (var pair in chunks)
					if (pair.Value.State == ChunkState.Loaded || pair.Value.State == ChunkState.Active)
						yield return ChunkCoordinates.Unpack(pair.Key);
			}
		}

		public bool TryMarkChunkDirty(ChunkCoordinates coords)
		{
			if (!chunks.TryGetValue(coords.Pack(), out var chunk))
				return false;

			chunk.Dirty = true;
			return true;
		}

		public bool TryTakeChunkDirty(ChunkCoordinates coords)
		{
			if (!chunks.TryGetValue(coords.Pack(), out var chunk))
				return false;

			bool was = chunk.Dirty;
			chunk.Dirty = false;
			return was;
		}

		public bool TryCopyChunk(ChunkCoordinates coords, TCell[] destination)
		{
			if (destination == null || destination.Length < chunkSize * chunkSize)
				return false;

			if (!chunks.TryGetValue(coords.Pack(), out var chunk))
				return false;

			if (chunk.State != ChunkState.Loaded && chunk.State != ChunkState.Active)
				return false;

			Array.Copy(chunk.Cells, destination, chunkSize * chunkSize);

			return true;
		}

		public bool TrySetChunk(ChunkCoordinates coords, ReadOnlySpan<TCell> source)
		{
			if (source.Length < chunkSize * chunkSize)
				return false;

			if (!chunks.TryGetValue(coords.Pack(), out var chunk))
				return false;

			if (chunk.State != ChunkState.Loaded && chunk.State != ChunkState.Active)
				return false;

			source.Slice(0, chunkSize * chunkSize).CopyTo(chunk.Cells);

			chunk.Dirty = true;

			return true;
		}

		#endregion

		#region Internals

		private ChunkCoordinates ChunkOf(GridCoordinates coords)
		{
			// Floor-division handles negatives correctly.
			return new ChunkCoordinates(
				FloorDiv(coords.X, chunkSize),
				FloorDiv(coords.Y, chunkSize));
		}

		private GridCoordinates LocalOf(GridCoordinates coords)
		{
			return new GridCoordinates(
				Mod(coords.X, chunkSize),
				Mod(coords.Y, chunkSize));
		}

		private static int FloorDiv(int value, int divisor)
		{
			int result = value / divisor;

			if (value % divisor != 0 && value < 0)
				result--;

			return result;
		}

		private static int Mod(int value, int divisor)
		{
			int result = value % divisor;
			return result < 0 ? result + divisor : result;
		}

		private void SetState(ChunkCoordinates coords, Chunk chunk, ChunkState state)
		{
			chunk.State = state;
			Raise(coords, state);
		}

		private void Raise(ChunkCoordinates coords, ChunkState state)
		{
			OnChunkStateChanged?.Invoke(coords, state);
		}

		#endregion
	}
}
