using System;
using System.Collections.Generic;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Distance sorting as an explicit opt-in helper over query result buffers.
	/// Replaces the legacy comparer side-channel wiring.
	/// </summary>
	public static class SpatialSort
	{
		/// <summary>
		/// Sorts results[0..count) by squared distance of each value's bounds center to origin.
		/// results and resultBounds must hold the same logical result set.
		/// </summary>
		public static void ByDistanceSquared<TValue, TBounds, TVector, TOps>(
			in TVector origin,
			TValue[] results,
			TBounds[] resultBounds,
			int count,
			TOps ops)
			where TOps : struct, IBoundsOps<TBounds, TVector>
			where TBounds : struct
			where TVector : struct
		{
			if (count <= 1)
				return;

			// Insertion sort: allocation-free, stable, and fast for the small result sets
			// spatial queries typically produce.
			for (int i = 1; i < count; i++)
			{
				TValue value = results[i];
				TBounds bounds = resultBounds[i];
				float key = ops.DistanceSquared(ops.Center(bounds), origin);

				int j = i - 1;

				while (j >= 0 && ops.DistanceSquared(ops.Center(resultBounds[j]), origin) > key)
				{
					results[j + 1] = results[j];
					resultBounds[j + 1] = resultBounds[j];

					j--;
				}

				results[j + 1] = value;
				resultBounds[j + 1] = bounds;
			}
		}

		/// <summary>
		/// Convenience overload for when bounds were not captured during the query:
		/// re-fetches them from the index. One dictionary lookup per element.
		/// </summary>
		public static void ByDistanceSquared<TValue, TBounds, TVector, TOps>(
			in TVector origin,
			TValue[] results,
			int count,
			ISpatialIndex<TValue, TBounds, TVector> index,
			TOps ops)
			where TOps : struct, IBoundsOps<TBounds, TVector>
			where TBounds : struct
			where TVector : struct
		{
			if (count <= 1)
				return;

			var keys = new float[count];

			for (int i = 0; i < count; i++)
			{
				if (index.TryGetBounds(results[i], out var bounds))
					keys[i] = ops.DistanceSquared(ops.Center(bounds), origin);
				else
					keys[i] = float.PositiveInfinity;
			}

			Array.Sort(keys, results, 0, count, Comparer<float>.Default);
		}
	}
}
