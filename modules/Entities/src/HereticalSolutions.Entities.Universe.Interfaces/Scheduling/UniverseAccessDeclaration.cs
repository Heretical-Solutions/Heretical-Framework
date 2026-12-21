using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// The declared access of one scheduled universe operation: the per-domain
	/// component read/write sets the operation touches and whether it claims
	/// structural state (spawn, despawn, attach, detach, component add/remove).
	/// The declaration is the unit the scheduler reasons about — two operations
	/// with disjoint access and no structural claim are independent and may run
	/// concurrently; any overlap or any structural claim serializes them.
	/// <para>
	/// The declaration is a contract, not a runtime enforcement. The scheduler
	/// validates declarations against each other and against component
	/// ownership, but the backend exposes no per-access instrumentation, so the
	/// framework cannot verify that an operation's body actually restricted its
	/// access to the declared types. Enforcement beyond validation is
	/// contract-only.
	/// </para>
	/// </summary>
	public readonly struct UniverseAccessDeclaration
	{
		/// <summary>
		/// The per-domain component accesses the operation declares. Empty when
		/// the operation declares no component access.
		/// </summary>
		public readonly UniverseDomainAccess[] DomainAccesses;

		/// <summary>
		/// True when the operation claims structural state. A structural claim
		/// keeps the operation on the sequential backbone: it never runs
		/// concurrently with any other operation.
		/// </summary>
		public readonly bool TouchesStructural;

		/// <summary>
		/// Declares the access of one scheduled operation. A null
		/// <paramref name="domainAccesses"/> array is treated as empty; the
		/// array is copied defensively.
		/// </summary>
		public UniverseAccessDeclaration(
			UniverseDomainAccess[] domainAccesses,
			bool touchesStructural)
		{
			DomainAccesses = domainAccesses == null
				? Array.Empty<UniverseDomainAccess>()
				: (UniverseDomainAccess[])domainAccesses.Clone();

			TouchesStructural = touchesStructural;
		}

		/// <summary>
		/// True when this declaration conflicts with <paramref name="other"/>:
		/// either claims structural state, or the two share a domain and a
		/// component type that both access where at least one declares a write.
		/// Two operations that do not conflict are declaration-independent and
		/// the scheduler may run them concurrently — subject to the one-manager
		/// rule, which additionally requires disjoint domains.
		/// </summary>
		public bool ConflictsWith(UniverseAccessDeclaration other)
		{
			if (TouchesStructural || other.TouchesStructural)
				return true;

			for (int i = 0; i < DomainAccesses.Length; i++)
			{
				for (int j = 0; j < other.DomainAccesses.Length; j++)
				{
					if (DomainAccesses[i].DomainId != other.DomainAccesses[j].DomainId)
						continue;

					if (SharesContendedComponent(DomainAccesses[i], other.DomainAccesses[j]))
						return true;
				}
			}

			return false;
		}

		private static bool SharesContendedComponent(
			UniverseDomainAccess left,
			UniverseDomainAccess right)
		{
			for (int i = 0; i < left.WriteComponentTypes.Length; i++)
			{
				Type written = left.WriteComponentTypes[i];

				if (Accesses(right, written))
					return true;
			}

			for (int i = 0; i < right.WriteComponentTypes.Length; i++)
			{
				Type written = right.WriteComponentTypes[i];

				if (Accesses(left, written))
					return true;
			}

			return false;
		}

		private static bool Accesses(UniverseDomainAccess access, Type componentType)
		{
			for (int i = 0; i < access.ReadComponentTypes.Length; i++)
			{
				if (access.ReadComponentTypes[i] == componentType)
					return true;
			}

			for (int i = 0; i < access.WriteComponentTypes.Length; i++)
			{
				if (access.WriteComponentTypes[i] == componentType)
					return true;
			}

			return false;
		}
	}
}