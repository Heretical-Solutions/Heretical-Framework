using System;
using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The pass list's reorder/toggle bookkeeping (architecture doc §9.2
	/// Passes tab). Pure logic — no ImGui calls — so it is
	/// headless-testable.
	/// </summary>
	/// <remarks>
	/// <see cref="Move"/> swaps the moved entry with its neighbour AND
	/// swaps their <see cref="PassEntryState.Order"/> values, so the list
	/// stays the sorted-by-order projection of the pipeline's execution
	/// order without a re-sort. (The built-in passes carry a fixed
	/// <c>IPass.Order</c>; the bookkeeping governs the workbench's display
	/// and any pass whose order the host controls.)
	/// </remarks>
	public static class PassListBookkeeping
	{
		/// <summary>
		/// Moves the entry at <paramref name="index"/> by
		/// <paramref name="delta"/> positions (clamped to the list bounds;
		/// typical deltas are ±1), swapping order values with each
		/// neighbour it passes.
		/// </summary>
		/// <returns>
		/// The entry's new index, or -1 when the list is empty /
		/// <paramref name="index"/> is out of range.
		/// </returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="passes"/> is <c>null</c>.
		/// </exception>
		public static int Move(
			IList<PassEntryState> passes,
			int index,
			int delta)
		{
			if (passes == null)
			{
				throw new ArgumentNullException(nameof(passes));
			}

			if (index < 0 || index >= passes.Count)
			{
				return -1;
			}

			int target = index + delta;

			if (target < 0)
			{
				target = 0;
			}

			if (target > passes.Count - 1)
			{
				target = passes.Count - 1;
			}

			int step = target > index ? 1 : -1;

			for (int i = index; i != target; i += step)
			{
				SwapWithOrderExchange(passes, i, i + step);
			}

			return target;
		}

		/// <summary>
		/// Sets the enabled flag of the entry at <paramref name="index"/>.
		/// </summary>
		/// <returns>
		/// <c>false</c> when <paramref name="index"/> is out of range
		/// (no-op).
		/// </returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="passes"/> is <c>null</c>.
		/// </exception>
		public static bool Toggle(
			IList<PassEntryState> passes,
			int index,
			bool enabled)
		{
			if (passes == null)
			{
				throw new ArgumentNullException(nameof(passes));
			}

			if (index < 0 || index >= passes.Count)
			{
				return false;
			}

			passes[index].Enabled = enabled;

			return true;
		}

		private static void SwapWithOrderExchange(
			IList<PassEntryState> passes,
			int a,
			int b)
		{
			PassEntryState entryA = passes[a];
			PassEntryState entryB = passes[b];

			int orderA = entryA.Order;

			entryA.Order = entryB.Order;
			entryB.Order = orderA;

			passes[a] = entryB;
			passes[b] = entryA;
		}
	}
}
