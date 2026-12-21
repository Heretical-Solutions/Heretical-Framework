using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// One domain's declared component access within a scheduled universe
	/// operation: the domain the access names, the component types the
	/// operation reads there, and the component types it writes there. The
	/// declaration is the scheduler's reasoning unit — two operations whose
	/// domain accesses are disjoint and that claim no structural state are
	/// independent and may run concurrently; any overlap or any structural
	/// claim serializes them.
	/// <para>
	/// The declaration is a contract, not a runtime enforcement: the scheduler
	/// validates declarations against each other (overlap detection) and
	/// against component ownership, but it cannot verify that an operation's
	/// body actually restricted its access to the declared types — the backend
	/// exposes no per-access instrumentation. A body that mutates
	/// declared-read-only state is a declaration violation the framework does
	/// not detect.
	/// </para>
	/// <para>
	/// Writes are domain-authoritative: a written component type must be owned
	/// by the declared domain (the scheduler validates this at scheduling
	/// time). Reads name component types present in the declared domain.
	/// </para>
	/// </summary>
	public readonly struct UniverseDomainAccess
	{
		/// <summary>The domain this access names.</summary>
		public readonly int DomainId;

		/// <summary>
		/// The component types the operation reads in this domain. Empty when
		/// the operation reads no component in the domain.
		/// </summary>
		public readonly Type[] ReadComponentTypes;

		/// <summary>
		/// The component types the operation writes in this domain. Empty when
		/// the operation writes no component in the domain. Each written type
		/// must be owned by <see cref="DomainId"/>.
		/// </summary>
		public readonly Type[] WriteComponentTypes;

		/// <summary>
		/// Declares one domain's component access. Null read/write arrays are
		/// treated as empty; the arrays are copied defensively. A null entry
		/// inside either array is a programmer error and throws.
		/// </summary>
		public UniverseDomainAccess(
			int domainId,
			Type[] readComponentTypes,
			Type[] writeComponentTypes)
		{
			DomainId = domainId;
			ReadComponentTypes = CloneComponentTypes(readComponentTypes, nameof(readComponentTypes));
			WriteComponentTypes = CloneComponentTypes(writeComponentTypes, nameof(writeComponentTypes));
		}

		private static Type[] CloneComponentTypes(Type[] componentTypes, string parameterName)
		{
			if (componentTypes == null)
				return Array.Empty<Type>();

			var copy = new Type[componentTypes.Length];

			for (int i = 0; i < componentTypes.Length; i++)
			{
				if (componentTypes[i] == null)
					throw new ArgumentException(
						$"The {parameterName} array contains a null component type.",
						parameterName);

				copy[i] = componentTypes[i];
			}

			return copy;
		}
	}
}