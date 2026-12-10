using System;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Filter chain with short-circuiting: an
	/// <see cref="IVisibilityFilter"/> made of an ordered list of other
	/// filters. Each filter receives the classification produced by the
	/// previous one; the first <see cref="ECullClassification.Culled"/>
	/// result stops the chain (later filters are NOT invoked).
	/// </summary>
	/// <remarks>
	/// The chain may only restrict or downgrade visibility: a filter
	/// returning a classification HIGHER than its input is clamped back to
	/// the input. This preserves the conservative contract of the built-in
	/// filters (no false visibility).
	/// </remarks>
	public sealed class CompositeVisibilityFilter : IVisibilityFilter
	{
		private readonly IVisibilityFilter[] _filters;

		/// <summary>
		/// Creates a chain over the given filters (may be empty; a null
		/// array is equivalent to empty).
		/// </summary>
		public CompositeVisibilityFilter(params IVisibilityFilter[] filters)
		{
			_filters = filters ?? Array.Empty<IVisibilityFilter>();
		}

		/// <summary>The filters in chain order.</summary>
		public IVisibilityFilter[] Filters => _filters;

		/// <inheritdoc/>
		public ECullClassification Filter(
			in CullingView view,
			ICullable item,
			in HereticalSolutions.SpacePartitioning.AABB3 bounds,
			ECullClassification current)
		{
			for (int i = 0; i < _filters.Length; i++)
			{
				ECullClassification refined = _filters[i].Filter(
					in view,
					item,
					in bounds,
					current);

				// Clamp upgrades: visibility may only be restricted.
				if (refined > current)
				{
					refined = current;
				}

				current = refined;

				if (current == ECullClassification.Culled)
				{
					return ECullClassification.Culled;
				}
			}

			return current;
		}
	}
}
