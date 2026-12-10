using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Async;
using HereticalSolutions.Delegates.Async.Factories;
using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Attachment atomicity: subscribing a lifecycle-managed subscription
	/// whose attachment throws must leave the publisher's subscription set
	/// exactly as it was — the subscription is never stored, and no stored
	/// subscription is left inactive. Covers every publisher arity and every
	/// publisher family in the module.
	/// </summary>
	public class AttachmentAtomicityTests
	{
		private PublisherFactory publisherFactory;

		private AsyncPublisherFactory asyncPublisherFactory;

		private ConcurrentPublisherFactory concurrentPublisherFactory;

		private AsyncExecutionContext asyncContext;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			publisherFactory = new PublisherFactory(
				poolFactory,
				bagFactory,
				null);

			asyncPublisherFactory = new AsyncPublisherFactory(
				poolFactory,
				bagFactory,
				null);

			concurrentPublisherFactory = new ConcurrentPublisherFactory(
				poolFactory,
				bagFactory,
				null);

			asyncContext = new AsyncExecutionContext();
		}

		#region Arity 0

		[Test]
		public void Pinger_AttachmentIsAtomic()
		{
			AssertAtomicNoArgs(
				publisherFactory.BuildPinger());
		}

		[Test]
		public void ConcurrentPinger_AttachmentIsAtomic()
		{
			AssertAtomicNoArgs(
				concurrentPublisherFactory.BuildPinger());
		}

		[Test]
		public void AsyncPinger_AttachmentIsAtomic()
		{
			AssertAtomicAsyncNoArgs(
				asyncPublisherFactory.BuildAsyncPinger());
		}

		#endregion

		#region Arity 1

		[Test]
		public void BroadcasterSingleArg_AttachmentIsAtomic()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			AssertAtomicSingleArg(
				broadcaster,
				() => broadcaster.Publish(1));
		}

		[Test]
		public void ConcurrentBroadcasterSingleArg_AttachmentIsAtomic()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterSingleArg<int>();

			AssertAtomicSingleArg(
				broadcaster,
				() => broadcaster.Publish(1));
		}

		[Test]
		public void AsyncBroadcasterSingleArg_AttachmentIsAtomic()
		{
			var broadcaster = asyncPublisherFactory.BuildAsyncBroadcasterSingleArg<int>();

			AssertAtomicAsyncSingleArg(
				broadcaster,
				() => broadcaster.PublishAsync(1, asyncContext));
		}

		[Test]
		public void BroadcasterSingleArg_ForeignNonLifecycleSubscription_Unchanged()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			var foreign = new ForeignSubscriptionSingleArg<int>();

			Assert.IsTrue(broadcaster.Subscribe(foreign));
			Assert.AreEqual(1, broadcaster.SubscriptionCount);
			Assert.IsTrue(Contains(broadcaster.AllSubscriptions, foreign));

			Assert.IsTrue(broadcaster.Unsubscribe(foreign));
			Assert.AreEqual(0, broadcaster.SubscriptionCount);
		}

		[Test]
		public void Pinger_ForeignNonLifecycleSubscription_Unchanged()
		{
			var pinger = publisherFactory.BuildPinger();

			var foreign = new ForeignSubscriptionNoArgs();

			Assert.IsTrue(pinger.Subscribe(foreign));
			Assert.AreEqual(1, pinger.SubscriptionCount);

			Assert.IsTrue(pinger.Unsubscribe(foreign));
			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		#endregion

		#region Arity 2

		[Test]
		public void BroadcasterTwoArgs_AttachmentIsAtomic()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, string>();

			AssertAtomicTwoArgs(
				broadcaster,
				() => broadcaster.Publish(1, "a"));
		}

		[Test]
		public void ConcurrentBroadcasterTwoArgs_AttachmentIsAtomic()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterTwoArgs<int, string>();

			AssertAtomicTwoArgs(
				broadcaster,
				() => broadcaster.Publish(1, "a"));
		}

		[Test]
		public void AsyncBroadcasterTwoArgs_AttachmentIsAtomic()
		{
			var broadcaster = asyncPublisherFactory.BuildAsyncBroadcasterTwoArgs<int, string>();

			AssertAtomicAsyncTwoArgs(
				broadcaster,
				() => broadcaster.PublishAsync(1, "a", asyncContext));
		}

		#endregion

		#region Arity 3

		[Test]
		public void BroadcasterThreeArgs_AttachmentIsAtomic()
		{
			var broadcaster = publisherFactory.BuildBroadcasterThreeArgs<int, string, float>();

			AssertAtomicThreeArgs(
				broadcaster,
				() => broadcaster.Publish(1, "a", 1.5f));
		}

		[Test]
		public void ConcurrentBroadcasterThreeArgs_AttachmentIsAtomic()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterThreeArgs<int, string, float>();

			AssertAtomicThreeArgs(
				broadcaster,
				() => broadcaster.Publish(1, "a", 1.5f));
		}

		[Test]
		public void AsyncBroadcasterThreeArgs_AttachmentIsAtomic()
		{
			var broadcaster = asyncPublisherFactory.BuildAsyncBroadcasterThreeArgs<int, string, float>();

			AssertAtomicAsyncThreeArgs(
				broadcaster,
				() => broadcaster.PublishAsync(1, "a", 1.5f, asyncContext));
		}

		#endregion

		#region Per-arity assertions

		private static void AssertAtomicNoArgs(
			IPinger publisher)
		{
			var before = new ThrowingSubscriptionNoArgs(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingSubscriptionNoArgs(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var before2 = new ThrowingSubscriptionNoArgs(ThrowingAttachMode.ThrowsBeforeActive);
			AssertThrows(() => publisher.Subscribe(before2));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, before2);
			Assert.IsTrue(Contains(publisher.AllSubscriptions, existing));

			var after = new ThrowingSubscriptionNoArgs(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publisher.Publish();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			var ok = new ThrowingSubscriptionNoArgs(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(ok));
			Assert.IsTrue(ok.Active);
			Assert.AreEqual(2, publisher.SubscriptionCount);

			publisher.Publish();
			Assert.AreEqual(1, ok.InvocationCount);
			Assert.AreEqual(2, existing.InvocationCount);

			Assert.IsFalse(publisher.Subscribe(ok), "duplicate active subscription must be rejected");
			Assert.AreEqual(2, publisher.SubscriptionCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicSingleArg(
			ISubscribableSingleArg<int> publisher,
			Action publish)
		{
			var before = new ThrowingSubscriptionSingleArg<int>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingSubscriptionSingleArg<int>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var before2 = new ThrowingSubscriptionSingleArg<int>(ThrowingAttachMode.ThrowsBeforeActive);
			AssertThrows(() => publisher.Subscribe(before2));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, before2);
			Assert.IsTrue(Contains(publisher.AllSubscriptions, existing));

			var after = new ThrowingSubscriptionSingleArg<int>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			var ok = new ThrowingSubscriptionSingleArg<int>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(ok));
			Assert.IsTrue(ok.Active);
			Assert.AreEqual(2, publisher.SubscriptionCount);

			publish();
			Assert.AreEqual(1, ok.InvocationCount);
			Assert.AreEqual(2, existing.InvocationCount);

			Assert.IsFalse(publisher.Subscribe(ok), "duplicate active subscription must be rejected");
			Assert.AreEqual(2, publisher.SubscriptionCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicTwoArgs(
			ISubscribableTwoArgs<int, string> publisher,
			Action publish)
		{
			var before = new ThrowingSubscriptionTwoArgs<int, string>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingSubscriptionTwoArgs<int, string>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingSubscriptionTwoArgs<int, string>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicThreeArgs(
			ISubscribableThreeArgs<int, string, float> publisher,
			Action publish)
		{
			var before = new ThrowingSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicAsyncNoArgs(
			IAsyncPinger publisher)
		{
			var before = new ThrowingAsyncSubscriptionNoArgs(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingAsyncSubscriptionNoArgs(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingAsyncSubscriptionNoArgs(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publisher.PublishAsync(new AsyncExecutionContext()).GetAwaiter().GetResult();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicAsyncSingleArg(
			IAsyncSubscribableSingleArg<int> publisher,
			Func<Task> publish)
		{
			var before = new ThrowingAsyncSubscriptionSingleArg<int>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingAsyncSubscriptionSingleArg<int>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingAsyncSubscriptionSingleArg<int>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish().GetAwaiter().GetResult();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicAsyncTwoArgs(
			IAsyncSubscribableTwoArgs<int, string> publisher,
			Func<Task> publish)
		{
			var before = new ThrowingAsyncSubscriptionTwoArgs<int, string>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingAsyncSubscriptionTwoArgs<int, string>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingAsyncSubscriptionTwoArgs<int, string>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish().GetAwaiter().GetResult();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		private static void AssertAtomicAsyncThreeArgs(
			IAsyncSubscribableThreeArgs<int, string, float> publisher,
			Func<Task> publish)
		{
			var before = new ThrowingAsyncSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.ThrowsBeforeActive);

			AssertThrows(() => publisher.Subscribe(before));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 0, before);

			var existing = new ThrowingAsyncSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.Succeeds);
			Assert.IsTrue(publisher.Subscribe(existing));

			var after = new ThrowingAsyncSubscriptionThreeArgs<int, string, float>(ThrowingAttachMode.ThrowsAfterActive);
			AssertThrows(() => publisher.Subscribe(after));
			AssertStoredSet(publisher, publisher.AllSubscriptions, 1, after);

			publish().GetAwaiter().GetResult();
			Assert.AreEqual(0, after.InvocationCount, "a subscriber whose attach failed must never be invoked");
			Assert.AreEqual(1, existing.InvocationCount);

			AssertDrained(publisher, () => publisher.AllSubscriptions);
		}

		#endregion

		#region Shared assertion helpers

		private static void AssertThrows(Action action)
		{
			Assert.Throws<InvalidOperationException>(() => { action(); });
		}

		private static void AssertStoredSet(
			ISubscribable publisher,
			IEnumerable<ISubscription> allSubscriptions,
			int expectedCount,
			ISubscription mustBeAbsent)
		{
			Assert.AreEqual(
				expectedCount,
				publisher.SubscriptionCount,
				"a failed attach must not change the publisher's stored set");

			Assert.IsFalse(
				Contains(allSubscriptions, mustBeAbsent),
				"a subscription whose attachment failed must not be stored");

			Assert.IsFalse(
				HasStoredInactive(allSubscriptions),
				"no stored subscription may be left inactive");
		}

		private static void AssertDrained(
			ISubscribable publisher,
			Func<IEnumerable<ISubscription>> allSubscriptions)
		{
			publisher.UnsubscribeAll();

			Assert.AreEqual(0, publisher.SubscriptionCount);
			Assert.IsFalse(HasStoredInactive(allSubscriptions()));
		}

		private static bool Contains(
			IEnumerable<ISubscription> subscriptions,
			ISubscription expected)
		{
			foreach (var subscription in subscriptions)
			{
				if (ReferenceEquals(subscription, expected))
				{
					return true;
				}
			}

			return false;
		}

		private static bool HasStoredInactive(
			IEnumerable<ISubscription> subscriptions)
		{
			foreach (var subscription in subscriptions)
			{
				if (subscription is ISubscriptionLifecycle
					&& !subscription.Active)
				{
					return true;
				}
			}

			return false;
		}

		#endregion
	}

	internal enum ThrowingAttachMode
	{
		Succeeds,
		ThrowsBeforeActive,
		ThrowsAfterActive
	}

	internal sealed class ThrowingSubscriptionNoArgs
		: ISubscriptionNoArgs,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingSubscriptionNoArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(ISubscribableNoArgs publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((ISubscribableNoArgs)publisher).Unsubscribe(this);

		public void Invoke() => InvocationCount++;

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingSubscriptionSingleArg<T1>
		: ISubscriptionSingleArg<T1>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingSubscriptionSingleArg(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(ISubscribableSingleArg<T1> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((ISubscribableSingleArg<T1>)publisher).Unsubscribe(this);

		public void Invoke(T1 arg) => InvocationCount++;

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingSubscriptionTwoArgs<T1, T2>
		: ISubscriptionTwoArgs<T1, T2>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingSubscriptionTwoArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(ISubscribableTwoArgs<T1, T2> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((ISubscribableTwoArgs<T1, T2>)publisher).Unsubscribe(this);

		public void Invoke(T1 arg1, T2 arg2) => InvocationCount++;

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingSubscriptionThreeArgs<T1, T2, T3>
		: ISubscriptionThreeArgs<T1, T2, T3>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingSubscriptionThreeArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(ISubscribableThreeArgs<T1, T2, T3> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((ISubscribableThreeArgs<T1, T2, T3>)publisher).Unsubscribe(this);

		public void Invoke(T1 arg1, T2 arg2, T3 arg3) => InvocationCount++;

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingAsyncSubscriptionNoArgs
		: IAsyncSubscriptionNoArgs,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingAsyncSubscriptionNoArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(IAsyncSubscribableNoArgs publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((IAsyncSubscribableNoArgs)publisher).Unsubscribe(this);

		public Task InvokeAsync(AsyncExecutionContext asyncContext)
		{
			InvocationCount++;

			return Task.CompletedTask;
		}

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingAsyncSubscriptionSingleArg<T1>
		: IAsyncSubscriptionSingleArg<T1>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingAsyncSubscriptionSingleArg(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(IAsyncSubscribableSingleArg<T1> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((IAsyncSubscribableSingleArg<T1>)publisher).Unsubscribe(this);

		public Task InvokeAsync(T1 arg, AsyncExecutionContext asyncContext)
		{
			InvocationCount++;

			return Task.CompletedTask;
		}

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingAsyncSubscriptionTwoArgs<T1, T2>
		: IAsyncSubscriptionTwoArgs<T1, T2>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingAsyncSubscriptionTwoArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(IAsyncSubscribableTwoArgs<T1, T2> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((IAsyncSubscribableTwoArgs<T1, T2>)publisher).Unsubscribe(this);

		public Task InvokeAsync(T1 arg1, T2 arg2, AsyncExecutionContext asyncContext)
		{
			InvocationCount++;

			return Task.CompletedTask;
		}

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ThrowingAsyncSubscriptionThreeArgs<T1, T2, T3>
		: IAsyncSubscriptionThreeArgs<T1, T2, T3>,
		  ISubscriptionLifecycle
	{
		private readonly ThrowingAttachMode mode;

		private ISubscribable publisher;

		public ThrowingAsyncSubscriptionThreeArgs(ThrowingAttachMode mode)
		{
			this.mode = mode;
		}

		public int InvocationCount { get; private set; }

		public bool Active { get; private set; }

		public bool Subscribe(IAsyncSubscribableThreeArgs<T1, T2, T3> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() =>
			Active && ((IAsyncSubscribableThreeArgs<T1, T2, T3>)publisher).Unsubscribe(this);

		public Task InvokeAsync(T1 arg1, T2 arg2, T3 arg3, AsyncExecutionContext asyncContext)
		{
			InvocationCount++;

			return Task.CompletedTask;
		}

		public void Cleanup() { }

		public void Dispose() { }

		bool ISubscriptionLifecycle.ValidateAttachment(ISubscribable publisher) =>
			!Active && this.publisher == null;

		void ISubscriptionLifecycle.Attach(ISubscribable publisher)
		{
			if (mode == ThrowingAttachMode.ThrowsBeforeActive)
			{
				throw new InvalidOperationException("attach failure");
			}

			this.publisher = publisher;

			Active = true;

			if (mode == ThrowingAttachMode.ThrowsAfterActive)
			{
				throw new InvalidOperationException("attach failure");
			}
		}

		bool ISubscriptionLifecycle.ValidateDetachment(ISubscribable publisher) =>
			Active && ReferenceEquals(this.publisher, publisher);

		void ISubscriptionLifecycle.Detach()
		{
			this.publisher = null;

			Active = false;
		}
	}

	internal sealed class ForeignSubscriptionNoArgs
		: ISubscriptionNoArgs
	{
		public bool Active => false;

		public bool Subscribe(ISubscribableNoArgs publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() => false;

		public void Invoke() { }

		public void Cleanup() { }

		public void Dispose() { }
	}

	internal sealed class ForeignSubscriptionSingleArg<T1>
		: ISubscriptionSingleArg<T1>
	{
		public bool Active => false;

		public bool Subscribe(ISubscribableSingleArg<T1> publisher) => publisher.Subscribe(this);

		public bool Unsubscribe() => false;

		public void Invoke(T1 arg) { }

		public void Cleanup() { }

		public void Dispose() { }
	}
}
