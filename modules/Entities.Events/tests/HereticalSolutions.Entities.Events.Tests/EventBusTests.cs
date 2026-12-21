using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities.Events;

namespace HereticalSolutions.Entities.Events.Tests
{
	public struct DamageEvent
	{
		public EntityRef Target;
		public int Amount;
	}

	/// <summary>
	/// Event bus behaviour (EV1–EV4): emit/drain, exception isolation,
	/// EntityRef addressing, empty-frame dispatch.
	/// </summary>
	public class EventBusTests
	{
		[Test]
		public void EV1_EmittedEvent_IsDrainedOnce()
		{
			var bus = new EventBus(World.Create());
			var dispatcher = new EventDispatcher(bus);

			int calls = 0;
			DamageEvent received = default;
			dispatcher.Register<DamageEvent>(new Handler<DamageEvent>(p =>
			{
				calls++;
				received = p;
			}));

			bus.Emit(new DamageEvent { Target = new EntityRef(1, 0), Amount = 25 });

			dispatcher.DispatchAll();

			Assert.AreEqual(1, calls);
			Assert.AreEqual(25, received.Amount);
			Assert.AreEqual(new EntityRef(1, 0), received.Target, "EntityRef addressing through events");

			dispatcher.DispatchAll();
			Assert.AreEqual(1, calls, "Drained events must not re-fire");
		}

		[Test]
		public void EV2_ThrowingHandler_DoesNotAbortDispatch()
		{
			var bus = new EventBus(World.Create());
			var dispatcher = new EventDispatcher(bus);

			int goodCalls = 0;

			// Two handlers for the same payload type: shared drain, isolated throws.
			dispatcher.Register<DamageEvent>(new Handler<DamageEvent>(p => throw new System.Exception("boom")));
			dispatcher.Register<DamageEvent>(new Handler<DamageEvent>(p => goodCalls++));

			bus.Emit(new DamageEvent { Amount = 1 });
			dispatcher.DispatchAll();

			Assert.AreEqual(1, goodCalls, "Second handler must still receive the payload");
		}

		[Test]
		public void EV3_HandlerError_IsReported()
		{
			var bus = new EventBus(World.Create());
			var dispatcher = new EventDispatcher(bus);

			System.Type errorType = null;
			dispatcher.OnHandlerError = (type, _) => errorType = type;

			dispatcher.Register<DamageEvent>(new Handler<DamageEvent>(p => throw new System.Exception()));

			bus.Emit(new DamageEvent { Amount = 1 });
			dispatcher.DispatchAll();

			Assert.AreEqual(typeof(DamageEvent), errorType);
		}

		[Test]
		public void EV4_EmptyFrame_DispatchIsNoOp()
		{
			var bus = new EventBus(World.Create());
			var dispatcher = new EventDispatcher(bus);

			int calls = 0;
			dispatcher.Register<DamageEvent>(new Handler<DamageEvent>(p => calls++));

			dispatcher.DispatchAll();

			Assert.AreEqual(0, calls);
		}

		private class Handler<T> : IEventHandler<T>
		{
			private readonly System.Action<T> action;

			public Handler(System.Action<T> action) => this.action = action;

			public void Handle(in T payload) => action(payload);
		}
	}
}
