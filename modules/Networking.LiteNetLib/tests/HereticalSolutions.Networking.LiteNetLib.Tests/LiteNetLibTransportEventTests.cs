using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class LiteNetLibTransportEventTests
	{
		[Test]
		public void SetConnected_SetsKindAndConnectionIdAndClearsTheRest()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetConnected(7);

			Assert.AreEqual(ETransportEventKind.Connected, transportEvent.Kind);
			Assert.AreEqual(7, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void SetDisconnected_SetsKindAndReasonAndClearsTheRest()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetDisconnected(3, "Timeout");

			Assert.AreEqual(ETransportEventKind.Disconnected, transportEvent.Kind);
			Assert.AreEqual(3, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.AreEqual("Timeout", transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void SetPacket_WrapsPayloadInReadOnlyMemory()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			byte[] payload = { 1, 2, 3, 4 };

			transportEvent.SetPacket(5, payload);

			Assert.AreEqual(ETransportEventKind.Packet, transportEvent.Kind);
			Assert.AreEqual(5, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.ToArray(), Is.EqualTo(payload));
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void SetLatencyUpdated_SetsLatencyAndClearsTheRest()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetLatencyUpdated(9, 42);

			Assert.AreEqual(ETransportEventKind.LatencyUpdated, transportEvent.Kind);
			Assert.AreEqual(9, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(42, transportEvent.Latency);
		}

		[Test]
		public void SetError_SetsKindAndConnectionIdAndClearsTheRest()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetError(-1);

			Assert.AreEqual(ETransportEventKind.Error, transportEvent.Kind);
			Assert.AreEqual(-1, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void Reset_RestoresThePooledDefaults()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetPacket(5, new byte[] { 1 });

			transportEvent.Reset();

			Assert.AreEqual(ETransportEventKind.Error, transportEvent.Kind);
			Assert.AreEqual(-1, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void KindTransitions_OverwriteEveryField()
		{
			var transportEvent = new LiteNetLibTransportEvent();

			transportEvent.SetPacket(5, new byte[] { 1, 2 });
			transportEvent.SetLatencyUpdated(5, 30);
			transportEvent.SetDisconnected(5, "RemoteRequested");

			Assert.AreEqual(ETransportEventKind.Disconnected, transportEvent.Kind);
			Assert.AreEqual(5, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.AreEqual("RemoteRequested", transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}
	}
}