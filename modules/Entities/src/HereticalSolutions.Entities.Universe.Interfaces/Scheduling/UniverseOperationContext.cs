using System.Collections.Generic;

using HereticalSolutions.Entities;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// The execution context handed to one scheduled universe operation: the
	/// tick being run and access to the domain managers the operation declared.
	/// The scheduler populates the context with only the managers for the
	/// operation's declared domains, so an operation that reaches for an
	/// undeclared domain gets an honest false rather than a manager.
	/// <para>
	/// The context is the operation's only view of the universe during
	/// parallel execution: the operation reads and writes component state
	/// through these managers and never touches the universe's canonical
	/// registry or structural state directly (that stays on the sequential
	/// backbone). Change records and typed streams are consumed by the
	/// operation through whatever tracker or stream it was composed with — the
	/// context does not mediate them.
	/// </para>
	/// </summary>
	public sealed class UniverseOperationContext
	{
		private readonly IReadOnlyDictionary<int, IEntityManager> domainManagers;

		/// <summary>
		/// Creates the context for one operation at one tick. A null manager
		/// map is treated as empty. The map is held as-is; the scheduler
		/// constructs it per operation and does not mutate it afterward.
		/// </summary>
		public UniverseOperationContext(
			uint tick,
			IReadOnlyDictionary<int, IEntityManager> domainManagers)
		{
			Tick = tick;
			this.domainManagers = domainManagers ?? new Dictionary<int, IEntityManager>();
		}

		/// <summary>The tick the operation runs at.</summary>
		public uint Tick { get; }

		/// <summary>
		/// Resolves the manager for a domain the operation declared. False when
		/// the domain was not declared (the context holds only declared-domain
		/// managers) — an honest rejection, never a manager for undeclared state.
		/// </summary>
		public bool TryGetDomainManager(int domainId, out IEntityManager manager)
		{
			return domainManagers.TryGetValue(domainId, out manager);
		}
	}
}