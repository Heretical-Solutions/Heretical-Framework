namespace HereticalSolutions.ProceduralEnums.Persistence
{
	/// <inheritdoc cref="IProcEnumRegistryArgument{TValue, TEnum}"/>
	public class ProcEnumRegistryArgument<TValue, TEnum>
		: IProcEnumRegistryArgument<TValue, TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		public ProcEnumRegistryArgument(
			IProcEnumRegistry<TValue, TEnum> registry)
		{
			Registry = registry;
		}

		/// <inheritdoc/>
		public IProcEnumRegistry<TValue, TEnum> Registry { get; }
	}
}
