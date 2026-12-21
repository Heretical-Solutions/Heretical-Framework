using System;

using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class LiteNetLibTransportAdapterTests
	{
		[Test]
		public void InitialState_NotRunningWithNoConnections()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.IsFalse(adapter.IsRunning);
			Assert.AreEqual(0, adapter.Connections.Count);
		}

		[Test]
		public void Stop_WhenNotRunning_IsANoOp()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.DoesNotThrow(adapter.Stop);

			Assert.IsFalse(adapter.IsRunning);
		}

		[Test]
		public void Poll_WhenNotRunning_IsANoOp()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.DoesNotThrow(adapter.Poll);
		}

		[Test]
		public void Send_WhenNotRunning_DoesNotThrow()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.DoesNotThrow(() =>
				adapter.Send(1, new byte[] { 1, 2, 3 }, EDeliveryIntent.ReliableOrdered));
		}

		[Test]
		public void Broadcast_WhenNotRunning_DoesNotThrow()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.DoesNotThrow(() =>
				adapter.Broadcast(new byte[] { 1, 2, 3 }, EDeliveryIntent.Unreliable));
		}

		[Test]
		public void TryDequeueEvent_EmptyQueue_ReturnsFalse()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.That(adapter.TryDequeueEvent(out ITransportEvent transportEvent), Is.False);
			Assert.IsNull(transportEvent);
		}

		[Test]
		public void Dispose_WhenNotRunning_IsANoOp()
		{
			var adapter = new LiteNetLibTransportAdapter();

			Assert.DoesNotThrow(adapter.Dispose);

			Assert.IsFalse(adapter.IsRunning);
		}
	}
}