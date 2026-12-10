using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Async;
using HereticalSolutions.Delegates.Async.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Tests for the <c>Delegates.Async</c> module: sequential awaited
	/// invocation in subscription order, argument and async-context
	/// passthrough, snapshot mutation semantics, exception safety, and
	/// pooled subscription recycling.
	/// </summary>
	public class AsyncTests
	{
		private AsyncPublisherFactory asyncPublisherFactory;

		private AsyncSubscriptionFactory asyncSubscriptionFactory;

		private PooledAsyncSubscriptionFactory pooledAsyncSubscriptionFactory;

		private AsyncExecutionContext asyncContext;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			asyncPublisherFactory = new AsyncPublisherFactory(
				poolFactory,
				bagFactory,
				null);

			asyncSubscriptionFactory = new AsyncSubscriptionFactory(null);

			pooledAsyncSubscriptionFactory = new PooledAsyncSubscriptionFactory(
				poolFactory,
				null);

			asyncContext = new AsyncExecutionContext();
		}

		[Test]
		public async Task AsyncPinger_PublishAsync_AwaitsHandlersSequentiallyInOrder()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			var invocationOrder = new List<int>();

			var subscriptionA = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				async ctx =>
				{
					await Task.Yield();

					invocationOrder.Add(1);
				});

			var subscriptionB = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				async ctx =>
				{
					await Task.Yield();

					invocationOrder.Add(2);
				});

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(new[] { 1, 2 }, invocationOrder.ToArray());
		}

		[Test]
		public async Task AsyncBroadcasterSingleArg_ArgumentAndContextPassedThrough()
		{
			var broadcaster = asyncPublisherFactory.BuildAsyncBroadcasterSingleArg<int>();

			int received = 0;
			AsyncExecutionContext receivedContext = null;

			var subscription = asyncSubscriptionFactory.BuildAsyncSubscriptionSingleArg<int>(
				(value, ctx) =>
				{
					received = value;

					receivedContext = ctx;

					return Task.CompletedTask;
				});

			subscription.Subscribe(broadcaster);

			await broadcaster.PublishAsync(42, asyncContext);

			Assert.AreEqual(42, received);
			Assert.AreSame(asyncContext, receivedContext);
		}

		[Test]
		public async Task AsyncBroadcasterTwoArgsAndThreeArgs_ArgumentsPassedThrough()
		{
			var broadcasterTwo = asyncPublisherFactory.BuildAsyncBroadcasterTwoArgs<int, string>();

			int receivedA = 0;
			string receivedB = null;

			var subscriptionTwo = asyncSubscriptionFactory.BuildAsyncSubscriptionTwoArgs<int, string>(
				(a, b, ctx) =>
				{
					receivedA = a;
					receivedB = b;

					return Task.CompletedTask;
				});

			subscriptionTwo.Subscribe(broadcasterTwo);

			await broadcasterTwo.PublishAsync(7, "seven", asyncContext);

			Assert.AreEqual(7, receivedA);
			Assert.AreEqual("seven", receivedB);

			var broadcasterThree = asyncPublisherFactory.BuildAsyncBroadcasterThreeArgs<int, int, int>();

			int sum = 0;

			var subscriptionThree = asyncSubscriptionFactory.BuildAsyncSubscriptionThreeArgs<int, int, int>(
				(a, b, c, ctx) =>
				{
					sum = a + b + c;

					return Task.CompletedTask;
				});

			subscriptionThree.Subscribe(broadcasterThree);

			await broadcasterThree.PublishAsync(1, 2, 3, asyncContext);

			Assert.AreEqual(6, sum);
		}

		[Test]
		public async Task AsyncPinger_PublishWithZeroSubscribers_Completes()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		[Test]
		public async Task AsyncPinger_UnsubscribedHandler_Skipped()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			int invocations = 0;

			var subscription = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocations++;

					return Task.CompletedTask;
				});

			subscription.Subscribe(pinger);
			subscription.Unsubscribe();

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(0, invocations);
		}

		[Test]
		public async Task AsyncPinger_HandlerUnsubscribesLaterHandler_LatterSkipped()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			int invocationsA = 0;
			int invocationsB = 0;

			IAsyncSubscriptionNoArgs subscriptionB = null;

			var subscriptionA = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocationsA++;

					subscriptionB.Unsubscribe();

					return Task.CompletedTask;
				});

			subscriptionB = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocationsB++;

					return Task.CompletedTask;
				});

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(0, invocationsB);
		}

		[Test]
		public async Task AsyncPinger_HandlerThrows_ExceptionPropagatesAndContextRecycled()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			int invocations = 0;

			var throwingSubscription = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx => throw new InvalidOperationException("handler failure"));

			var healthySubscription = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocations++;

					return Task.CompletedTask;
				});

			throwingSubscription.Subscribe(pinger);
			healthySubscription.Subscribe(pinger);

			Assert.ThrowsAsync<InvalidOperationException>(
				async () => await pinger.PublishAsync(asyncContext));

			// The handler after the throwing one was not invoked.
			Assert.AreEqual(0, invocations);

			throwingSubscription.Unsubscribe();

			// The snapshot context was returned to the pool: subsequent
			// publishes keep working.
			for (int i = 0; i < 5; i++)
			{
				await pinger.PublishAsync(asyncContext);
			}

			Assert.AreEqual(5, invocations);
		}

		[Test]
		public async Task PooledAsyncSubscription_RecycledOnDispose_OldHandlerNeverFires()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			int invocationsA = 0;
			int invocationsB = 0;

			var subscriptionA = pooledAsyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocationsA++;

					return Task.CompletedTask;
				});

			subscriptionA.Subscribe(pinger);

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(1, invocationsA);

			subscriptionA.Dispose();

			Assert.AreEqual(0, pinger.SubscriptionCount);

			var subscriptionB = pooledAsyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocationsB++;

					return Task.CompletedTask;
				});

			Assert.AreSame(subscriptionA, subscriptionB);

			subscriptionB.Subscribe(pinger);

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(1, invocationsB);
		}

		[Test]
		public async Task AsyncPinger_UnsubscribeAll_DeactivatesAll()
		{
			var pinger = asyncPublisherFactory.BuildAsyncPinger();

			int invocations = 0;

			var subscriptionA = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocations++;

					return Task.CompletedTask;
				});

			var subscriptionB = asyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
				ctx =>
				{
					invocations++;

					return Task.CompletedTask;
				});

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			pinger.UnsubscribeAll();

			Assert.IsFalse(subscriptionA.Active);
			Assert.IsFalse(subscriptionB.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);

			await pinger.PublishAsync(asyncContext);

			Assert.AreEqual(0, invocations);
		}
	}
}
