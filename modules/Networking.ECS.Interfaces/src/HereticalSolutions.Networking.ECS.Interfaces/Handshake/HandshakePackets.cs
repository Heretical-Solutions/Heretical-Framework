namespace HereticalSolutions.Networking.ECS.Handshake
{
    /// <summary>
    /// Client → Server: Initial login request with username and capabilities.
    /// </summary>
    public struct LoginStartPacket : IHandshakePacket
    {
        public string Username;
        public ushort ClientVersion;
        public byte[] Capabilities; // bitmask of client capabilities
    }

    /// <summary>
    /// Server → Client: Login success with assigned player info and server tick.
    /// </summary>
    public struct LoginSuccessPacket : IHandshakePacket
    {
        public int PlayerId;
        public byte AssignedSlot;
        public uint ServerNetTick;
        public string ProtocolName; // which handshake protocol to use
    }

    /// <summary>
    /// Server → Client: Login rejected (bad credentials, server full, etc.).
    /// </summary>
    public struct LoginRejectedPacket : IHandshakePacket
    {
        public byte ReasonCode;
        public string ReasonMessage;
    }

    /// <summary>
    /// Server → Client: Component registry sync (compTypeId → type hash mapping).
    /// </summary>
    public struct ComponentRegistryPacket : IHandshakePacket
    {
        public ushort ComponentCount;
        public ushort[] CompTypeIds;
        public int[] TypeHashes;
        public string[] TypeNames;
    }

    /// <summary>
    /// Client → Server: Component registry ack (client confirms it has all components).
    /// </summary>
    public struct ComponentRegistryAckPacket : IHandshakePacket
    {
        public bool Success;
        public string MissingTypeName; // if Success = false
    }
}
