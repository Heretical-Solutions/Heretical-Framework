namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The component source a system-template filter names explicitly. A
	/// filter never resolves its source from context: the same component type
	/// queried through different sources answers different questions, and the
	/// source is always part of the declaration.
	/// <para>
	/// <see cref="Local"/> names the entity's actual local backend component,
	/// including a deviation over the bound record and a local component that
	/// lies outside the intrinsic schema entirely.
	/// <see cref="Intrinsic"/> names the component as carried by the bound
	/// shared record, ignoring local override and suppression — the source for
	/// shared-record systems that ask what the record itself supplies.
	/// <see cref="Effective"/> names the resolved effective value: the local
	/// deviation where one exists, absence where the component is suppressed,
	/// and the intrinsic record value otherwise — the normal source for "the
	/// entities whose intrinsics qualify", including locally overridden
	/// entities and excluding suppressed ones.
	/// </para>
	/// </summary>
	public enum EFlyweightFilterSource
	{
		/// <summary>
		/// The actual local backend component: present when the entity carries
		/// the component in local storage, regardless of the bound record.
		/// </summary>
		Local,

		/// <summary>
		/// The bound shared record's component: present when the record
		/// supplies the component type, regardless of local deviation or
		/// suppression.
		/// </summary>
		Intrinsic,

		/// <summary>
		/// The resolved effective component: present when a local deviation or
		/// an unsuppressed intrinsic record value exists; absent when the
		/// component is suppressed or supplied from nowhere.
		/// </summary>
		Effective
	}
}