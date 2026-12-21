using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Grid;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// <see cref="IGridChunkCoverage"/> over a uniform square-chunk XZ grid:
	/// chunks are <c>chunkWorldSize</c> world units on a side,
	/// chunk (cx, cy) covers
	/// [cx·size, (cx+1)·size) × [(cy·size), (cy+1)·size) on the XZ plane.
	/// Chunk coordinate Y is the grid's second axis, matching
	/// <c>GridWorldStreamer.SetAnchor</c> (world X → chunk X, world Z → chunk Y).
	/// </summary>
	public sealed class UniformGridChunkCoverage : IGridChunkCoverage
	{
		private readonly float chunkWorldSize;

		public UniformGridChunkCoverage(float chunkWorldSize)
		{
			if (chunkWorldSize <= 0f)
				throw new ArgumentOutOfRangeException(nameof(chunkWorldSize));

			this.chunkWorldSize = chunkWorldSize;
		}

		/// <summary>World-space edge length of one chunk.</summary>
		public float ChunkWorldSize => chunkWorldSize;

		/// <inheritdoc/>
		public void GetCoveredChunks(
			in StreamingCellDescriptor descriptor,
			ICollection<ChunkCoordinates> output)
		{
			Vector3 min = descriptor.Bounds.Min;
			Vector3 max = descriptor.Bounds.Max;

			// Half-open cell coverage: a boundary shared with the next chunk
			// belongs to that chunk. +epsilon guards float representations of
			// exact chunk edges (e.g. 16.0f stored as 15.999998f would
			// otherwise under-cover by one column).
			float maxX = max.X - chunkWorldSize * 1e-4f;
			float maxZ = max.Z - chunkWorldSize * 1e-4f;

			if (maxX < min.X) maxX = min.X;
			if (maxZ < min.Z) maxZ = min.Z;

			int x0 = FloorToInt(min.X / chunkWorldSize);
			int x1 = FloorToInt(maxX / chunkWorldSize);
			int z0 = FloorToInt(min.Z / chunkWorldSize);
			int z1 = FloorToInt(maxZ / chunkWorldSize);

			for (int x = x0; x <= x1; x++)
			for (int z = z0; z <= z1; z++)
				output.Add(new ChunkCoordinates(x, z));
		}

		private static int FloorToInt(float value)
		{
			int truncated = (int)value;

			return value < truncated ? truncated - 1 : truncated;
		}
	}
}
