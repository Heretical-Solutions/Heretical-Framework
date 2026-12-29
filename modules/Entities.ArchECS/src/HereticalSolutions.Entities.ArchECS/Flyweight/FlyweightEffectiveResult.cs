namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// One resolved effective-component read: the effective source and value,
	/// the entity's binding state, and whether the entity currently carries an
	/// inconsistent native state (a suppression together with a local value —
	/// suppression wins for the effective result and the inconsistency is
	/// reported here for diagnostics).
	/// <para>
	/// An unresolved or stale record reference yields
	/// <see cref="EFlyweightBindingState.Invalid"/> with a default value: the
	/// state is reported rather than silently treated as absence. An unbound
	/// entity yields <see cref="EFlyweightBindingState.Unbound"/>; its local
	/// components follow ordinary local semantics.
	/// </para>
	/// </summary>
	/// <typeparamref name="T">The intrinsic-capable component type.</typeparamref>
	public readonly struct FlyweightEffectiveResult<T>
	{
		/// <summary>The effective source of the component.</summary>
		public readonly EFlyweightEffectiveSource Source;

		/// <summary>
		/// The effective value: the local deviation, the shared intrinsic value,
		/// or the default for an absent/suppressed component.
		/// </summary>
		public readonly T Value;

		/// <summary>The entity's binding state.</summary>
		public readonly EFlyweightBindingState BindingState;

		/// <summary>
		/// True when a suppression and a local value coexist on the entity;
		/// suppression wins for the effective result.
		/// </summary>
		public readonly bool IsInconsistentNativeState;

		public FlyweightEffectiveResult(
			EFlyweightEffectiveSource source,
			T value,
			EFlyweightBindingState bindingState,
			bool isInconsistentNativeState)
		{
			Source = source;
			Value = value;
			BindingState = bindingState;
			IsInconsistentNativeState = isInconsistentNativeState;
		}
	}
}