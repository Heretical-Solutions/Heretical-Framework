using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Declared-access tick scheduling of the entity universe: operations
	/// declare the component access they perform per domain and whether they
	/// claim structural state, and the scheduler runs the declared-independent
	/// work concurrently across domains while the settled sequential lifecycle
	/// stays on the backbone.
	/// <para>
	/// Phase model. A scheduled tick runs in three phases. (1) Structural
	/// backbone: the tick-aligned structural command queue is drained once
	/// (subject to the universe's structural command catch-up budget), then any
	/// operation whose declaration claims structural state runs alone on the
	/// calling thread. (2) Parallel frontier: the remaining operations are
	/// grouped by rendezvous dependency into dependency levels; within a level,
	/// operations whose declared domains are pairwise disjoint run concurrently,
	/// one operation per domain manager. (3) Quiescence: every operation has
	/// completed and no scheduled work is in flight, so a universe snapshot may
	/// be captured.
	/// </para>
	/// <para>
	/// Parallelism axis. Concurrency is across domains, never within one: a
	/// domain's entity manager is not thread-safe, so two operations that share
	/// a domain are serialized even when their declared component sets are
	/// disjoint. Declaration overlap (a component both operations access where
	/// at least one writes) and any structural claim additionally serialize the
	/// pair.
	/// </para>
	/// <para>
	/// Enforcement boundary. The scheduler validates declarations against each
	/// other (overlap detection) and against component ownership (a write must
	/// name a type owned by the declared domain), and it rejects capture while
	/// scheduled work is in flight. It cannot verify that an operation body
	/// restricted its access to the declared types — the backend exposes no
	/// per-access instrumentation — so access enforcement beyond validation is
	/// contract-only.
	/// </para>
	/// <para>
	/// Determinism. Operations in the parallel frontier access disjoint state,
	/// so the complete declared end state of a tick is independent of the order
	/// independent operations complete in. Rendezvous dependencies are resolved
	/// per tick; a circular dependency is reported honestly rather than
	/// deadlocked.
	/// </para>
	/// </summary>
	public sealed partial class EntityUniverse
	{
		private readonly struct ScheduledOperation
		{
			public readonly long OperationId;

			public readonly UniverseAccessDeclaration Declaration;

			public readonly UniverseTickOperationBody Body;

			public readonly long[] WaitForOperationIds;

			public ScheduledOperation(
				long operationId,
				UniverseAccessDeclaration declaration,
				UniverseTickOperationBody body,
				long[] waitForOperationIds)
			{
				OperationId = operationId;
				Declaration = declaration;
				Body = body;
				WaitForOperationIds = waitForOperationIds;
			}
		}

		private readonly List<ScheduledOperation> scheduledOperations =
			new List<ScheduledOperation>();

		private int scheduledOperationsInFlight;

		/// <summary>
		/// The number of scheduled operations currently executing their bodies.
		/// Positive only while a scheduled tick is running; the capture barrier
		/// reports it as a violation so a snapshot is never taken mid-flight.
		/// </summary>
		internal int ScheduledOperationsInFlight => Volatile.Read(ref scheduledOperationsInFlight);

		/// <summary>
		/// Schedules one operation for the next scheduled tick. The operation
		/// declares its component access per domain and whether it claims
		/// structural state, and may declare a set of operation ids it waits for
		/// (rendezvous) within the same tick.
		/// <para>
		/// Validation is honest and immediate: a null body is an ArgumentNullException;
		/// a duplicate operation id, a declared domain that is not registered, or
		/// a declared write to a component type the declared domain does not own is
		/// a programmer error and throws. Rendezvous ids are resolved at tick run
		/// time (an id may name an operation scheduled later in the same tick).
		/// A disposed universe is an ObjectDisposedException.
		/// </para>
		/// <para>
		/// The declaration is a contract: the scheduler validates it against other
		/// declarations and against ownership, but it cannot verify that the body
		/// restricted its access to the declared types.
		/// </para>
		/// </summary>
		public void ScheduleTickOperation(
			long operationId,
			UniverseAccessDeclaration declaration,
			UniverseTickOperationBody body,
			long[] waitForOperationIds = null)
		{
			if (body == null)
				throw new ArgumentNullException(nameof(body));

			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			foreach (var existing in scheduledOperations)
			{
				if (existing.OperationId == operationId)
					throw new ArgumentException(
						$"Scheduled operation id {operationId} is already scheduled for the next tick.",
						nameof(operationId));
			}

			ValidateDeclaration(declaration);

			scheduledOperations.Add(new ScheduledOperation(
				operationId, declaration, body, waitForOperationIds));
		}

		/// <summary>
		/// Runs one scheduled tick: drains the structural command queue on the
		/// backbone, resolves the scheduled operations' rendezvous dependencies,
		/// and executes them — structural operations alone on the calling thread,
		/// declared-independent operations concurrently across disjoint domains.
		/// <para>
		/// Returns true when every scheduled operation completed successfully.
		/// An operation whose body throws is an honest failure: the scheduler
		/// isolates it, skips its dependents, and continues the remaining
		/// independent work, so the tick returns false without corrupting state.
		/// A circular rendezvous dependency, a rendezvous id that names no
		/// scheduled operation, or a self-rendezvous is a programmer error and
		/// throws (reported honestly, never deadlocked). A disposed universe
		/// returns false. Scheduled operations are consumed by the call: the next
		/// tick starts from an empty schedule.
		/// </para>
		/// </summary>
		public bool TryRunScheduledTick(uint tick)
		{
			if (disposed)
				return false;

			var operations = scheduledOperations.ToArray();
			scheduledOperations.Clear();

			// Phase 1a: the structural command queue drains on the backbone,
			// subject to the universe's catch-up budget.
			DrainStructuralCommands();

			if (operations.Length == 0)
				return true;

			var levels = BuildDependencyLevels(operations);
			var outcomes = new Dictionary<long, bool>(operations.Length);

			foreach (var level in levels)
			{
				if (disposed)
					return false;

				RunLevel(level, tick, outcomes);
			}

			foreach (var outcome in outcomes.Values)
			{
				if (!outcome)
					return false;
			}

			return true;
		}

		private void RunLevel(
			List<ScheduledOperation> level,
			uint tick,
			Dictionary<long, bool> outcomes)
		{
			var structural = new List<ScheduledOperation>();
			var parallel = new List<ScheduledOperation>();

			foreach (var operation in level)
			{
				if (operation.Declaration.TouchesStructural)
					structural.Add(operation);
				else
					parallel.Add(operation);
			}

			// Phase 1b: structural operations run alone on the backbone.
			foreach (var operation in structural)
			{
				outcomes[operation.OperationId] = ResolveAndExecute(operation, tick, outcomes);
			}

			// Phase 2: declared-independent operations run concurrently across
			// disjoint domains, in domain-disjoint batches.
			var runnable = new List<ScheduledOperation>(parallel.Count);

			foreach (var operation in parallel)
			{
				if (DependenciesSatisfied(operation, outcomes))
					runnable.Add(operation);
				else
					outcomes[operation.OperationId] = false;
			}

			var batches = PartitionIntoDomainDisjointBatches(runnable);

			foreach (var batch in batches)
			{
				var tasks = new List<Task<bool>>(batch.Count);

				foreach (var operation in batch)
				{
					var captured = operation;
					tasks.Add(Task.Run(() => ExecuteOperation(captured, tick)));
				}

				Task.WaitAll(tasks.ToArray());

				for (int i = 0; i < batch.Count; i++)
					outcomes[batch[i].OperationId] = tasks[i].Result;
			}
		}

		private bool ResolveAndExecute(
			ScheduledOperation operation,
			uint tick,
			Dictionary<long, bool> outcomes)
		{
			if (!DependenciesSatisfied(operation, outcomes))
				return false;

			return ExecuteOperation(operation, tick);
		}

		private bool ExecuteOperation(ScheduledOperation operation, uint tick)
		{
			try
			{
				var context = BuildContext(operation, tick);

				Interlocked.Increment(ref scheduledOperationsInFlight);

				try
				{
					operation.Body(context);
				}
				finally
				{
					Interlocked.Decrement(ref scheduledOperationsInFlight);
				}

				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private UniverseOperationContext BuildContext(ScheduledOperation operation, uint tick)
		{
			var managers = new Dictionary<int, IEntityManager>(operation.Declaration.DomainAccesses.Length);

			foreach (var access in operation.Declaration.DomainAccesses)
			{
				if (domains.TryGetValue(access.DomainId, out var manager))
					managers[access.DomainId] = manager;
			}

			return new UniverseOperationContext(tick, managers);
		}

		private static bool DependenciesSatisfied(
			ScheduledOperation operation,
			Dictionary<long, bool> outcomes)
		{
			if (operation.WaitForOperationIds == null)
				return true;

			foreach (var dependencyId in operation.WaitForOperationIds)
			{
				if (!outcomes.TryGetValue(dependencyId, out var succeeded) || !succeeded)
					return false;
			}

			return true;
		}

		private void ValidateDeclaration(UniverseAccessDeclaration declaration)
		{
			foreach (var access in declaration.DomainAccesses)
			{
				RequireDomain(access.DomainId);

				foreach (var writeType in access.WriteComponentTypes)
				{
					if (!componentOwners.TryGetValue(writeType, out var owner)
						|| owner != access.DomainId)
					{
						throw new ArgumentException(
							$"Scheduled operation declares a write to {writeType.FullName} " +
							$"in domain {access.DomainId}, which the domain does not own.",
							nameof(declaration));
					}
				}
			}
		}

		private List<List<ScheduledOperation>> BuildDependencyLevels(ScheduledOperation[] operations)
		{
			var byId = new Dictionary<long, ScheduledOperation>(operations.Length);

			foreach (var operation in operations)
			{
				if (byId.ContainsKey(operation.OperationId))
					throw new ArgumentException(
						$"Duplicate scheduled operation id {operation.OperationId}.",
						nameof(operations));

				byId[operation.OperationId] = operation;
			}

			var inDegree = new Dictionary<long, int>(operations.Length);
			var dependents = new Dictionary<long, List<long>>();

			foreach (var operation in operations)
			{
				int dependencyCount = operation.WaitForOperationIds?.Length ?? 0;
				inDegree[operation.OperationId] = dependencyCount;

				if (operation.WaitForOperationIds == null)
					continue;

				foreach (var dependencyId in operation.WaitForOperationIds)
				{
					if (dependencyId == operation.OperationId)
						throw new InvalidOperationException(
							$"Scheduled operation {operation.OperationId} waits for itself.");

					if (!byId.ContainsKey(dependencyId))
						throw new InvalidOperationException(
							$"Scheduled operation {operation.OperationId} waits for " +
							$"operation id {dependencyId}, which no scheduled operation names.");

					if (!dependents.TryGetValue(dependencyId, out var waiting))
					{
						waiting = new List<long>();
						dependents[dependencyId] = waiting;
					}

					waiting.Add(operation.OperationId);
				}
			}

			var levels = new List<List<ScheduledOperation>>();
			var wave = new List<ScheduledOperation>();

			foreach (var operation in operations)
			{
				if (inDegree[operation.OperationId] == 0)
					wave.Add(operation);
			}

			wave.Sort(CompareByOperationId);

			int scheduled = 0;

			while (wave.Count > 0)
			{
				levels.Add(wave);
				scheduled += wave.Count;

				var next = new List<ScheduledOperation>();

				foreach (var operation in wave)
				{
					if (!dependents.TryGetValue(operation.OperationId, out var waiting))
						continue;

					foreach (var dependentId in waiting)
					{
						inDegree[dependentId]--;

						if (inDegree[dependentId] == 0)
							next.Add(byId[dependentId]);
					}
				}

				next.Sort(CompareByOperationId);
				wave = next;
			}

			if (scheduled != operations.Length)
				throw new InvalidOperationException(
					"Scheduled operations contain a circular rendezvous dependency; " +
					"the tick cannot be resolved without deadlocking.");

			return levels;
		}

		private static List<List<ScheduledOperation>> PartitionIntoDomainDisjointBatches(
			List<ScheduledOperation> operations)
		{
			var batches = new List<List<ScheduledOperation>>();
			var batchDomains = new List<HashSet<int>>();

			foreach (var operation in operations)
			{
				var operationDomains = new HashSet<int>();

				foreach (var access in operation.Declaration.DomainAccesses)
					operationDomains.Add(access.DomainId);

				int placedIn = -1;

				for (int b = 0; b < batchDomains.Count; b++)
				{
					bool disjoint = true;

					foreach (var domainId in operationDomains)
					{
						if (batchDomains[b].Contains(domainId))
						{
							disjoint = false;
							break;
						}
					}

					if (disjoint)
					{
						placedIn = b;
						break;
					}
				}

				if (placedIn < 0)
				{
					batches.Add(new List<ScheduledOperation> { operation });
					batchDomains.Add(operationDomains);
					continue;
				}

				batches[placedIn].Add(operation);

				foreach (var domainId in operationDomains)
					batchDomains[placedIn].Add(domainId);
			}

			return batches;
		}

		private static int CompareByOperationId(ScheduledOperation left, ScheduledOperation right)
		{
			return left.OperationId.CompareTo(right.OperationId);
		}
	}
}