using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Central audio event dispatcher for decoupled audio events.
	/// </summary>
	public class AudioEventHub : IDisposable
	{
		private readonly Dictionary<Type, List<Delegate>> handlers = new Dictionary<Type, List<Delegate>>();
		private readonly object lockObject = new object();

		/// <summary>
		/// Subscribes to an audio event type.
		/// </summary>
		/// <typeparam name="TEvent">Event type.</typeparam>
		/// <param name="handler">Event handler.</param>
		/// <returns>Subscription token.</returns>
		public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
		{
			lock (lockObject)
			{
				Type eventType = typeof(TEvent);
				if (!handlers.ContainsKey(eventType))
				{
					handlers[eventType] = new List<Delegate>();
				}
				handlers[eventType].Add(handler);
				return new EventSubscription<TEvent>(this, handler);
			}
		}

		/// <summary>
		/// Publishes an event to all subscribers of a specific type.
		/// </summary>
		/// <typeparam name="TEvent">Event type.</typeparam>
		/// <param name="evt">Event object.</param>
		public void Publish<TEvent>(TEvent evt)
		{
			lock (lockObject)
			{
				Type eventType = typeof(TEvent);
				if (handlers.TryGetValue(eventType, out var list))
				{
					foreach (var handler in list)
					{
						try
						{
							((Action<TEvent>)handler)(evt);
						}
						catch (Exception)
						{
							// ignore handler exceptions to preserve other handlers
						}
					}
				}
			}
		}

		/// <summary>
		/// Unsubscribes a handler from an event.
		/// </summary>
		public void Unsubscribe<TEvent>(Action<TEvent> handler)
		{
			lock (lockObject)
			{
				Type eventType = typeof(TEvent);
				if (handlers.TryGetValue(eventType, out var list))
				{
					list.Remove(handler);
				}
			}
		}

		/// <summary>
		/// Clears all subscriptions.
		/// </summary>
		public void Dispose()
		{
			lock (lockObject)
			{
				handlers.Clear();
			}
		}

		/// <summary>
		/// A subscription token — unsubscribes when disposed.
		/// </summary>
		private class EventSubscription<TEvent> : IDisposable
		{
			private readonly AudioEventHub hub;
			private readonly Action<TEvent> handler;

			public EventSubscription(AudioEventHub hub, Action<TEvent> handler)
			{
				this.hub = hub;
				this.handler = handler;
			}

			public void Dispose()
			{
				hub.Unsubscribe(handler);
			}
		}
	}
}
