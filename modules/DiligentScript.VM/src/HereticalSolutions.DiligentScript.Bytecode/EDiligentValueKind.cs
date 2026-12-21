namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Type tag of a <see cref="DiligentValue"/>.
	/// </summary>
	public enum EDiligentValueKind : byte
	{
		Null = 0,

		Bool,

		Int,

		Long,

		Float,

		String,

		/// <summary>
		/// Process/scope handle (int32 in Numeric).
		/// </summary>
		Handle,

		/// <summary>
		/// Host or script object reference.
		/// </summary>
		Object,

		List,

		/// <summary>
		/// Host binding id (Numeric) or script function reference (Ref).
		/// </summary>
		Function,

		/// <summary>
		/// Event binding id (Numeric).
		/// </summary>
		Event,

		/// <summary>
		/// System.Type reference (resolved via the type registry only).
		/// </summary>
		Type,

		/// <summary>
		/// A fiber within a process (Numeric = fiber id). Distinct from
		/// Handle (process) so `await fiber` can't be confused with `await process`.
		/// </summary>
		Fiber
	}
}
