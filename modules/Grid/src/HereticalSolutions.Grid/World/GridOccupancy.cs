using System;
using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Entity occupancy across grid instances. Snapshot span tile reads,
	/// entity → GridAddress reverse lookup (explicit AddOrMove,
	/// address-carried locations).
	/// </summary>
	public class GridOccupancy<TEntity> : IGridOccupancy<TEntity>
	{
		// Full address -> entities. GridAddress equality preserves every grid/coordinate bit.
		private readonly Dictionary<GridAddress, List<TEntity>> cells
			= new Dictionary<GridAddress, List<TEntity>>();

		// entity -> address
		private readonly Dictionary<TEntity, GridAddress> locations = new Dictionary<TEntity, GridAddress>();

		public bool Add(GridAddress address, TEntity entity)
		{
			if (locations.ContainsKey(entity))
				return false; // use AddOrMove for moves

			if (!cells.TryGetValue(address, out var list))
			{
				list = new List<TEntity>(2);
				cells.Add(address, list);
			}

			list.Add(entity);
			locations.Add(entity, address);

			return true;
		}

		public bool AddOrMove(GridAddress address, TEntity entity)
		{
			if (locations.TryGetValue(entity, out var oldAddress))
			{
				if (oldAddress.Equals(address))
					return true; // already there

				if (cells.TryGetValue(oldAddress, out var oldList))
				{
					oldList.Remove(entity);

					if (oldList.Count == 0)
						cells.Remove(oldAddress);
				}

				locations.Remove(entity);
			}

			return Add(address, entity);
		}

		public bool Remove(TEntity entity)
		{
			if (!locations.TryGetValue(entity, out var address))
				return false;

			if (cells.TryGetValue(address, out var list))
			{
				list.Remove(entity);

				if (list.Count == 0)
					cells.Remove(address);
			}

			locations.Remove(entity);

			return true;
		}

		public bool Move(GridAddress from, GridAddress to, TEntity entity)
		{
			if (!locations.TryGetValue(entity, out var current) || !current.Equals(from))
				return false;

			if (cells.TryGetValue(from, out var list))
			{
				list.Remove(entity);

				if (list.Count == 0)
					cells.Remove(from);
			}

			locations.Remove(entity);

			return Add(to, entity);
		}

		public bool TryGetLocation(TEntity entity, out GridAddress address)
			=> locations.TryGetValue(entity, out address);

		public ReadOnlySpan<TEntity> GetEntities(GridAddress address)
		{
			if (cells.TryGetValue(address, out var list))
				return new ReadOnlySpan<TEntity>(list.ToArray()); // Snapshot; Unity's API level lacks CollectionsMarshal

			return ReadOnlySpan<TEntity>.Empty;
		}

		public bool HasEntities(GridAddress address)
		{
			return cells.TryGetValue(address, out var list) && list.Count > 0;
		}

		public void ClearGrid(int gridId)
		{
			var emptyKeys = new List<GridAddress>();

			foreach (var pair in cells)
			{
				if (pair.Key.GridId != gridId)
					continue;

				foreach (var entity in pair.Value)
					locations.Remove(entity);

				emptyKeys.Add(pair.Key);
			}

			foreach (var key in emptyKeys)
				cells.Remove(key);
		}

		public void Clear()
		{
			cells.Clear();
			locations.Clear();
		}
	}
}
