using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Prototype storage keyed by PrototypeRef (string id + stable hash).
	/// Values are backend-specific prototype objects (compiled plans, archetypes).
	/// </summary>
	public interface IPrototypeRepository
	{
		bool HasPrototype(PrototypeRef prototype);

		bool TryGetPrototype(PrototypeRef prototype, out object prototypeValue);

		bool TryAddPrototype(PrototypeRef prototype, object prototypeValue);

		bool TryRemovePrototype(PrototypeRef prototype);

		IEnumerable<PrototypeRef> AllPrototypes { get; }
	}

	/// <summary>Strongly-typed prototype access for a concrete prototype type.</summary>
	public interface IPrototypeRepository<TPrototype> : IPrototypeRepository
	{
		bool TryGetPrototype(PrototypeRef prototype, out TPrototype prototypeValue);

		bool TryAddPrototype(PrototypeRef prototype, TPrototype prototypeValue);

		new IEnumerable<PrototypeRef> AllPrototypes { get; }
	}
}
