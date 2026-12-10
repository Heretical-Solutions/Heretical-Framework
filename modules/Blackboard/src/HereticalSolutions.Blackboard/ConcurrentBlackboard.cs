using System;
using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Thread-safe blackboard. Every operation runs under an exclusive
	/// lock. Change notifications fire OUTSIDE the lock so subscribers
	/// cannot deadlock the board. Note that a subscriber therefore observes
	/// a state that may already have moved on; notifications describe what
	/// happened, not what is current.
	/// </summary>
	public class ConcurrentBlackboard
		: Blackboard
	{
		private readonly object gate = new object();

		private readonly ThreadLocal<List<Action>> deferredNotifications
			= new ThreadLocal<List<Action>>(() => new List<Action>());

		public override bool Has<T>(BlackboardKey<T> key)
		{
			lock (gate)
				return base.Has(key);
		}

		public override bool Has(string keyName)
		{
			lock (gate)
				return base.Has(keyName);
		}

		public override T Get<T>(BlackboardKey<T> key)
		{
			lock (gate)
				return base.Get(key);
		}

		public override bool TryGet<T>(BlackboardKey<T> key, out T value)
		{
			lock (gate)
				return base.TryGet(key, out value);
		}

		public override object GetObject(string keyName)
		{
			lock (gate)
				return base.GetObject(keyName);
		}

		public override bool TryGetObject(string keyName, out object value)
		{
			lock (gate)
				return base.TryGetObject(keyName, out value);
		}

		public override void Set<T>(BlackboardKey<T> key, T value)
		{
			lock (gate)
			{
				base.Set(key, value);
			}

			FlushNotifications();
		}

		public override void SetObject(IBlackboardKey key, object value)
		{
			lock (gate)
			{
				base.SetObject(key, value);
			}

			FlushNotifications();
		}

		public override void SetValue(IBlackboardKey key, IBlackboardValue value)
		{
			lock (gate)
			{
				base.SetValue(key, value);
			}

			FlushNotifications();
		}

		public override bool Remove<T>(BlackboardKey<T> key)
		{
			bool removed;

			lock (gate)
			{
				removed = base.Remove(key);
			}

			FlushNotifications();

			return removed;
		}

		public override bool Remove(string keyName)
		{
			bool removed;

			lock (gate)
			{
				removed = base.Remove(keyName);
			}

			FlushNotifications();

			return removed;
		}

		public override void Clear()
		{
			lock (gate)
			{
				base.Clear();
			}

			FlushNotifications();
		}

		public override IDisposable Batch()
		{
			Monitor.Enter(gate);

			var inner = base.Batch();

			return new ConcurrentBatchHandle(this, inner);
		}

		/// <summary>
		/// Intercepts the base notification raise: instead of invoking
		/// subscribers under the lock, notifications are queued on the
		/// current thread and flushed after the lock is released.
		/// </summary>
		internal override void Dispatch(BlackboardChange change)
		{
			// Re-entrancy guard: Dispatch is reached through base methods
			// that already hold the lock, so queue instead of invoking.
			var changeCopy = change;

			deferredNotifications.Value.Add(() => base.Dispatch(changeCopy));
		}

		private void FlushNotifications()
		{
			var pending = deferredNotifications.Value;

			if (pending.Count == 0)
				return;

			var copy = pending.ToArray();

			pending.Clear();

			foreach (var notification in copy)
				notification();
		}

		private sealed class ConcurrentBatchHandle
			: IDisposable
		{
			private ConcurrentBlackboard owner;

			private readonly IDisposable inner;

			public ConcurrentBatchHandle(
				ConcurrentBlackboard owner,
				IDisposable inner)
			{
				this.owner = owner;

				this.inner = inner;
			}

			public void Dispose()
			{
				if (owner == null)
					return;

				inner.Dispose();

				Monitor.Exit(owner.gate);

				var board = owner;

				owner = null;

				board.FlushNotifications();
			}
		}
	}
}
