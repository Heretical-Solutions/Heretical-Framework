namespace HereticalSolutions.DI
{
	/// <summary>
	/// A container feature that a given adapter may or may not support.
	/// </summary>
	public enum EContainerFeature
	{
		/// <summary>A true scoped lifetime (per child scope).</summary>
		ScopedLifetime,

		/// <summary>Keyed / named registrations.</summary>
		KeyedBindings,

		/// <summary>Open-generic registrations.</summary>
		OpenGenerics,

		/// <summary>Collection / multi-binding (many registrations per service).</summary>
		Collections,

		/// <summary>Conditional registrations.</summary>
		ConditionalBindings,

		/// <summary>Eager construction at build time.</summary>
		AutoActivation,

		/// <summary>Registration metadata.</summary>
		Metadata,

		/// <summary>Child scopes inheriting parent bindings.</summary>
		ChildScopes,

		/// <summary>Disposal owned by a child scope.</summary>
		ScopeOwnedDisposal,

		/// <summary>Member injection into existing objects / GameObjects.</summary>
		ObjectInjection
	}
}
