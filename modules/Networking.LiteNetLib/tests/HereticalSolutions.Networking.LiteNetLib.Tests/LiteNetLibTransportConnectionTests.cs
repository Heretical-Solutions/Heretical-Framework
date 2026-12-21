using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class LiteNetLibTransportConnectionTests
	{
		[Test]
		public void NullPeer_RemoteEndPointIsUnknown()
		{
			var connection = new LiteNetLibTransportConnection(7, null);

			Assert.AreEqual("unknown", connection.RemoteEndPoint);
		}

		[Test]
		public void NullPeer_LatencyIsZeroAndNetPeerIsNull()
		{
			var connection = new LiteNetLibTransportConnection(7, null);

			Assert.AreEqual(0, connection.Latency);
			Assert.IsNull(connection.NetPeer);
		}

		[Test]
		public void Constructor_PreservesTheConnectionId()
		{
			var connection = new LiteNetLibTransportConnection(42, null);

			Assert.AreEqual(42, connection.ConnectionId);
		}
	}
}