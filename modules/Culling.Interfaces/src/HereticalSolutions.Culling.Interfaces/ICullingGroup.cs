using System;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Payload of a culling-group delta event: which item changed visibility
	/// for which view.
	/// </summary>
	public readonly struct CullingGroupDelta
	{
		/// <summary>The item whose visibility changed.</summary>
		public readonly ICullable Item;

		/// <summary>
		/// Identifier of the view the change applies to (the
		/// <c>viewId</c> passed to
		/// <see cref="ICullingGroup.Update(in CullingView, int)"/>).
		/// </summary>
		public readonly int ViewId;

		/// <summary>The new visibility state.</summary>
		public readonly bool IsVisible;

		public CullingGroupDelta(ICullable item, int viewId, bool isVisible)
		{
			Item = item;
			ViewId = viewId;
			IsVisible = isVisible;
		}

		public override string ToString()
		{
			return $"CullingGroupDelta(view:{ViewId} visible:{IsVisible} item:{Item})";
		}
	}

	/// <summary>
	/// A named set of cullable items with per-view visibility state. Calling
	/// <see cref="Update(in CullingView, int)"/> re-evaluates every member
	/// against the given view and emits DELTA events — an item that became
	/// visible produces <see cref="ItemBecameVisible"/>, an item that became
	/// hidden produces <see cref="ItemBecameHidden"/>. Items whose state did
	/// not change produce no event (no missed transitions, no duplicates).
	/// </summary>
	/// <remarks>
	/// <para>
	/// An item is "visible" when it is reported by the culler with a
	/// classification other than <see cref="ECullClassification.Culled"/>
	/// (members the culler does not report — e.g. outside an indexed
	/// broadphase envelope — are treated as culled).
	/// </para>
	/// <para>
	/// State is tracked per view id, so one group can serve several views
	/// (split-screen): each view gets its own delta stream and the group
	/// membership stays shared. Composed views are expressed as several
	/// updates with distinct view ids.
	/// </para>
	/// <para>
	/// An item added while it matches the view emits
	/// <see cref="ItemBecameVisible"/> on the NEXT update (its initial state
	/// is "unknown/hidden"); an item removed while visible emits
	/// <see cref="ItemBecameHidden"/> immediately upon removal.
	/// <see cref="Clear"/> emits <see cref="ItemBecameHidden"/> for every
	/// currently-visible member.
	/// </para>
	/// <para>
	/// Delta events fire on cull invocation, not automatically per frame —
	/// consumers drive the cadence. Events fire synchronously from
	/// <see cref="Update(in CullingView, int)"/>; handlers must not mutate
	/// the group membership.
	/// </para>
	/// </remarks>
	public interface ICullingGroup
	{
		/// <summary>The name of this group.</summary>
		string Name { get; }

		/// <summary>Number of member items.</summary>
		int Count { get; }

		/// <summary>
		/// The culler used by <see cref="Update(in CullingView, int)"/>.
		/// </summary>
		ICuller Culler { get; }

		/// <summary>
		/// Fired when an item transitions hidden -&gt; visible for a view
		/// (<see cref="CullingGroupDelta.IsVisible"/> is true).
		/// </summary>
		event Action<CullingGroupDelta> ItemBecameVisible;

		/// <summary>
		/// Fired when an item transitions visible -&gt; hidden for a view
		/// (<see cref="CullingGroupDelta.IsVisible"/> is false), including
		/// removal of a currently-visible item and <see cref="Clear"/>.
		/// </summary>
		event Action<CullingGroupDelta> ItemBecameHidden;

		/// <summary>
		/// Adds an item. Throws <see cref="ArgumentException"/> when the item
		/// is already a member. Emits no events.
		/// </summary>
		void Add(ICullable item);

		/// <summary>
		/// Removes an item. When the item is currently visible for any view,
		/// one <see cref="ItemBecameHidden"/> event per such view is emitted
		/// before the removal completes. Returns false when the item was not
		/// a member (no events then).
		/// </summary>
		bool Remove(ICullable item);

		/// <summary>
		/// True when the item is a member.
		/// </summary>
		bool Contains(ICullable item);

		/// <summary>
		/// Removes all members. One <see cref="ItemBecameHidden"/> per
		/// currently-visible (item, view) pair is emitted first.
		/// </summary>
		void Clear();

		/// <summary>
		/// The last computed visibility of <paramref name="item"/> for
		/// <paramref name="viewId"/>: false for items that were never updated
		/// (initial state is hidden/unknown) and for non-members.
		/// </summary>
		bool IsVisible(ICullable item, int viewId);

		/// <summary>
		/// Re-evaluates every member against <paramref name="view"/> and
		/// emits delta events for the (item, <paramref name="viewId"/>) pairs
		/// whose visibility changed since the last update of that view.
		/// Allocation-free for the caller (state and scratch buffers are
		/// retained and reused internally).
		/// </summary>
		/// <returns>
		/// Number of members classified as visible for this view.
		/// </returns>
		int Update(in CullingView view, int viewId = 0);
	}
}
