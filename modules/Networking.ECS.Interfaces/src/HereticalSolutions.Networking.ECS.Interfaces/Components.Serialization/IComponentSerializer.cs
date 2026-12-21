using System;

namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    public interface IComponentSerializer<T> where T : struct
    {
        void Serialize(in T value, ref BitWriter writer);
        void Deserialize(ref BitReader reader, out T value);
        int EstimateSize(in T value);
    }

    public interface IUntypedComponentSerializer
    {
        void SerializeUntyped(object value, ref BitWriter writer);
        object DeserializeUntyped(ref BitReader reader);
        int EstimateSizeUntyped(object value);
    }

    public interface IComponentSerializerRegistry
    {
        ushort GetCompTypeId(Type type);
        Type GetTypeByCompId(ushort compTypeId);
        IComponentSerializer<T> Get<T>() where T : struct;
        IUntypedComponentSerializer GetUntyped(Type type);

        /// <summary>
        /// Snapshot of all registrations for handshake sync. Ids are assigned
        /// deterministically (stable-hash order) when the registry is finalized.
        /// </summary>
        System.Collections.Generic.IReadOnlyList<ComponentRegistration> Registrations { get; }

        /// <summary>Assigns deterministic comp ids and seals the registry.</summary>
        void FinalizeIds();

        /// <summary>Fetch the full registration record for a type, if registered.</summary>
        bool TryGetRegistration(Type type, out ComponentRegistration registration);
    }
}
