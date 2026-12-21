using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class DeliveryIntentMapperTests
	{
		[TestCase(EDeliveryIntent.ReliableOrdered, global::LiteNetLib.DeliveryMethod.ReliableOrdered)]
		[TestCase(EDeliveryIntent.ReliableSequenced, global::LiteNetLib.DeliveryMethod.ReliableSequenced)]
		[TestCase(EDeliveryIntent.Sequenced, global::LiteNetLib.DeliveryMethod.Sequenced)]
		[TestCase(EDeliveryIntent.ReliableUnordered, global::LiteNetLib.DeliveryMethod.ReliableUnordered)]
		[TestCase(EDeliveryIntent.Unreliable, global::LiteNetLib.DeliveryMethod.Unreliable)]
		public void ToLiteNetLib_MapsEveryIntent(EDeliveryIntent intent, global::LiteNetLib.DeliveryMethod expected)
		{
			Assert.AreEqual(expected, DeliveryIntentMapper.ToLiteNetLib(intent));
		}

		[TestCase(global::LiteNetLib.DeliveryMethod.ReliableOrdered, EDeliveryIntent.ReliableOrdered)]
		[TestCase(global::LiteNetLib.DeliveryMethod.ReliableSequenced, EDeliveryIntent.ReliableSequenced)]
		[TestCase(global::LiteNetLib.DeliveryMethod.Sequenced, EDeliveryIntent.Sequenced)]
		[TestCase(global::LiteNetLib.DeliveryMethod.ReliableUnordered, EDeliveryIntent.ReliableUnordered)]
		[TestCase(global::LiteNetLib.DeliveryMethod.Unreliable, EDeliveryIntent.Unreliable)]
		public void FromLiteNetLib_MapsEveryMethod(
			global::LiteNetLib.DeliveryMethod method,
			EDeliveryIntent expected)
		{
			Assert.AreEqual(expected, DeliveryIntentMapper.FromLiteNetLib(method));
		}

		[TestCase(EDeliveryIntent.ReliableOrdered)]
		[TestCase(EDeliveryIntent.ReliableSequenced)]
		[TestCase(EDeliveryIntent.Sequenced)]
		[TestCase(EDeliveryIntent.ReliableUnordered)]
		[TestCase(EDeliveryIntent.Unreliable)]
		public void RoundTrip_IntentSurvivesBothDirections(EDeliveryIntent intent)
		{
			global::LiteNetLib.DeliveryMethod method = DeliveryIntentMapper.ToLiteNetLib(intent);

			Assert.AreEqual(intent, DeliveryIntentMapper.FromLiteNetLib(method));
		}

		[Test]
		public void ToLiteNetLib_UnknownIntent_FallsBackToReliableOrdered()
		{
			Assert.AreEqual(
				global::LiteNetLib.DeliveryMethod.ReliableOrdered,
				DeliveryIntentMapper.ToLiteNetLib((EDeliveryIntent)99));

			Assert.AreEqual(
				global::LiteNetLib.DeliveryMethod.ReliableOrdered,
				DeliveryIntentMapper.ToLiteNetLib((EDeliveryIntent)(-1)));
		}

		[Test]
		public void FromLiteNetLib_UnknownMethod_FallsBackToReliableOrdered()
		{
			Assert.AreEqual(
				EDeliveryIntent.ReliableOrdered,
				DeliveryIntentMapper.FromLiteNetLib((global::LiteNetLib.DeliveryMethod)99));

			Assert.AreEqual(
				EDeliveryIntent.ReliableOrdered,
				DeliveryIntentMapper.FromLiteNetLib(unchecked((global::LiteNetLib.DeliveryMethod)(-1))));
		}
	}
}