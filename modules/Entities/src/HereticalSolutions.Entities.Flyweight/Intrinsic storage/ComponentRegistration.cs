using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// One registered component: stable schema id, component type, owning
	/// domain, payload policy (null for built-in value/string payloads), the
	/// component's typed row table, and its stable registry-local ordinal (the
	/// zero-based registration-order position; registration is append-only, so
	/// an ordinal never changes for the registry's lifetime).
	/// </summary>
	internal sealed class ComponentRegistration
	{
		public uint ComponentId;

		public Type ComponentType;

		public string OwningDomain;

		public IFlyweightPayloadPolicy PayloadPolicy;

		public IntrinsicTable Table;

		public int Ordinal;
	}
}