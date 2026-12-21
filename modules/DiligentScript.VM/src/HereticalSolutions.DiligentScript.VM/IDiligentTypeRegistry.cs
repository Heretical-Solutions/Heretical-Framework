using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The sandbox's type registry: the ONLY way
	/// <c>LDTYPE</c> can resolve a <see cref="Type"/>. Arbitrary runtime
	/// reflection from bytecode is impossible — the registry is the whitelist.
	/// </summary>
	public interface IDiligentTypeRegistry
	{
		bool TryResolve(string name, out Type type);
	}
}
