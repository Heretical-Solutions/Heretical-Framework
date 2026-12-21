namespace HereticalSolutions.Networking.ECS.Transport
{
    /// <summary>
    /// Delivery intent for network messages. Maps to LiteNetLib DeliveryMethod.
    /// </summary>
    public enum EDeliveryIntent : byte
    {
        ReliableOrdered,
        ReliableSequenced,
        Sequenced,
        ReliableUnordered,
        Unreliable,
    }
}
