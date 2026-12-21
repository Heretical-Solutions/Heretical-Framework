namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    /// <summary>
    /// Component registration info for handshake sync. Serialized in
    /// <c>ComponentRegistryPacket</c> so server and client agree on the
    /// (compTypeId → serializer) mapping for the session.
    /// </summary>
    public struct ComponentRegistration
    {
        public ushort CompTypeId;
        public int TypeHash;
        public string TypeName;
        public System.Type Type;
        public Transport.EChannel Channel;
        public EDiffMode DiffMode;
        public bool OwnerOnly;
    }
}
