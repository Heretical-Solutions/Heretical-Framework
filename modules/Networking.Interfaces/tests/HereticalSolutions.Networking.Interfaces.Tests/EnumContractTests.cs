using System;
using System.Linq;

using HereticalSolutions.Networking;

using NUnit.Framework;

namespace HereticalSolutions.Networking.Interfaces.Tests
{
	/// <summary>
	/// Enum contract tests for the netcode interfaces package: the delivery
	/// intents the transport layer maps onto its own reliability modes and
	/// the transport event kinds the engine dequeues. These pin the exact
	/// member sets and the declaration order, which serialization and
	/// wire-format consumers rely on.
	/// </summary>
	[TestFixture]
	public sealed class EnumContractTests
	{
		[Test]
		public void DeliveryIntentMembersAreStable()
		{
			Assert.That(
				Enum.GetValues(typeof(EDeliveryIntent)).Length,
				Is.EqualTo(5));

			Assert.That(
				Enum.GetNames(typeof(EDeliveryIntent)),
				Is.EqualTo(new[]
				{
					nameof(EDeliveryIntent.ReliableOrdered),
					nameof(EDeliveryIntent.ReliableSequenced),
					nameof(EDeliveryIntent.Sequenced),
					nameof(EDeliveryIntent.ReliableUnordered),
					nameof(EDeliveryIntent.Unreliable),
				}));
		}

		[Test]
		public void DeliveryIntentDeclarationOrderIsStable()
		{
			Assert.That((int)EDeliveryIntent.ReliableOrdered, Is.EqualTo(0));
			Assert.That((int)EDeliveryIntent.ReliableSequenced, Is.EqualTo(1));
			Assert.That((int)EDeliveryIntent.Sequenced, Is.EqualTo(2));
			Assert.That((int)EDeliveryIntent.ReliableUnordered, Is.EqualTo(3));
			Assert.That((int)EDeliveryIntent.Unreliable, Is.EqualTo(4));
		}

		[Test]
		public void TransportEventKindMembersAreStable()
		{
			Assert.That(
				Enum.GetValues(typeof(ETransportEventKind)).Length,
				Is.EqualTo(5));

			Assert.That(
				Enum.GetNames(typeof(ETransportEventKind)),
				Is.EqualTo(new[]
				{
					nameof(ETransportEventKind.Connected),
					nameof(ETransportEventKind.Disconnected),
					nameof(ETransportEventKind.Packet),
					nameof(ETransportEventKind.LatencyUpdated),
					nameof(ETransportEventKind.Error),
				}));
		}

		[Test]
		public void TransportEventKindDeclarationOrderIsStable()
		{
			Assert.That((int)ETransportEventKind.Connected, Is.EqualTo(0));
			Assert.That((int)ETransportEventKind.Disconnected, Is.EqualTo(1));
			Assert.That((int)ETransportEventKind.Packet, Is.EqualTo(2));
			Assert.That((int)ETransportEventKind.LatencyUpdated, Is.EqualTo(3));
			Assert.That((int)ETransportEventKind.Error, Is.EqualTo(4));
		}
	}
}