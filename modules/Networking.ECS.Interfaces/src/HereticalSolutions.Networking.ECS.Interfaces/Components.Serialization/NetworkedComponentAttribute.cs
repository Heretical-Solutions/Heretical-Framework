using System;
using HereticalSolutions.Networking.ECS.Transport;

namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    public enum EDiffMode : byte
    {
        None = 0,
        XorRle = 1,
    }

    /// <summary>
    /// Marks a struct as a networked component. The struct must contain only
    /// blittable fields or fields with registered codecs. No reference types
    /// except string (which has a codec) are allowed.
    /// </summary>
    [AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    public sealed class NetworkedComponentAttribute : Attribute
    {
        public EChannel ReplicationChannel { get; }
        public EDiffMode DiffMode { get; }
        public bool OwnerOnly { get; }

        public NetworkedComponentAttribute(
            EChannel channel = EChannel.GameState,
            EDiffMode diff = EDiffMode.None,
            bool ownerOnly = false)
        {
            ReplicationChannel = channel;
            DiffMode = diff;
            OwnerOnly = ownerOnly;
        }
    }
}
