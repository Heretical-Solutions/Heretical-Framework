namespace HereticalSolutions.DI
{
	/// <summary>
	/// A named DI scope in the scope tree (root → persistent → scene → session).
	/// </summary>
	public interface IDIScope
	{
		string Name { get; }
		IDIScope Parent { get; }
		IRegistrationContainer Registration { get; }
		IResolvableContainer Resolvable { get; }   // valid after Build
		bool IsBuilt { get; }

		IRegistrationContainer CreateChildScope(string name);
	}
}
