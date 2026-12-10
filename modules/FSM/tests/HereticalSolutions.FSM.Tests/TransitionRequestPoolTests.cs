using System;

using NUnit.Framework;

using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for the internal transition request pooling in
	/// <see cref="BaseStateMachine{TKey, TBaseState}"/>.
	/// </summary>
	[TestFixture]
	public class TransitionRequestPoolTests
	{
		private TestSubscribableFactory subscribableFactory;

		private StateMachineBuilder<string, TestState> builder;

		[SetUp]
		public void SetUp()
		{
			subscribableFactory = new TestSubscribableFactory();

			builder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);
		}

		[Test]
		public void Pop_ReturnsResetRequest()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			var request = machine.PopRequest();

			Assert.AreEqual(ETransitionState.UNINITIALISED, request.TransitionState);
			Assert.IsNull(request.Progress);
			Assert.IsNull(request.AsyncContext);
			Assert.IsNull(request.TransitionKey);
			Assert.IsNull(request.TargetStateKey);
			Assert.IsFalse(request.IsEventTransition);
		}

		[Test]
		public void Recycle_ThenPop_ReturnsSameInstance()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			var request1 = machine.PopRequest();

			machine.RecycleRequest(request1);

			var request2 = machine.PopRequest();

			Assert.AreSame(request1, request2);
		}

		[Test]
		public void Pop_AfterRecycle_AllPropertiesReset()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Pop and dirty a request
			var request = machine.PopRequest();
			request.TransitionState = ETransitionState.COMPLETED;
			request.IsEventTransition = true;
			request.TransitionKey = "SomeKey";
			request.TargetStateKey = "SomeTarget";
			request.AsyncContext = ctx;
			request.Progress = new Progress<STransitionProgress>(_ => { });

			machine.RecycleRequest(request);

			// Pop again — should be the same instance, fully reset
			var recycled = machine.PopRequest();

			Assert.AreSame(request, recycled);
			Assert.AreEqual(ETransitionState.UNINITIALISED, recycled.TransitionState);
			Assert.IsNull(recycled.Progress);
			Assert.IsNull(recycled.AsyncContext);
			Assert.IsNull(recycled.TransitionKey);
			Assert.IsNull(recycled.TargetStateKey);
			Assert.IsFalse(recycled.IsEventTransition);
		}

		[Test]
		public void Pop_WhenPoolEmpty_CreatesNewInstance()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			var request1 = machine.PopRequest();
			var request2 = machine.PopRequest();

			// Different instances since pool was empty for the second pop
			Assert.AreNotSame(request1, request2);
		}
	}
}
