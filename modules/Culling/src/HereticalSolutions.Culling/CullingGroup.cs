using System;
using System.Collections.Generic;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Default <see cref="ICullingGroup"/>: a named set of cullable items
	/// with per-view visibility state, emitting delta events
	/// (became visible / became hidden) on <see cref="Update(in CullingView, int)"/>.
	/// Follows the Unity CullingGroup pattern: consumers register for deltas
	/// and drive the evaluation cadence themselves.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Internally the group keeps its members in a linear list and culls them
	/// through its <see cref="ICuller"/>; per (item, viewId) state lives in
	/// dictionaries that are retained between updates, so steady-state
	/// updates allocate nothing until an event handler subscription list or
	/// the membership itself changes.
	/// </para>
	/// <para>
	/// Not thread-safe; drive updates from one thread.
	/// </para>
	/// </remarks>
	public sealed class CullingGroup : ICullingGroup
	{
		private readonly string _name;
		private readonly ICuller _culler;

		private readonly List<ICullable> _items;

		// Per (item, viewId) last-known visibility.
		private readonly Dictionary<ICullable, Dictionary<int, bool>> _state;

		// Scratch buffers reused across updates.
		private readonly List<ICullable> _currentVisible;
		private readonly List<ICullable> _becameVisible;
		private readonly List<ICullable> _becameHidden;

		private bool _updating;

		/// <summary>
		/// Creates an empty group. When <paramref name="culler"/> is null,
		/// <see cref="FrustumCuller.Instance"/> is used.
		/// </summary>
		public CullingGroup(string name, ICuller culler = null)
		{
			_name = name ?? string.Empty;
			_culler = culler ?? FrustumCuller.Instance;

			_items = new List<ICullable>();

			_state = new Dictionary<ICullable, Dictionary<int, bool>>();

			_currentVisible = new List<ICullable>();
			_becameVisible = new List<ICullable>();
			_becameHidden = new List<ICullable>();
		}

		/// <inheritdoc/>
		public string Name => _name;

		/// <inheritdoc/>
		public int Count => _items.Count;

		/// <summary>
		/// The current members, in insertion order. Exposed for diagnostics
		/// and editor tooling; do not mutate the returned list.
		/// </summary>
		public IReadOnlyList<ICullable> Items => _items;

		/// <inheritdoc/>
		public ICuller Culler => _culler;

		/// <inheritdoc/>
		public event Action<CullingGroupDelta> ItemBecameVisible;

		/// <inheritdoc/>
		public event Action<CullingGroupDelta> ItemBecameHidden;

		#region Membership

		/// <inheritdoc/>
		public void Add(ICullable item)
		{
			if (item == null)
			{
				throw new ArgumentNullException(nameof(item));
			}

			if (_state.ContainsKey(item))
			{
				throw new ArgumentException(
					"[CullingGroup] Item is already a member",
					nameof(item));
			}

			_items.Add(item);

			// Empty map: unknown == hidden for every view.
			_state.Add(item, new Dictionary<int, bool>(1));
		}

		/// <inheritdoc/>
		public bool Remove(ICullable item)
		{
			if (item == null
				|| !_state.TryGetValue(item, out var views))
			{
				return false;
			}

			EmitHiddenForVisibleViews(item, views);

			_state.Remove(item);
			_items.Remove(item);

			return true;
		}

		/// <inheritdoc/>
		public bool Contains(ICullable item)
		{
			return item != null && _state.ContainsKey(item);
		}

		/// <inheritdoc/>
		public void Clear()
		{
			// Emit a final became-hidden for every visible (item, view) pair.
			foreach (var pair in _state)
			{
				EmitHiddenForVisibleViews(pair.Key, pair.Value);
			}

			_state.Clear();
			_items.Clear();
		}

		/// <inheritdoc/>
		public bool IsVisible(ICullable item, int viewId)
		{
			return item != null
				&& _state.TryGetValue(item, out var views)
				&& views.TryGetValue(viewId, out bool visible)
				&& visible;
		}

		private void EmitHiddenForVisibleViews(
			ICullable item,
			Dictionary<int, bool> views)
		{
			var handler = ItemBecameHidden;

			if (handler == null)
			{
				return;
			}

			foreach (var view in views)
			{
				if (view.Value)
				{
					handler(new CullingGroupDelta(item, view.Key, false));
				}
			}
		}

		#endregion

		#region Update

		/// <inheritdoc/>
		public int Update(in CullingView view, int viewId = 0)
		{
			if (_updating)
			{
				throw new InvalidOperationException(
					"[CullingGroup] Re-entrant Update is not supported");
			}

			_updating = true;

			try
			{
				var collector = new DeltaCollector(this);

				_culler.Cull(in view, (IReadOnlyList<ICullable>)_items, ref collector);

				int visibleCount = _currentVisible.Count;

				// Deltas against the last-known state of this view.
				for (int i = 0; i < visibleCount; i++)
				{
					ICullable item = _currentVisible[i];

					var views = _state[item];

					if (!views.TryGetValue(viewId, out bool wasVisible) || !wasVisible)
					{
						_becameVisible.Add(item);
					}
				}

				foreach (var pair in _state)
				{
					var views = pair.Value;

					if (views.TryGetValue(viewId, out bool wasVisible)
						&& wasVisible
						&& !_currentVisible.Contains(pair.Key))
					{
						_becameHidden.Add(pair.Key);
					}
				}

				// Commit state before firing so handlers observe the new state.
				for (int i = 0; i < _becameVisible.Count; i++)
				{
					_state[_becameVisible[i]][viewId] = true;
				}

				for (int i = 0; i < _becameHidden.Count; i++)
				{
					_state[_becameHidden[i]][viewId] = false;
				}

				var becameVisibleHandler = ItemBecameVisible;

				if (becameVisibleHandler != null)
				{
					for (int i = 0; i < _becameVisible.Count; i++)
					{
						becameVisibleHandler(
							new CullingGroupDelta(_becameVisible[i], viewId, true));
					}
				}

				var becameHiddenHandler = ItemBecameHidden;

				if (becameHiddenHandler != null)
				{
					for (int i = 0; i < _becameHidden.Count; i++)
					{
						becameHiddenHandler(
							new CullingGroupDelta(_becameHidden[i], viewId, false));
					}
				}

				_currentVisible.Clear();
				_becameVisible.Clear();
				_becameHidden.Clear();

				return visibleCount;
			}
			finally
			{
				_updating = false;
			}
		}

		private void CollectVisible(ICullable item)
		{
			_currentVisible.Add(item);
		}

		private struct DeltaCollector : ICullVisitor<ICullable>
		{
			private readonly CullingGroup _group;

			public DeltaCollector(CullingGroup group)
			{
				_group = group;
			}

			public bool Visit(ICullable item, ECullClassification classification)
			{
				if (classification != ECullClassification.Culled)
				{
					_group.CollectVisible(item);
				}

				return true;
			}
		}

		#endregion
	}
}
