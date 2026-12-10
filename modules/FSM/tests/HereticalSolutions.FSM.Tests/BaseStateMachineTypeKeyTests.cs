using System;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests using Type as the key type.
	/// </summary>
	[TestFixture]
	public class BaseStateMachineTypeKeyTests
	{
		public class StateA : TestState
		{
			public StateA() : base("A") { }
		}

		public class StateB : TestState
		{
			public StateB() : base("B") { }
		}

		public class StateC : TestState
		{
			public StateC() : base("C") { }
		}

		private TestSubscribableFactory subscribableFactory;

		private StateMachineBuilder<Type, TestState> builder;

		[SetUp]
		public void SetUp()
		{
			subscribableFactory = new TestSubscribableFactory();

			builder = new StateMachineBuilder<Type, TestState>()
				.New(subscribableFactory);
		}

		[Test]
		public void GetState_ByType_ReturnsState()
		{
			var stateA = new StateA();

			var machine = builder
				.AddState(typeof(StateA), stateA)
				.AddState(typeof(StateB), new StateB())
				.SetInitialState(typeof(StateA))
				.Build();

			Assert.AreSame(stateA, machine.GetState(typeof(StateA)));
		}

		[Test]
		public void TransitToImmediately_ByType_ChangesState()
		{
			var stateA = new StateA();
			var stateB = new StateB();

			var machine = builder
				.AddState(typeof(StateA), stateA)
				.AddState(typeof(StateB), stateB)
				.SetInitialState(typeof(StateA))
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					typeof(StateB),
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void Handle_ByType_ChangesState()
		{
			var stateA = new StateA();
			var stateB = new StateB();

			var transition = new FSMTransition<Type>(
				typeof(AtoBEvent),
				typeof(StateA),
				typeof(StateB));

			var machine = builder
				.AddState(typeof(StateA), stateA)
				.AddState(typeof(StateB), stateB)
				.AddTransition(transition)
				.SetInitialState(typeof(StateA))
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					typeof(AtoBEvent),
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void Handle_FromWrongType_ReturnsFalse()
		{
			var stateA = new StateA();
			var stateB = new StateB();
			var stateC = new StateC();

			var transition = new FSMTransition<Type>(
				typeof(BtoCEvent),
				typeof(StateB),
				typeof(StateC));

			var machine = builder
				.AddState(typeof(StateA), stateA)
				.AddState(typeof(StateB), stateB)
				.AddState(typeof(StateC), stateC)
				.AddTransition(transition)
				.SetInitialState(typeof(StateA))
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					typeof(BtoCEvent),
					AsyncTestHelpers.CreateContext()));

			Assert.IsFalse(result);
			Assert.AreSame(stateA, machine.CurrentState);
		}

		// Dummy event types for type-keyed transitions
		public class AtoBEvent { }
		public class BtoCEvent { }
	}
}
