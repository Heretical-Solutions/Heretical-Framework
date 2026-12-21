using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Builders;

namespace HereticalSolutions.ProceduralEnums.Persistence
{
	/// <summary>
	/// Builder extension for supplying the target proc-enum registry to the
	/// serializer's command arguments.
	/// </summary>
	public static class SerializerBuilderExtensionsProcEnum
	{
		/// <summary>
		/// Supplies the target proc-enum registry for populate/load operations.
		/// The proc-enum visitors read the registry from this argument.
		/// </summary>
		public static ISerializationCommandBuilder WithRegistry<TValue, TEnum>(
			this SerializationCommandBuilder builder,
			IProcEnumRegistry<TValue, TEnum> registry)
			where TEnum : IProcEnum<TValue, TEnum>
		{
			return builder.With<
				IProcEnumRegistryArgument<TValue, TEnum>,
				ProcEnumRegistryArgument<TValue, TEnum>>(
					new ProcEnumRegistryArgument<TValue, TEnum>(registry));
		}
	}
}
