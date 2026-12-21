using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer.Internal
{
	/// <summary>
	/// Owner-thread marshalling queue. Backend callbacks (which may arrive on
	/// arbitrary VLC threads) post actions here; the owner thread drains the
	/// queue from <see cref="VideoPlayer.Pump"/>. No thread of its own.
	/// </summary>
	public sealed class MainThreadMarshaller
	{
		private readonly Queue<Action> actionQueue = new Queue<Action>();

		private readonly object queueLock = new object();

		/// <summary>Posts an action for the owner thread. Null actions are dropped.</summary>
		public void Post(Action action)
		{
			if (action == null)
				return;

			lock (queueLock)
			{
				actionQueue.Enqueue(action);
			}
		}

		/// <summary>
		/// Executes all queued actions on the calling (owner) thread.
		/// Exceptions propagate to the caller so the core can route them to
		/// <see cref="IVideoPlayer.ErrorOccurred"/>.
		/// </summary>
		public void Drain()
		{
			while (true)
			{
				Action action;

				lock (queueLock)
				{
					if (actionQueue.Count == 0)
						return;

					action = actionQueue.Dequeue();
				}

				action();
			}
		}

		/// <summary>Drops all queued actions without executing them (disposal path).</summary>
		public void Clear()
		{
			lock (queueLock)
			{
				actionQueue.Clear();
			}
		}

		public int PendingCount
		{
			get
			{
				lock (queueLock)
				{
					return actionQueue.Count;
				}
			}
		}
	}
}
