using System;
using System.Collections.Generic;

using HereticalSolutions.Grid;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Grid interop bridge (spec §7, decision Q9): <see cref="ChunkedGridMap{TCell}"/>
	/// residency follows the WorldStreaming pipeline instead of
	/// <c>GridWorldStreamer</c>'s own radius logic — one anchor vocabulary
	/// for cell data <i>and</i> grid payload chunks.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The bridge subscribes to the streamer's residency events
	/// (<see cref="IStreamingEvents.CellResident"/> /
	/// <see cref="IStreamingEvents.CellUnloaded"/>) and loads/activates (or
	/// unloads) the grid chunks each cell's world bounds cover, per the
	/// supplied <see cref="IGridChunkCoverage"/>.
	/// </para>
	/// <para>
	/// Chunk residency is refcounted per cell: a chunk covered by two
	/// resident cells is loaded once and survives the unload of either
	/// (the multi-cell rule of spec §2.1 carried over to grid chunks).
	/// </para>
	/// <para>
	/// Direction of dependencies: WorldStreaming → Grid only. Grid is
	/// never aware of the streamer. Payload persistence stays with the
	/// map's <c>IChunkSerializer</c> hook — the bridge drives lifecycle,
	/// not serialization.
	/// </para>
	/// </remarks>
	public sealed class GridStreamingBridge<TCell> : IDisposable
		where TCell : struct
	{
		private readonly ChunkedGridMap<TCell> map;

		private readonly IStreamingManifest manifest;

		private readonly StreamingEvents events;

		private readonly IGridChunkCoverage coverage;

		private readonly bool activateOnLoad;

		private readonly Dictionary<long, int> referenceCounts =
			new Dictionary<long, int>();

		private readonly List<ChunkCoordinates> coverageBuffer =
			new List<ChunkCoordinates>();

		/// <summary>
		/// Creates the bridge and subscribes to the streamer's events.
		/// </summary>
		/// <param name="map">The chunked map whose residency is driven.</param>
		/// <param name="manifest">World description (cell bounds lookups).</param>
		/// <param name="events">
		/// The streamer's concrete event hub (same instance the
		/// <see cref="StreamingScheduler"/> was given).
		/// </param>
		/// <param name="coverage">Cell-bounds → chunk mapping.</param>
		/// <param name="activateOnLoad">
		/// When true (default), chunks transition Loaded → Active as they
		/// become covered by a resident cell.
		/// </param>
		public GridStreamingBridge(
			ChunkedGridMap<TCell> map,
			IStreamingManifest manifest,
			StreamingEvents events,
			IGridChunkCoverage coverage,
			bool activateOnLoad = true)
		{
			this.map = map ?? throw new ArgumentNullException(nameof(map));
			this.manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
			this.events = events ?? throw new ArgumentNullException(nameof(events));
			this.coverage = coverage ?? throw new ArgumentNullException(nameof(coverage));
			this.activateOnLoad = activateOnLoad;

			events.CellResident += OnCellResident;
			events.CellUnloaded += OnCellUnloaded;
		}

		/// <summary>Number of chunks currently held resident by the bridge.</summary>
		public int HeldChunkCount => referenceCounts.Count;

		/// <summary>Reference count of one chunk (0 when not held).</summary>
		public int GetReferenceCount(ChunkCoordinates chunk)
		{
			return referenceCounts.TryGetValue(chunk.Pack(), out int count) ? count : 0;
		}

		/// <summary>
		/// Unsubscribes from the events. Held chunks stay resident —
		/// releasing grid payload on teardown is the host's concern.
		/// </summary>
		public void Dispose()
		{
			events.CellResident -= OnCellResident;
			events.CellUnloaded -= OnCellUnloaded;
		}

		private void OnCellResident(StreamingCellId cell)
		{
			if (!manifest.TryGet(cell, out StreamingCellDescriptor descriptor))
				return;

			coverageBuffer.Clear();

			coverage.GetCoveredChunks(in descriptor, coverageBuffer);

			for (int i = 0; i < coverageBuffer.Count; i++)
			{
				ChunkCoordinates chunk = coverageBuffer[i];

				long key = chunk.Pack();

				referenceCounts.TryGetValue(key, out int count);

				if (count == 0)
				{
					if (!map.IsChunkResident(chunk))
						map.LoadChunk(chunk);

					if (activateOnLoad)
						map.ActivateChunk(chunk);
				}

				referenceCounts[key] = count + 1;
			}
		}

		private void OnCellUnloaded(StreamingCellId cell)
		{
			if (!manifest.TryGet(cell, out StreamingCellDescriptor descriptor))
				return;

			coverageBuffer.Clear();

			coverage.GetCoveredChunks(in descriptor, coverageBuffer);

			for (int i = 0; i < coverageBuffer.Count; i++)
			{
				ChunkCoordinates chunk = coverageBuffer[i];

				long key = chunk.Pack();

				if (!referenceCounts.TryGetValue(key, out int count) || count == 0)
					continue;

				if (count == 1)
				{
					referenceCounts.Remove(key);

					map.UnloadChunk(chunk);
				}
				else
				{
					referenceCounts[key] = count - 1;
				}
			}
		}
	}
}
