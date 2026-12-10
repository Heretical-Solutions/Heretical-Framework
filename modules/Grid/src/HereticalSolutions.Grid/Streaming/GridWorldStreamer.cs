using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Anchor-driven world streamer over a chunked map. Anchors are expressed in chunk
	/// coordinates directly (placement/world conversion is the caller's concern —
	/// chunk streaming is plane-agnostic).
	/// Budget-limited: a teleport never hitches (max loads/unloads per Process pass).
	/// </summary>
	public class GridWorldStreamer<TCell> : IGridWorldStreamer<TCell> where TCell : struct
	{
		private readonly ChunkedGridMap<TCell> map;

		private readonly int loadRadius;        // in chunks (Chebyshev)
		private readonly int unloadRadius;      // >= loadRadius (hysteresis)
		private readonly int maxLoadsPerPass;
		private readonly int maxUnloadsPerPass;

		private readonly HashSet<ChunkCoordinates> anchors = new HashSet<ChunkCoordinates>();

		public GridWorldStreamer(
			ChunkedGridMap<TCell> map,
			int loadRadius = 3,
			float unloadHysteresis = 1.5f,
			int maxLoadsPerPass = 4,
			int maxUnloadsPerPass = 4)
		{
			this.map = map ?? throw new ArgumentNullException(nameof(map));

			this.loadRadius = Math.Max(0, loadRadius);
			this.unloadRadius = Math.Max(loadRadius, (int)(loadRadius * unloadHysteresis));
			this.maxLoadsPerPass = Math.Max(1, maxLoadsPerPass);
			this.maxUnloadsPerPass = Math.Max(1, maxUnloadsPerPass);
		}

		public IChunkSerializer<TCell> Serializer { get; set; }

		public void SetAnchor(Vector3 worldPosition)
		{
			// Convenience overload: interpret the world position as CELL coordinates of
			// the map (identity placement, 1-unit tiles). For placed grids or non-unit
			// tiles use SetChunkAnchor.
			SetChunkAnchor(new ChunkCoordinates(
				(int)MathF.Floor(worldPosition.X / map.ChunkSize),
				(int)MathF.Floor(worldPosition.Z / map.ChunkSize)));
		}

		/// <summary>Explicit chunk-coordinate anchor (placement-agnostic).</summary>
		public void SetChunkAnchor(ChunkCoordinates coords)
		{
			anchors.Add(coords);
		}

		public void RemoveAnchor(Vector3 worldPosition)
		{
			anchors.Remove(new ChunkCoordinates(
				(int)MathF.Floor(worldPosition.X / map.ChunkSize),
				(int)MathF.Floor(worldPosition.Z / map.ChunkSize)));
		}

		public void RemoveChunkAnchor(ChunkCoordinates coords)
		{
			anchors.Remove(coords);
		}

		public void ClearAnchors() => anchors.Clear();

		public void Process()
		{
			var desired = ComputeDesired();

			// Loads: nearest-first, budget-limited.
			var loads = new List<ChunkCoordinates>();

			foreach (var coords in desired)
				if (!map.IsChunkResident(coords))
					loads.Add(coords);

			loads.Sort((a, b) => DistanceToNearestAnchor(a).CompareTo(DistanceToNearestAnchor(b)));

			int loaded = 0;

			foreach (var coords in loads)
			{
				if (loaded >= maxLoadsPerPass)
					break;

				map.LoadChunk(coords);

				if (Serializer != null)
				{
					var buffer = new TCell[map.ChunkSize * map.ChunkSize];

					if (Serializer.TryLoad(coords, buffer))
						map.TrySetChunk(coords, buffer);
				}

				loaded++;
			}

			// Unloads: anything resident but not desired beyond hysteresis.
			int unloaded = 0;

			var toUnload = new List<ChunkCoordinates>();

			foreach (var coords in map.ResidentChunks)
				if (!desired.Contains(coords) && DistanceToNearestAnchor(coords) > unloadRadius)
					toUnload.Add(coords);

			foreach (var coords in toUnload)
			{
				if (unloaded >= maxUnloadsPerPass)
					break;

				if (Serializer != null && map.TryTakeChunkDirty(coords))
				{
					var buffer = new TCell[map.ChunkSize * map.ChunkSize];

					if (map.TryCopyChunk(coords, buffer))
						Serializer.Save(coords, buffer);
				}

				map.UnloadChunk(coords);

				unloaded++;
			}
		}

		private HashSet<ChunkCoordinates> ComputeDesired()
		{
			var desired = new HashSet<ChunkCoordinates>();

			foreach (var anchor in anchors)
			{
				for (int dx = -loadRadius; dx <= loadRadius; dx++)
				for (int dy = -loadRadius; dy <= loadRadius; dy++)
				{
					desired.Add(new ChunkCoordinates(anchor.X + dx, anchor.Y + dy));
				}
			}

			return desired;
		}

		private int DistanceToNearestAnchor(ChunkCoordinates coords)
		{
			int best = int.MaxValue;

			foreach (var anchor in anchors)
			{
				int d = Math.Max(
					Math.Abs(coords.X - anchor.X),
					Math.Abs(coords.Y - anchor.Y)); // Chebyshev

				if (d < best)
					best = d;
			}

			return best;
		}
	}
}
