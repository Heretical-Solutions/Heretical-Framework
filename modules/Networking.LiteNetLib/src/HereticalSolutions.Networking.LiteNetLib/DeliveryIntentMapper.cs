namespace HereticalSolutions.Networking.LiteNetLib
{
	public static class DeliveryIntentMapper
	{
		public static global::LiteNetLib.DeliveryMethod ToLiteNetLib(EDeliveryIntent intent)
		{
			return intent switch
			{
				EDeliveryIntent.ReliableOrdered => global::LiteNetLib.DeliveryMethod.ReliableOrdered,
				EDeliveryIntent.ReliableSequenced => global::LiteNetLib.DeliveryMethod.ReliableSequenced,
				EDeliveryIntent.Sequenced => global::LiteNetLib.DeliveryMethod.Sequenced,
				EDeliveryIntent.ReliableUnordered => global::LiteNetLib.DeliveryMethod.ReliableUnordered,
				EDeliveryIntent.Unreliable => global::LiteNetLib.DeliveryMethod.Unreliable,
				_ => global::LiteNetLib.DeliveryMethod.ReliableOrdered,
			};
		}

		public static EDeliveryIntent FromLiteNetLib(global::LiteNetLib.DeliveryMethod method)
		{
			return method switch
			{
				global::LiteNetLib.DeliveryMethod.ReliableOrdered => EDeliveryIntent.ReliableOrdered,
				global::LiteNetLib.DeliveryMethod.ReliableSequenced => EDeliveryIntent.ReliableSequenced,
				global::LiteNetLib.DeliveryMethod.Sequenced => EDeliveryIntent.Sequenced,
				global::LiteNetLib.DeliveryMethod.ReliableUnordered => EDeliveryIntent.ReliableUnordered,
				global::LiteNetLib.DeliveryMethod.Unreliable => EDeliveryIntent.Unreliable,
				_ => EDeliveryIntent.ReliableOrdered,
			};
		}
	}
}
