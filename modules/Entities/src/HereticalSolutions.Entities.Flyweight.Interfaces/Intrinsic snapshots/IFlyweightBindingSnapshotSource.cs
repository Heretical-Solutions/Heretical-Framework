using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Binding-snapshot participation of a flyweight binding surface: capture
	/// the surface's resolvable bindings as declarations, and rebuild the
	/// surface's binding retention leases after a registry snapshot restore
	/// invalidated them. Capture declares only bindings whose record resolves
	/// — a binding whose record no longer resolves is entity-local state
	/// (restored with the entity's component state), not registry content the
	/// snapshot must retain. The lease rebuild drops every tracked lease
	/// (a restore resets the registry's lease state, so stale leases are
	/// invalid and releasing them would be a contract failure) and
	/// re-acquires one lease per resolvable live binding.
	/// </summary>
	public interface IFlyweightBindingSnapshotSource
	{
		/// <summary>
		/// Capture the surface's resolvable bindings as declarations, sorted
		/// by the bound entity's domain reference.
		/// </summary>
		IReadOnlyList<IntrinsicBindingSnapshot> CaptureBindings();

		/// <summary>
		/// Rebuild the surface's binding retention leases after a registry
		/// snapshot restore: every tracked lease is dropped (stale leases are
		/// invalid after the reset; live leases, if this runs outside a
		/// restore, are released first so reference counts stay exact) and one
		/// lease is re-acquired for every resolvable live binding. Bindings
		/// whose record does not resolve hold no lease.
		/// </summary>
		void RebuildBindingLeases();
	}
}