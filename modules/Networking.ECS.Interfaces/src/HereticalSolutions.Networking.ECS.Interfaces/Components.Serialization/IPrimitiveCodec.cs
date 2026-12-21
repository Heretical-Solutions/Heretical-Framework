namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    /// <summary>
    /// Codec for a primitive type. Handles writing and reading via BitWriter/BitReader.
    /// </summary>
    public interface IPrimitiveCodec<T>
    {
        void Write(ref BitWriter writer, in T value);
        void Read(ref BitReader reader, out T value);
    }

    /// <summary>
    /// Untyped version of IPrimitiveCodec for runtime type resolution.
    /// </summary>
    public interface IUntypedPrimitiveCodec
    {
        System.Type TargetType { get; }
        void WriteUntyped(ref BitWriter writer, object value);
        object ReadUntyped(ref BitReader reader);
    }

    /// <summary>
    /// Registry for primitive codecs. Resolves codecs by type at runtime.
    /// </summary>
    public interface IPrimitiveCodecRegistry
    {
        bool TryGet<T>(out IPrimitiveCodec<T> codec);
        bool TryGet(System.Type t, out IUntypedPrimitiveCodec codec);
        void Register<T>(IPrimitiveCodec<T> codec);
    }
}
