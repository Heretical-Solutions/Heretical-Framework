using System;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	public class TestAudioEvent
	{
		public float Value;
	}

	public class OtherTestAudioEvent
	{
	}

	/// <summary>Behavioral tests for the decoupled audio event hub.</summary>
	[TestFixture]
	public class AudioEventHubTests
	{
		[Test]
		public void SubscribePublish_DeliversEventInstance()
		{
			var hub = new AudioEventHub();
			TestAudioEvent received = null;
			Action<TestAudioEvent> handler = e => received = e;
			hub.Subscribe(handler);

			var evt = new TestAudioEvent { Value = 0.5f };
			hub.Publish(evt);

			Assert.That(ReferenceEquals(received, evt), Is.True);
			hub.Dispose();
		}

		[Test]
		public void Publish_DeliversToAllHandlersOfTheType()
		{
			var hub = new AudioEventHub();
			int first = 0;
			int second = 0;
			hub.Subscribe<TestAudioEvent>(e => first++);
			hub.Subscribe<TestAudioEvent>(e => second++);

			hub.Publish(new TestAudioEvent());

			Assert.That(first, Is.EqualTo(1));
			Assert.That(second, Is.EqualTo(1));
			hub.Dispose();
		}

		[Test]
		public void Publish_DoesNotCrossEventTypes()
		{
			var hub = new AudioEventHub();
			int count = 0;
			hub.Subscribe<TestAudioEvent>(e => count++);

			hub.Publish(new OtherTestAudioEvent());

			Assert.That(count, Is.EqualTo(0));
			hub.Dispose();
		}

		[Test]
		public void Publish_IsolatesHandlerExceptions()
		{
			var hub = new AudioEventHub();
			int reached = 0;
			hub.Subscribe<TestAudioEvent>(e => throw new InvalidOperationException("handler failed"));
			hub.Subscribe<TestAudioEvent>(e => reached++);

			Assert.That(() => hub.Publish(new TestAudioEvent()), Throws.Nothing);
			Assert.That(reached, Is.EqualTo(1), "later handlers must still run after a throwing handler");
			hub.Dispose();
		}

		[Test]
		public void Unsubscribe_RemovesTheHandler()
		{
			var hub = new AudioEventHub();
			int count = 0;
			Action<TestAudioEvent> handler = e => count++;
			hub.Subscribe(handler);
			hub.Unsubscribe(handler);

			hub.Publish(new TestAudioEvent());

			Assert.That(count, Is.EqualTo(0));
			hub.Dispose();
		}

		[Test]
		public void SubscriptionToken_UnsubscribesOnDispose()
		{
			var hub = new AudioEventHub();
			int count = 0;
			IDisposable token = hub.Subscribe<TestAudioEvent>(e => count++);

			hub.Publish(new TestAudioEvent());
			token.Dispose();
			hub.Publish(new TestAudioEvent());

			Assert.That(count, Is.EqualTo(1));
			hub.Dispose();
		}

		[Test]
		public void Dispose_ClearsAllSubscriptions()
		{
			var hub = new AudioEventHub();
			int count = 0;
			hub.Subscribe<TestAudioEvent>(e => count++);

			hub.Dispose();
			hub.Publish(new TestAudioEvent());

			Assert.That(count, Is.EqualTo(0));
		}

		[Test]
		public void Publish_WithoutSubscribersIsNoOp()
		{
			var hub = new AudioEventHub();
			Assert.That(() => hub.Publish(new TestAudioEvent()), Throws.Nothing);
			hub.Dispose();
		}
	}
}