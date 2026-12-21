using System;
using System.Collections.Generic;

using Arch.Core;

namespace HereticalSolutions.Entities.Events
{
	/// <summary>
	/// Marker tag component identifying an event entity carrying TPayload.
	/// </summary>
	public struct EventTag<TPayload> { }

	/// <summary>Handler for drained event payloads. Throwing is isolated by the dispatcher.</summary>
	public interface IEventHandler<TPayload>
	{
		void Handle(in TPayload payload);
	}

	/// <summary>
	/// Event-world bus: events are ephemeral entities in a dedicated Arch
	/// world; handlers drain them per frame with exception isolation.
	/// Cross-entity addressing inside payloads uses EntityRef, never raw ids.
	/// </summary>
	public sealed class EventBus
	{
		private readonly World eventWorld;

		public EventBus(World eventWorld)
		{
			this.eventWorld = eventWorld ?? throw new ArgumentNullException(nameof(eventWorld));
		}

		public World World => eventWorld;

		public void Emit<TPayload>(in TPayload payload)
		{
			// Note: World.Create(params Type[]) hits a Unity ScriptableObject
			// path in Arch 2.1 (crashes off playmode); parameterless create +
			// typed Add is the safe route.
			var entity = eventWorld.Create();

			eventWorld.Add(entity, default(EventTag<TPayload>));
			eventWorld.Add(entity, payload);
		}
	}

	/// <summary>
	/// Per-payload-type drain-and-dispatch: query, copy, destroy, invoke.
	/// Handlers are exception-isolated (one failing handler does not abort
	/// the frame's remaining events).
	/// </summary>
	public sealed class EventDispatcher
	{
		private readonly World eventWorld;

		private readonly List<Action> drainers = new List<Action>();

		private readonly Dictionary<Type, object> registrations = new Dictionary<Type, object>();

		public EventDispatcher(World eventWorld)
		{
			this.eventWorld = eventWorld;
		}

		public EventDispatcher(EventBus bus) : this(bus.World) { }

		/// <summary>
		/// Register a handler for TPayload. Multiple handlers per payload type
		/// share one drainer: events are drained once, then every handler is
		/// invoked (each exception-isolated).
		/// </summary>
		public void Register<TPayload>(IEventHandler<TPayload> handler)
		{
			if (registrations.TryGetValue(typeof(TPayload), out var existing))
			{
				((Registration<TPayload>)existing).Handlers.Add(handler);
				return;
			}

			var registration = new Registration<TPayload>
			{
				Query = new QueryDescription().WithAll<EventTag<TPayload>, TPayload>(),
				Handlers = { handler }
			};

			registrations[typeof(TPayload)] = registration;

			drainers.Add(() => Drain(registration));
		}

		private void Drain<TPayload>(Registration<TPayload> registration)
		{
			registration.Payloads.Clear();
			registration.Entities.Clear();

			var query = registration.Query;
			var payloads = registration.Payloads;
			var entities = registration.Entities;

			eventWorld.Query(in query, (Entity entity, ref TPayload payload) =>
			{
				payloads.Add(payload);
				entities.Add(entity);
			});

			foreach (var entity in entities)
				eventWorld.Destroy(entity);

			foreach (var payload in payloads)
			{
				foreach (var handler in registration.Handlers)
				{
					try
					{
						handler.Handle(in payload);
					}
					catch (Exception exception)
					{
						OnHandlerError(typeof(TPayload), exception);
					}
				}
			}
		}

		private sealed class Registration<TPayload>
		{
			public QueryDescription Query;

			public readonly List<TPayload> Payloads = new List<TPayload>();

			public readonly List<Entity> Entities = new List<Entity>();

			public readonly List<IEventHandler<TPayload>> Handlers = new List<IEventHandler<TPayload>>();
		}

		/// <summary>Drain all registered event types. Call once per frame, first.</summary>
		public void DispatchAll()
		{
			foreach (var drainer in drainers)
				drainer();
		}

		/// <summary>Handler exception hook. Base: rethrow-free default logs nowhere;
		/// assign to plug into HereticalSolutions.Logging.</summary>
		public Action<Type, Exception> OnHandlerError { get; set; } = (_, __) => { };
	}
}
