using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Bidirectional type ↔ portable name resolution (never
	/// AssemblyQualifiedName). Built-in aliases ("int", "string", …) plus
	/// consumer-registered aliases; fallback to FullName with loaded-assembly
	/// scan on read.
	/// </summary>
	public interface ITypeResolver
	{
		/// <summary>Resolves a type to its portable name (alias if registered, else FullName).</summary>
		string Resolve(
			Type type);

		/// <summary>Resolves a portable name to a type; null with a logged error on failure.</summary>
		Type Resolve(
			string typeName);

		/// <summary>Registers an alias for a type (both directions).</summary>
		void Register(
			string alias,
			Type type);
	}
}
