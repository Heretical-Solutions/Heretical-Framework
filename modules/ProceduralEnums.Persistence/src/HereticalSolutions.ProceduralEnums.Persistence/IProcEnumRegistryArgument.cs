namespace HereticalSolutions.ProceduralEnums.Persistence
{
	/// <summary>
	/// Command argument carrying the target proc-enum registry: the registry is
	/// supplied to the serializer as an argument, e.g.
	/// <c>….WithRegistry(registry)</c>, not constructor-injected into the visitor.
	/// </summary>
	/// <typeparam name="TValue">The member value type.</typeparam>
	/// <typeparam name="TEnum">The member type.</typeparam>
	public interface IProcEnumRegistryArgument<TValue, TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		/// <summary>The target registry.</summary>
		IProcEnumRegistry<TValue, TEnum> Registry { get; }
	}
}
