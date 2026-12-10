using System;
using System.Collections.Generic;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Ordered, exception-isolated dispatcher for <see cref="IRebaseHandler"/>
	/// consumers. Drives the phased rebase notification
	/// (Prepare → Apply → Settled).
	/// </summary>
	/// <remarks>
	/// Handlers run in ascending <see cref="IRebaseHandler.Order"/>; ties
	/// break by registration order. If a handler throws, the exception is
	/// caught, reported through <see cref="HandlerException"/>, and dispatch
	/// continues with the next handler — one bad consumer cannot corrupt the
	/// rebase. Exceptions never propagate out of the dispatch methods.
	/// <para>
	/// Registering or unregistering during a dispatch takes effect on the
	/// next dispatch; the in-flight phase iterates a stable snapshot.
	/// </para>
	/// <para>
	/// Per the module conventions there is no logging dependency; exception
	/// reporting goes through the <see cref="HandlerException"/> delegate
	/// event only. Subscribing nothing to it means exceptions are swallowed
	/// (after isolation), which is the intended default for tests.
	/// </para>
	/// </remarks>
	public sealed class RebaseRegistry
	{
		/// <summary>
		/// Reports an exception thrown by a handler during a dispatch.
		/// Parameters: the offending handler, the phase it failed in, the
		/// exception it threw.
		/// </summary>
		public event Action<IRebaseHandler, ERebasePhase, Exception> HandlerException;

		private readonly List<IRebaseHandler> _handlers = new List<IRebaseHandler>();

		private IRebaseHandler[] _sorted;

		private bool _dirty;

		/// <summary>Number of registered handlers.</summary>
		public int Count => _handlers.Count;

		/// <summary>
		/// Registers a handler. Throws if the handler is already registered.
		/// </summary>
		public void Register(IRebaseHandler handler)
		{
			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			if (_handlers.Contains(handler))
			{
				throw new InvalidOperationException(
					"The handler is already registered.");
			}

			_handlers.Add(handler);

			_dirty = true;
		}

		/// <summary>
		/// Unregisters a handler. Returns false when it was not registered.
		/// </summary>
		public bool Unregister(IRebaseHandler handler)
		{
			if (handler == null)
			{
				return false;
			}

			bool removed = _handlers.Remove(handler);

			if (removed)
			{
				_dirty = true;
			}

			return removed;
		}

		/// <summary>True when the handler is registered.</summary>
		public bool Contains(IRebaseHandler handler)
		{
			return _handlers.Contains(handler);
		}

		/// <summary>Removes every handler.</summary>
		public void Clear()
		{
			_handlers.Clear();

			_sorted = null;

			_dirty = false;
		}

		/// <summary>
		/// Dispatches one phase of a rebase notification to every registered
		/// handler, in order, isolating exceptions.
		/// </summary>
		public void Dispatch(in RebaseArgs args)
		{
			IRebaseHandler[] sorted = GetSorted();

			for (int i = 0; i < sorted.Length; i++)
			{
				IRebaseHandler handler = sorted[i];

				try
				{
					switch (args.Phase)
					{
						case ERebasePhase.Prepare:
							handler.OnRebasePrepare(args);
							break;

						case ERebasePhase.Apply:
							handler.OnRebaseApply(args);
							break;

						default:
							handler.OnRebaseSettled(args);
							break;
					}
				}
				catch (Exception exception)
				{
					HandlerException?.Invoke(handler, args.Phase, exception);
				}
			}
		}

		/// <summary>
		/// Dispatches the full Prepare → Apply → Settled sequence for a
		/// rebase from <paramref name="previousOffset"/> to
		/// <paramref name="newOffset"/>.
		/// </summary>
		/// <remarks>
		/// The offset state change itself is owned by the orchestrator; this
		/// convenience is for standalone use of the registry (tests, custom
		/// drivers) where the caller already applied the offset.
		/// </remarks>
		public void DispatchAll(
			System.Numerics.Vector3 previousOffset,
			System.Numerics.Vector3 newOffset,
			long sequence)
		{
			var args = new RebaseArgs(
				previousOffset,
				newOffset,
				sequence,
				ERebasePhase.Prepare);

			Dispatch(in args);

			var applyArgs = args.ForPhase(ERebasePhase.Apply);

			Dispatch(in applyArgs);

			var settledArgs = args.ForPhase(ERebasePhase.Settled);

			Dispatch(in settledArgs);
		}

		private IRebaseHandler[] GetSorted()
		{
			if (!_dirty && _sorted != null)
			{
				return _sorted;
			}

			IRebaseHandler[] sorted = _handlers.ToArray();

			// Insertion sort: stable (ties keep registration order), and the
			// registration list is expected to be small and nearly sorted.
			for (int i = 1; i < sorted.Length; i++)
			{
				IRebaseHandler item = sorted[i];

				int j = i - 1;

				while (j >= 0 && sorted[j].Order > item.Order)
				{
					sorted[j + 1] = sorted[j];
					j--;
				}

				sorted[j + 1] = item;
			}

			_sorted = sorted;

			_dirty = false;

			return _sorted;
		}
	}
}
