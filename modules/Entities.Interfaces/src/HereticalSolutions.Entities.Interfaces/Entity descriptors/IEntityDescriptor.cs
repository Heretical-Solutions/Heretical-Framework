namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Non-generic entity handle hub: bookkeeping identity and backend escape hatch
	/// for heterogeneous registries and tooling. Hot paths use the backend world
	/// directly; strongly-typed consumers use <see cref="IEntityDescriptor{TEntity}"/>.
	/// </summary>
	public interface IEntityDescriptor
	{
		/// <summary>Canonical identity (id + generation + world).</summary>
		EntityRef Ref { get; }

		/// <summary>
		/// Whether the underlying entity is alive. Queries the backend world
		/// (never a cached flag) so externally destroyed entities are reported
		/// correctly — no ghost descriptors.
		/// </summary>
		bool IsAlive { get; }

		/// <summary>Boxed native entity object (Arch Entity, GameObject, ...).</summary>
		object EntityObject { get; }
	}

	/// <summary>
	/// Strongly-typed descriptor for a concrete backend entity type.
	/// No runtime cast APIs: the type parameter does the work.
	/// </summary>
	public interface IEntityDescriptor<TEntity> : IEntityDescriptor
	{
		TEntity Entity { get; }
	}
}
