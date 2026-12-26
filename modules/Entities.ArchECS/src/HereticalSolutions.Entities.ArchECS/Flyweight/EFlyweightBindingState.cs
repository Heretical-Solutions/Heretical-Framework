namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The binding state of a domain entity. <see cref="Unbound"/>: the entity
	/// carries no binding component and follows ordinary local semantics.
	/// <see cref="Valid"/>: the entity carries a binding whose record reference
	/// resolves. <see cref="Invalid"/>: the entity carries a binding whose
	/// record reference is unresolved or stale — an invalid/pending binding,
	/// not an unbound entity and not an empty intrinsic record; consumers must
	/// exclude it or report the state rather than silently treating every
	/// intrinsic component as absent.
	/// </summary>
	public enum EFlyweightBindingState
	{
		/// <summary>No binding component is present.</summary>
		Unbound = 0,

		/// <summary>A binding is present and its record reference resolves.</summary>
		Valid = 1,

		/// <summary>A binding is present but its record reference does not resolve.</summary>
		Invalid = 2
	}
}