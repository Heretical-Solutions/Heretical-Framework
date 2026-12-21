using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// The framework-side identity of a bound replicated network object: the
	/// canonical entity reference plus the domain entity reference the object's
	/// authoritative state lives in. Both references are generation-safe; stale
	/// references fail to resolve against the identity map.
	/// </summary>
	public readonly struct LesNetworkIdentity
	{
		/// <summary>The canonical entity reference of the bound entity.</summary>
		public readonly UniverseEntityRef Canonical;

		/// <summary>The domain entity reference holding the authoritative state.</summary>
		public readonly EntityRef DomainRef;

		/// <summary>Creates a network identity.</summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="domainRef">The domain entity reference.</param>
		public LesNetworkIdentity(UniverseEntityRef canonical, EntityRef domainRef)
		{
			Canonical = canonical;
			DomainRef = domainRef;
		}
	}
}