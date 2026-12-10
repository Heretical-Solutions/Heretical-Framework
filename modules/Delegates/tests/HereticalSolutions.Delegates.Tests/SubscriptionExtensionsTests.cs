using System;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Tests for <see cref="SubscriptionExtensions"/>: attaching handlers to publishers
	/// through the erased <see cref="ISubscribable"/> handle. The publisher side uses real
	/// broadcasters obtained from the factory, never fakes.
	/// </summary>
	public class SubscriptionExtensionsTests
	{
		private const int SUBSCRIBER_COUNT = 8;

		private const int WARMUP_ITERATIONS = 100;

		private const int MEASURED_ITERATIONS = 1000;

		private PublisherFactory publisherFactory;

		private static int staticInvocationCounter;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			publisherFactory = new PublisherFactory(
				poolFactory,
				bagFactory,
				null);

			staticInvocationCounter = 0;
		}

		#region Attachment + publication

		[Test]
		public void SubscribeSingleArg_AttachesAndReturnsActiveSubscription()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			ISubscription subscription = ((ISubscribable)broadcaster).Subscribe<int>(
				value => { });

			Assert.IsNotNull(subscription);
			Assert.IsTrue(subscription.Active);
			Assert.AreEqual(1, broadcaster.SubscriptionCount);
		}

		[Test]
		public void SubscribeSingleArg_PublishesToHandler()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int received = 0;

			((ISubscribable)broadcaster).Subscribe<int>(
				value => received = value);

			broadcaster.Publish(42);

			Assert.AreEqual(42, received);
		}

		[Test]
		public void SubscribeTwoArgs_AttachesAndReturnsActiveSubscription()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, string>();

			ISubscription subscription = ((ISubscribable)broadcaster).Subscribe<int, string>(
				(a, b) => { });

			Assert.IsTrue(subscription.Active);
			Assert.AreEqual(1, broadcaster.SubscriptionCount);
		}

		[Test]
		public void SubscribeTwoArgs_PublishesToHandlerInOrder()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, string>();

			int receivedNumber = 0;

			string receivedText = null;

			((ISubscribable)broadcaster).Subscribe<int, string>(
				(a, b) =>
				{
					receivedNumber = a;

					receivedText = b;
				});

			broadcaster.Publish(7, "seven");

			Assert.AreEqual(7, receivedNumber);
			Assert.AreEqual("seven", receivedText);
		}

		#endregion

		#region Detachment

		[Test]
		public void Unsubscribe_DetachesAndStopsInvocation()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int count = 0;

			ISubscription subscription = ((ISubscribable)broadcaster).Subscribe<int>(
				value => count++);

			broadcaster.Publish(1);

			Assert.AreEqual(1, count);
			Assert.IsTrue(subscription.Unsubscribe());
			Assert.IsFalse(subscription.Active);

			broadcaster.Publish(1);

			Assert.AreEqual(1, count);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);
		}

		[Test]
		public void PublisherUnsubscribeAll_DetachesAndStopsInvocation()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int count = 0;

			ISubscription subscription = ((ISubscribable)broadcaster).Subscribe<int>(
				value => count++);

			broadcaster.UnsubscribeAll();

			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);

			broadcaster.Publish(1);

			Assert.AreEqual(0, count);
		}

		[Test]
		public void MultipleSubscribers_UnsubscribeOne_LeavesOthers()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int first = 0;

			int second = 0;

			ISubscription firstSubscription = ((ISubscribable)broadcaster).Subscribe<int>(
				value => first++);

			((ISubscribable)broadcaster).Subscribe<int>(
				value => second++);

			firstSubscription.Unsubscribe();

			broadcaster.Publish(1);

			Assert.AreEqual(0, first);
			Assert.AreEqual(1, second);
			Assert.AreEqual(1, broadcaster.SubscriptionCount);
		}

		#endregion

		#region Failure semantics

		[Test]
		public void SubscribeSingleArg_TypeMismatch_Throws()
		{
			var stringBroadcaster = publisherFactory.BuildBroadcasterSingleArg<string>();

			var exception = Assert.Throws<InvalidOperationException>(
				() => ((ISubscribable)stringBroadcaster).Subscribe<int>(value => { }));

			StringAssert.Contains("ISubscribableSingleArg", exception.Message);
		}

		[Test]
		public void SubscribeTwoArgs_ArityMismatch_Throws()
		{
			var singleArgBroadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			var exception = Assert.Throws<InvalidOperationException>(
				() => ((ISubscribable)singleArgBroadcaster).Subscribe<int, int>((a, b) => { }));

			StringAssert.Contains("ISubscribableTwoArgs", exception.Message);
		}

		[Test]
		public void Subscribe_NullPublisher_Throws()
		{
			ISubscribable publisher = null;

			var exception = Assert.Throws<ArgumentNullException>(
				() => publisher.Subscribe<int>(value => { }));

			Assert.AreEqual("publisher", exception.ParamName);
		}

		[Test]
		public void Subscribe_NullHandler_Throws()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			var exception = Assert.Throws<ArgumentNullException>(
				() => ((ISubscribable)broadcaster).Subscribe<int>((Action<int>)null));

			Assert.AreEqual("handler", exception.ParamName);
		}

		[Test]
		public void NullLogger_LifecycleFailurePaths_DoNotThrow()
		{
			// The extension builds subscriptions with a null logger. Driving the
			// SubscriptionBase failure paths (ValidateAttachment /
			// ValidateDetachment) must not null-reference: the LoggingExtensions
			// LogError overloads are null-conditional.

			var broadcasterA = publisherFactory.BuildBroadcasterSingleArg<int>();

			var broadcasterB = publisherFactory.BuildBroadcasterSingleArg<int>();

			ISubscription subscription = ((ISubscribable)broadcasterA).Subscribe<int>(
				value => { });

			// ValidateAttachment failure: re-attach an already-active subscription.
			bool reattached = broadcasterA.Subscribe(
				(ISubscriptionSingleArg<int>)subscription);

			Assert.IsFalse(reattached);

			// ValidateDetachment failure: detach from a different publisher.
			bool foreignDetached = broadcasterB.Unsubscribe(
				(ISubscriptionSingleArg<int>)subscription);

			Assert.IsFalse(foreignDetached);

			// Still attached to A and functional.
			Assert.IsTrue(subscription.Active);
		}

		[Test]
		public void Publish_UnsubscribeDuringPublish_TakesEffectNextPublish()
		{
			// Snapshot semantics: publishing copies the invocation list, so an
			// unsubscribe performed inside a handler does not affect the current
			// publish and takes effect on the next one.

			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int count = 0;

			ISubscription subscription = null;

			subscription = ((ISubscribable)broadcaster).Subscribe<int>(
				value =>
				{
					count++;

					subscription.Unsubscribe();
				});

			broadcaster.Publish(1);

			Assert.AreEqual(1, count);

			broadcaster.Publish(1);

			Assert.AreEqual(1, count);
		}

		#endregion

		#region No-allocation publish loops (via the extension-created subscriptions)

		private static void StaticHandlerSingleArg(
			int value)
		{
			staticInvocationCounter += value;
		}

		private static void StaticHandlerTwoArgs(
			int valueA,
			int valueB)
		{
			staticInvocationCounter += valueA + valueB;
		}

		[Test]
		public void SingleArgPublishLoop_ZeroAllocations()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				((ISubscribable)broadcaster).Subscribe<int>(
					StaticHandlerSingleArg);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				broadcaster.Publish(1);
			}

			long allocated = MeasureAllocatedBytes(
				() => broadcaster.Publish(1));

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop via the extension (arity 1, int argument, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes — value-type arguments must not be boxed");
		}

		[Test]
		public void TwoArgsPublishLoop_ZeroAllocations()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, int>();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				((ISubscribable)broadcaster).Subscribe<int, int>(
					StaticHandlerTwoArgs);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				broadcaster.Publish(1, 2);
			}

			long allocated = MeasureAllocatedBytes(
				() => broadcaster.Publish(1, 2));

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop via the extension (arity 2, int arguments, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes — value-type arguments must not be boxed");
		}

		private static long MeasureAllocatedBytes(
			Action measuredRegion)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				measuredRegion();
			}

			return GC.GetAllocatedBytesForCurrentThread() - before;
		}

		#endregion
	}
}
