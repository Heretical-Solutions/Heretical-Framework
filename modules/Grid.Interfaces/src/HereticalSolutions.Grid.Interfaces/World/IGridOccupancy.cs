using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Entities on tiles across grid instances.
	/// </summary>
	public interface IGridOccupancy<TEntity>
	{
		/// <summary>Adds the entity; fails if it is already tracked.</summary>
		bool Add(GridAddress address, TEntity entity);

		/// <summary>Adds or moves the entity to the address (explicit move semantics).</summary>
		bool AddOrMove(GridAddress address, TEntity entity);

		bool Remove(TEntity entity);

		bool Move(GridAddress from, GridAddress to, TEntity entity);

		bool TryGetLocation(TEntity entity, out GridAddress address);

		/// <summary>Read-only span over a newly allocated snapshot of entities at an address.</summary>
		System.ReadOnlySpan<TEntity> GetEntities(GridAddress address);

		bool HasEntities(GridAddress address);

		void ClearGrid(int gridId);

		void Clear();
	}
}
