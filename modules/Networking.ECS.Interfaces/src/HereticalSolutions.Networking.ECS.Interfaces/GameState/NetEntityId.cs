namespace HereticalSolutions.Networking.ECS.GameState
{
    /// <summary>
    /// Network identity of an entity. ushort (65535 max).
    /// </summary>
    public readonly struct NetEntityID
    {
        public readonly ushort Value;

        public NetEntityID(ushort value) => 
            Value = value;

        public static NetEntityID Invalid => 
            new NetEntityID(0);

        public bool IsValid => 
            Value != 0;

        public override string ToString() =>
            Value.ToString();

        public override bool Equals(object obj) =>
            obj is NetEntityID other
            && Value == other.Value;

        public override int GetHashCode() =>
            Value.GetHashCode();

        public static bool operator ==(NetEntityID a, NetEntityID b) => 
            a.Value == b.Value;

        public static bool operator !=(NetEntityID a, NetEntityID b) => 
            a.Value != b.Value;
    }
}
