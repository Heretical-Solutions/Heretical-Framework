using System;
using System.Linq;

using HereticalSolutions.Networking.ECS.Components.Serialization;
using HereticalSolutions.Networking.ECS.Discovery;
using HereticalSolutions.Networking.ECS.Handshake;
using HereticalSolutions.Networking.ECS.Modes;
using HereticalSolutions.Networking.ECS.Transport;

using NUnit.Framework;

namespace HereticalSolutions.Networking.ECS.Interfaces.Tests
{
	/// <summary>
	/// Pins the exact member sets, declaration order, and underlying types of
	/// the thirteen enums the Networking.ECS contracts package declares, so a
	/// renamed, reordered, revalued, or removed enum member fails here before
	/// any wire-format or consumer break.
	/// </summary>
	[TestFixture]
	public sealed class EnumContractTests
	{
		private static void AssertEnum(Type enumType, Type underlyingType, params string[] members)
		{
			Assert.That(Enum.GetUnderlyingType(enumType), Is.EqualTo(underlyingType), $"{enumType.Name} underlying type.");
			Assert.That(Enum.GetNames(enumType), Is.EqualTo(members), $"{enumType.Name} members and order.");
			for (int index = 0; index < members.Length; index++)
			{
				Assert.That(Convert.ToInt32(Enum.GetValues(enumType).GetValue(index)), Is.EqualTo(index), $"{enumType.Name}.{members[index]} value.");
			}
		}

		[Test]
		public void EDiffModePins()
		{
			AssertEnum(typeof(EDiffMode), typeof(byte), "None", "XorRle");
		}

		[Test]
		public void EProbeResultPins()
		{
			AssertEnum(typeof(EProbeResult), typeof(byte), "Reachable", "NotReachable", "Rejected", "InstanceMismatch");
		}

		[Test]
		public void EDiscoverySourcePins()
		{
			AssertEnum(typeof(EDiscoverySource), typeof(byte), "Direct", "LanBroadcast", "MasterServer");
		}

		[Test]
		public void AppDisconnectReasonPins()
		{
			AssertEnum(
				typeof(AppDisconnectReason),
				typeof(byte),
				"None",
				"ProtocolMismatch",
				"BadCredentials",
				"ServerFull",
				"Kicked",
				"BannedTemporarily",
				"BannedPermanently",
				"GameOver",
				"LobbyClosed",
				"InstanceMismatch",
				"LegacyClient");
		}

		[Test]
		public void EHandshakeOutcomePins()
		{
			AssertEnum(typeof(EHandshakeOutcome), typeof(byte), "Success", "Rejected", "Failed", "Cancelled");
		}

		[Test]
		public void ENetworkModePins()
		{
			AssertEnum(typeof(ENetworkMode), typeof(byte), "Local", "DedicatedServer", "DedicatedClient", "Hostable");
		}

		[Test]
		public void EChannelPins()
		{
			AssertEnum(
				typeof(EChannel),
				typeof(byte),
				"GameState",
				"StateAck",
				"Input",
				"Events",
				"GameStateHighFrequency",
				"LowFreqUnreliable",
				"Heartbeat",
				"Discovery",
				"UserBegin");
		}

		[Test]
		public void EcsEDeliveryIntentPins()
		{
			AssertEnum(
				typeof(EDeliveryIntent),
				typeof(byte),
				"ReliableOrdered",
				"ReliableSequenced",
				"Sequenced",
				"ReliableUnordered",
				"Unreliable");
		}

		[Test]
		public void EPeerStatusPins()
		{
			AssertEnum(typeof(EPeerStatus), typeof(byte), "Offline", "Starting", "Running", "Stopping");
		}

		[Test]
		public void EConnectionStatusPins()
		{
			AssertEnum(typeof(EConnectionStatus), typeof(byte), "Disconnected", "Connecting", "Connected", "Disconnecting");
		}

		[Test]
		public void EConnectResultPins()
		{
			AssertEnum(typeof(EConnectResult), typeof(byte), "Success", "Timeout", "Rejected", "Error");
		}

		[Test]
		public void DisconnectReasonPins()
		{
			AssertEnum(
				typeof(DisconnectReason),
				typeof(byte),
				"Unknown",
				"Timeout",
				"RemoteRequested",
				"LocalRequested",
				"ConnectionRejected",
				"ProtocolError",
				"Kicked",
				"ServerShutdown");
		}

		[Test]
		public void ENetEventKindPins()
		{
			AssertEnum(
				typeof(ENetEventKind),
				typeof(byte),
				"Connected",
				"Disconnected",
				"Packet",
				"LatencyUpdated",
				"Unconnected",
				"Error");
		}

		[Test]
		public void AllThirteenEnumsAreDeclaredWithByteBackedStorage()
		{
			Type[] enums =
			{
				typeof(EDiffMode),
				typeof(EProbeResult),
				typeof(EDiscoverySource),
				typeof(AppDisconnectReason),
				typeof(EHandshakeOutcome),
				typeof(ENetworkMode),
				typeof(EChannel),
				typeof(EDeliveryIntent),
				typeof(EPeerStatus),
				typeof(EConnectionStatus),
				typeof(EConnectResult),
				typeof(DisconnectReason),
				typeof(ENetEventKind),
			};

			Assert.That(enums.Length, Is.EqualTo(13));
			Assert.That(enums.All(e => Enum.GetUnderlyingType(e) == typeof(byte)), Is.True);
		}
	}
}