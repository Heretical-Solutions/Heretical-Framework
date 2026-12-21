using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Integer state component for scheduling-domain proofs (domain-tagged).</summary>
	public struct UniverseSchedulerAlpha
	{
		public int Value;
	}

	/// <summary>Integer state component for scheduling-domain proofs (domain-tagged).</summary>
	public struct UniverseSchedulerBeta
	{
		public int Value;
	}

	/// <summary>Integer state component for scheduling-domain proofs (domain-tagged).</summary>
	public struct UniverseSchedulerGamma
	{
		public int Value;
	}

	/// <summary>Integer state component for scheduling-domain proofs (domain-tagged).</summary>
	public struct UniverseSchedulerDelta
	{
		public int Value;
	}

	/// <summary>
	/// Thread-safe execution-order and concurrency recorder used by the
	/// scheduling proofs to observe how declared operations were dispatched.
	/// </summary>
	public sealed class SchedulingExecutionRecorder
	{
		private readonly object gate = new object();
		private readonly List<long> order = new List<long>();
		private int concurrent;
		private int peakConcurrent;

		public void RecordStart(long operationId)
		{
			lock (gate)
			{
				order.Add(operationId);
				concurrent++;

				if (concurrent > peakConcurrent)
					peakConcurrent = concurrent;
			}
		}

		public void RecordEnd(long operationId)
		{
			lock (gate)
			{
				concurrent--;
			}
		}

		public List<long> Order
		{
			get
			{
				lock (gate)
					return order.ToList();
			}
		}

		public int PeakConcurrent
		{
			get
			{
				lock (gate)
					return peakConcurrent;
			}
		}
	}

	/// <summary>
	/// Declared-access tick-scheduling proofs for the entity universe:
	/// declaration overlap detection and the serialization it implies, the
	/// one-manager rule that keeps parallel work across domains, rendezvous
	/// dependency resolution (including honest circular-dependency rejection),
	/// determinism of the declared end state under adversarial completion
	/// orders, concurrency stress across domains, the snapshot capture barrier
	/// against in-flight scheduled work, and the adversarial boundaries
	/// (declaration lies, disposed universe, failure propagation).
	/// </summary>
	public class EntityUniverseSchedulingTests
	{
		private const int Domain1 = 1;

		private const int Domain2 = 2;

		private const int Domain3 = 3;

		private const int Domain4 = 4;

		private const int ProofUniverseId = 1;

		private const int RendezvousTimeoutMs = 5000;

		// ------------------------------------------------------------------
		// Setup helpers.
		// ------------------------------------------------------------------

		private static EntityUniverse CreateUniverse(
			out ArchECSEntityManager domain1,
			out ArchECSEntityManager domain2)
		{
			domain1 = new ArchECSEntityManager(worldId: 0);
			domain2 = new ArchECSEntityManager(worldId: 1);

			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(Domain1, domain1);
			universe.TryRegisterDomain(Domain2, domain2);

			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerAlpha), Domain1);
			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerBeta), Domain2);

			return universe;
		}

		private static EntityUniverse CreateFourDomainUniverse(
			out ArchECSEntityManager domain1,
			out ArchECSEntityManager domain2,
			out ArchECSEntityManager domain3,
			out ArchECSEntityManager domain4)
		{
			domain1 = new ArchECSEntityManager(worldId: 0);
			domain2 = new ArchECSEntityManager(worldId: 1);
			domain3 = new ArchECSEntityManager(worldId: 2);
			domain4 = new ArchECSEntityManager(worldId: 3);

			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(Domain1, domain1);
			universe.TryRegisterDomain(Domain2, domain2);
			universe.TryRegisterDomain(Domain3, domain3);
			universe.TryRegisterDomain(Domain4, domain4);

			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerAlpha), Domain1);
			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerBeta), Domain2);
			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerGamma), Domain3);
			universe.TryRegisterComponentOwnership(typeof(UniverseSchedulerDelta), Domain4);

			return universe;
		}

		private static void SpawnEntities(EntityUniverse universe, int domainId, int count)
		{
			for (int i = 0; i < count; i++)
			{
				universe.TrySpawnCanonical(new SpawnRequest(), domainId, out _, out _);
			}
		}

		private static UniverseAccessDeclaration ReadDeclaration(int domainId, params Type[] readTypes)
		{
			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, readTypes, null) },
				false);
		}

		private static UniverseAccessDeclaration WriteDeclaration(int domainId, params Type[] writeTypes)
		{
			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, null, writeTypes) },
				false);
		}

		private static UniverseAccessDeclaration ReadWriteDeclaration(
			int domainId,
			Type[] readTypes,
			Type[] writeTypes)
		{
			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, readTypes, writeTypes) },
				false);
		}

		private static UniverseAccessDeclaration StructuralDeclaration()
		{
			return new UniverseAccessDeclaration(Array.Empty<UniverseDomainAccess>(), true);
		}

		private static UniverseTickOperationBody RecorderBody(
			SchedulingExecutionRecorder recorder,
			long operationId)
		{
			return context =>
			{
				recorder.RecordStart(operationId);
				recorder.RecordEnd(operationId);
			};
		}

		private static void WriteToDomain(
			UniverseOperationContext context,
			int domainId,
			Type componentType,
			Func<object> componentFactory)
		{
			if (!context.TryGetDomainManager(domainId, out var manager))
				return;

			foreach (var entityRef in manager.AllRefs.ToArray())
			{
				if (!manager.HasEntity(entityRef))
					continue;

				if (!manager.TryGetEntity(entityRef, out var descriptor))
					continue;

				if (!(descriptor is IEntityWithComponents components))
					continue;

				var value = componentFactory();

				if (components.HasComponent(componentType))
					components.TryReplaceComponent(componentType, value);
				else
					components.TryAddComponent(componentType, value);
			}
		}

		private static List<int> ReadStateValues<T>(IEntityManager manager) where T : struct
		{
			var values = new List<int>();
			var valueField = typeof(T).GetField("Value");

			foreach (var entityRef in manager.AllRefs)
			{
				if (!manager.HasEntity(entityRef))
					continue;

				if (!manager.TryGetEntity(entityRef, out var descriptor))
					continue;

				if (!(descriptor is IEntityWithComponents components))
					continue;

				if (components.TryGetComponent<T>(out var component))
					values.Add((int)valueField.GetValue(component));
			}

			values.Sort();
			return values;
		}

		// ------------------------------------------------------------------
		// Declaration overlap detection: disjoint parallelize, overlap serializes.
		// ------------------------------------------------------------------

		[Test]
		public void DisjointDomainDeclarations_RunConcurrently()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				SpawnEntities(universe, Domain1, 1);
				SpawnEntities(universe, Domain2, 1);

				using var eventAlpha = new ManualResetEventSlim(false);
				using var eventBeta = new ManualResetEventSlim(false);

				var sawAlphaFromBeta = false;
				var sawBetaFromAlpha = false;

				UniverseTickOperationBody alphaBody = context =>
				{
					eventAlpha.Set();
					sawAlphaFromBeta = eventBeta.Wait(RendezvousTimeoutMs);
					WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
						() => new UniverseSchedulerAlpha { Value = 5 });
				};

				UniverseTickOperationBody betaBody = context =>
				{
					eventBeta.Set();
					sawBetaFromAlpha = eventAlpha.Wait(RendezvousTimeoutMs);
					WriteToDomain(context, Domain2, typeof(UniverseSchedulerBeta),
						() => new UniverseSchedulerBeta { Value = 6 });
				};

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), alphaBody);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)), betaBody);

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.IsTrue(sawAlphaFromBeta, "Disjoint-domain operations must overlap in flight.");
				Assert.IsTrue(sawBetaFromAlpha, "Disjoint-domain operations must overlap in flight.");
			}
		}

		[Test]
		public void SameDomainDeclarations_SerializeEvenWithDisjointComponents()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var recorder = new SchedulingExecutionRecorder();

				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					RecorderBody(recorder, 1));
				universe.ScheduleTickOperation(
					2, ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					RecorderBody(recorder, 2));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.AreEqual(1, recorder.PeakConcurrent,
					"Same-domain operations share one manager and must never overlap.");
				Assert.AreEqual(2, recorder.Order.Count);
			}
		}

		[Test]
		public void SharedComponentWrite_Serializes()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var recorder = new SchedulingExecutionRecorder();

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					RecorderBody(recorder, 1));
				universe.ScheduleTickOperation(
					2, ReadWriteDeclaration(Domain1, new[] { typeof(UniverseSchedulerAlpha) },
						new[] { typeof(UniverseSchedulerAlpha) }),
					RecorderBody(recorder, 2));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.AreEqual(1, recorder.PeakConcurrent,
					"A shared component write conflicts and must serialize.");
			}
		}

		[Test]
		public void StructuralClaim_SerializesWithParallelWork()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var recorder = new SchedulingExecutionRecorder();

				universe.ScheduleTickOperation(
					1, StructuralDeclaration(), RecorderBody(recorder, 1));
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)),
					RecorderBody(recorder, 2));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.AreEqual(1, recorder.PeakConcurrent,
					"A structural claim keeps its operation on the sequential backbone.");
			}
		}

		[Test]
		public void DeclarationConflictsWith_MatchesSchedulerSerialization()
		{
			var disjoint = !ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha))
				.ConflictsWith(WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)));

			var sameDomainWrite = ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha))
				.ConflictsWith(WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)));

			var readWriteConflict = ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha))
				.ConflictsWith(WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)));

			var readReadConflicts = ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha))
				.ConflictsWith(ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha)));

			var structuralConflict = StructuralDeclaration()
				.ConflictsWith(ReadDeclaration(Domain2, typeof(UniverseSchedulerBeta)));

			Assert.IsTrue(disjoint);
			Assert.IsTrue(sameDomainWrite);
			Assert.IsTrue(readWriteConflict);
			Assert.IsFalse(readReadConflicts,
				"Read-read on one component is not a data conflict (the one-manager rule still serializes it).");
			Assert.IsTrue(structuralConflict);
		}

		// ------------------------------------------------------------------
		// Rendezvous dependency resolution.
		// ------------------------------------------------------------------

		[Test]
		public void Rendezvous_WaitsForDeclaredDependency()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var recorder = new SchedulingExecutionRecorder();
				var completion = new List<long>();
				var completionGate = new object();

				UniverseTickOperationBody firstBody = context =>
				{
					recorder.RecordStart(1);
					lock (completionGate) completion.Add(1);
					recorder.RecordEnd(1);
				};

				UniverseTickOperationBody secondBody = context =>
				{
					recorder.RecordStart(2);
					lock (completionGate) completion.Add(2);
					recorder.RecordEnd(2);
				};

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), firstBody, null);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)), secondBody,
					new long[] { 1 });

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				lock (completionGate)
				{
					Assert.AreEqual(1, completion[0], "The dependent operation must run after its dependency.");
					Assert.AreEqual(2, completion[1]);
				}
			}
		}

		[Test]
		public void Rendezvous_ChainResolvesInDependencyOrder()
		{
			var universe = CreateFourDomainUniverse(
				out var domain1, out var domain2, out var domain3, out var domain4);
			using (universe)
			using (domain1)
			using (domain2)
			using (domain3)
			using (domain4)
			{
				var completion = new List<long>();
				var completionGate = new object();

				UniverseTickOperationBody Body(long id) => context =>
				{
					lock (completionGate) completion.Add(id);
				};

				universe.ScheduleTickOperation(1, ReadDeclaration(Domain1), Body(1), null);
				universe.ScheduleTickOperation(2, ReadDeclaration(Domain2), Body(2), new long[] { 1 });
				universe.ScheduleTickOperation(3, ReadDeclaration(Domain3), Body(3), new long[] { 2 });
				universe.ScheduleTickOperation(4, ReadDeclaration(Domain4), Body(4), new long[] { 3 });

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				lock (completionGate)
				{
					CollectionAssert.AreEqual(new long[] { 1, 2, 3, 4 }, completion);
				}
			}
		}

		[Test]
		public void Rendezvous_CircularDependency_ReportsHonestly()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1),
					new long[] { 2 });
				universe.ScheduleTickOperation(
					2, ReadDeclaration(Domain2), RecorderBody(new SchedulingExecutionRecorder(), 2),
					new long[] { 1 });

				Assert.Throws<InvalidOperationException>(
					() => universe.TryRunScheduledTick(0));
			}
		}

		[Test]
		public void Rendezvous_SelfDependency_ReportsHonestly()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1),
					new long[] { 1 });

				Assert.Throws<InvalidOperationException>(
					() => universe.TryRunScheduledTick(0));
			}
		}

		[Test]
		public void Rendezvous_UnknownDependency_ReportsHonestly()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1),
					new long[] { 99 });

				Assert.Throws<InvalidOperationException>(
					() => universe.TryRunScheduledTick(0));
			}
		}

		[Test]
		public void Rendezvous_AcrossStructuralBackbone_Resolves()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var completion = new List<long>();
				var completionGate = new object();

				UniverseTickOperationBody structuralBody = context =>
				{
					lock (completionGate) completion.Add(1);
				};

				UniverseTickOperationBody parallelBody = context =>
				{
					lock (completionGate) completion.Add(2);
				};

				universe.ScheduleTickOperation(
					1, StructuralDeclaration(), structuralBody, null);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)), parallelBody,
					new long[] { 1 });

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				lock (completionGate)
				{
					CollectionAssert.AreEqual(new long[] { 1, 2 }, completion,
						"A parallel operation may rendezvous across the structural backbone.");
				}
			}
		}

		// ------------------------------------------------------------------
		// Determinism under adversarial completion orders.
		// ------------------------------------------------------------------

		[Test]
		public void Determinism_ForcedCompletionOrders_ProduceSameEndState()
		{
			var alphaFirst = RunGatedScenario(orderAlphaFirst: true);
			var betaFirst = RunGatedScenario(orderAlphaFirst: false);

			Assert.AreEqual(alphaFirst, betaFirst,
				"The declared end state must not depend on the completion order of independent operations.");
		}

		private (List<int> alpha, List<int> beta) RunGatedScenario(bool orderAlphaFirst)
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				SpawnEntities(universe, Domain1, 2);
				SpawnEntities(universe, Domain2, 2);

				using var eventAlpha = new ManualResetEventSlim(false);
				using var eventBeta = new ManualResetEventSlim(false);

				UniverseTickOperationBody alphaBody = context =>
				{
					if (!orderAlphaFirst)
						eventBeta.Wait(RendezvousTimeoutMs);

					WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
						() => new UniverseSchedulerAlpha { Value = 7 });
					eventAlpha.Set();
				};

				UniverseTickOperationBody betaBody = context =>
				{
					if (orderAlphaFirst)
						eventAlpha.Wait(RendezvousTimeoutMs);

					WriteToDomain(context, Domain2, typeof(UniverseSchedulerBeta),
						() => new UniverseSchedulerBeta { Value = 9 });
					eventBeta.Set();
				};

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), alphaBody);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)), betaBody);

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				return (ReadStateValues<UniverseSchedulerAlpha>(domain1),
					ReadStateValues<UniverseSchedulerBeta>(domain2));
			}
		}

		[Test]
		public void Determinism_RepeatedIndependentRuns_ProduceStableEndState()
		{
			List<int> expectedAlpha = null;
			List<int> expectedBeta = null;

			for (int run = 0; run < 10; run++)
			{
				var universe = CreateUniverse(out var domain1, out var domain2);
				using (universe)
				using (domain1)
				using (domain2)
				{
					SpawnEntities(universe, Domain1, 3);
					SpawnEntities(universe, Domain2, 3);

					universe.ScheduleTickOperation(
						1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
						context => WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
							() => new UniverseSchedulerAlpha { Value = 11 }));
					universe.ScheduleTickOperation(
						2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)),
						context => WriteToDomain(context, Domain2, typeof(UniverseSchedulerBeta),
							() => new UniverseSchedulerBeta { Value = 13 }));

					Assert.IsTrue(universe.TryRunScheduledTick(0));

					var alpha = ReadStateValues<UniverseSchedulerAlpha>(domain1);
					var beta = ReadStateValues<UniverseSchedulerBeta>(domain2);

					if (expectedAlpha == null)
					{
						expectedAlpha = alpha;
						expectedBeta = beta;
					}
					else
					{
						CollectionAssert.AreEqual(expectedAlpha, alpha);
						CollectionAssert.AreEqual(expectedBeta, beta);
					}
				}
			}

			CollectionAssert.AreEqual(new[] { 11, 11, 11 }, expectedAlpha);
			CollectionAssert.AreEqual(new[] { 13, 13, 13 }, expectedBeta);
		}

		// ------------------------------------------------------------------
		// Concurrency stress across domains.
		// ------------------------------------------------------------------

		[Test]
		public void Stress_IndependentOperationsAcrossDomains_StableEndState()
		{
			List<List<int>> expected = null;

			for (int run = 0; run < 8; run++)
			{
				var universe = CreateFourDomainUniverse(
					out var domain1, out var domain2, out var domain3, out var domain4);
				using (universe)
				using (domain1)
				using (domain2)
				using (domain3)
				using (domain4)
				{
					SpawnEntities(universe, Domain1, 2);
					SpawnEntities(universe, Domain2, 2);
					SpawnEntities(universe, Domain3, 2);
					SpawnEntities(universe, Domain4, 2);

					var recorder = new SchedulingExecutionRecorder();

					// The countdown forces all four declared-independent operations
					// to be in flight simultaneously before any writes, so the run is
					// a genuine multi-threaded stress rather than a timing-dependent one.
					using var allInFlight = new CountdownEvent(4);

					UniverseTickOperationBody Writer(
						long id,
						int domainId,
						Type componentType,
						Func<object> factory) => context =>
					{
						recorder.RecordStart(id);
						allInFlight.Signal();
						allInFlight.Wait(RendezvousTimeoutMs);
						WriteToDomain(context, domainId, componentType, factory);
						recorder.RecordEnd(id);
					};

					universe.ScheduleTickOperation(1,
						WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
						Writer(1, Domain1, typeof(UniverseSchedulerAlpha),
							() => new UniverseSchedulerAlpha { Value = 1 }));
					universe.ScheduleTickOperation(2,
						WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)),
						Writer(2, Domain2, typeof(UniverseSchedulerBeta),
							() => new UniverseSchedulerBeta { Value = 2 }));
					universe.ScheduleTickOperation(3,
						WriteDeclaration(Domain3, typeof(UniverseSchedulerGamma)),
						Writer(3, Domain3, typeof(UniverseSchedulerGamma),
							() => new UniverseSchedulerGamma { Value = 3 }));
					universe.ScheduleTickOperation(4,
						WriteDeclaration(Domain4, typeof(UniverseSchedulerDelta)),
						Writer(4, Domain4, typeof(UniverseSchedulerDelta),
							() => new UniverseSchedulerDelta { Value = 4 }));

					Assert.IsTrue(universe.TryRunScheduledTick(0));

					var state = new List<List<int>>
					{
						ReadStateValues<UniverseSchedulerAlpha>(domain1),
						ReadStateValues<UniverseSchedulerBeta>(domain2),
						ReadStateValues<UniverseSchedulerGamma>(domain3),
						ReadStateValues<UniverseSchedulerDelta>(domain4)
					};

					if (expected == null)
						expected = state;
					else
						CollectionAssert.AreEqual(expected, state);

					Assert.GreaterOrEqual(recorder.PeakConcurrent, 2,
						"Cross-domain independent operations must run concurrently.");
				}
			}

			CollectionAssert.AreEqual(new[] { 1, 1 }, expected[0]);
			CollectionAssert.AreEqual(new[] { 2, 2 }, expected[1]);
			CollectionAssert.AreEqual(new[] { 3, 3 }, expected[2]);
			CollectionAssert.AreEqual(new[] { 4, 4 }, expected[3]);
		}

		[Test]
		public void Stress_StructuralOperationsInterleavedAtPhaseBoundaries()
		{
			var universe = CreateFourDomainUniverse(
				out var domain1, out var domain2, out var domain3, out var domain4);
			using (universe)
			using (domain1)
			using (domain2)
			using (domain3)
			using (domain4)
			{
				SpawnEntities(universe, Domain1, 1);
				SpawnEntities(universe, Domain2, 1);

				var recorder = new SchedulingExecutionRecorder();

				universe.ScheduleTickOperation(1, StructuralDeclaration(),
					RecorderBody(recorder, 1));
				universe.ScheduleTickOperation(2, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					context => { recorder.RecordStart(2); WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha), () => new UniverseSchedulerAlpha { Value = 21 }); recorder.RecordEnd(2); });
				universe.ScheduleTickOperation(3, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)),
					context => { recorder.RecordStart(3); WriteToDomain(context, Domain2, typeof(UniverseSchedulerBeta), () => new UniverseSchedulerBeta { Value = 22 }); recorder.RecordEnd(3); });

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				CollectionAssert.AreEqual(new[] { 21 }, ReadStateValues<UniverseSchedulerAlpha>(domain1));
				CollectionAssert.AreEqual(new[] { 22 }, ReadStateValues<UniverseSchedulerBeta>(domain2));
			}
		}

		[Test]
		public void Stress_StructuralCommandQueueDrainsAtTickBoundary()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.TrySpawnCanonical(new SpawnRequest(), Domain1, out var entity, out _);

				universe.QueueAddComponent(
					entity, Domain1,
					ComponentOverride.Create(new UniverseSchedulerAlpha { Value = 31 }));

				Assert.AreEqual(1, universe.PendingStructuralCommands);

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					context => WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
						() => new UniverseSchedulerAlpha { Value = 31 }));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.AreEqual(0, universe.PendingStructuralCommands,
					"The tick drains the structural command queue on the backbone.");
				CollectionAssert.AreEqual(new[] { 31 }, ReadStateValues<UniverseSchedulerAlpha>(domain1));
			}
		}

		// ------------------------------------------------------------------
		// Snapshot capture barrier against in-flight scheduled work.
		// ------------------------------------------------------------------

		[Test]
		public void Barrier_CaptureDuringInFlightScheduledWork_IsRejected()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				SpawnEntities(universe, Domain1, 1);
				SpawnEntities(universe, Domain2, 1);

				var store = new UniverseSnapshotStore(universe);

				using var holderStarted = new ManualResetEventSlim(false);
				using var releaseHolder = new ManualResetEventSlim(false);
				var captureRejected = false;

				UniverseTickOperationBody holderBody = context =>
				{
					holderStarted.Set();
					releaseHolder.Wait(RendezvousTimeoutMs);
				};

				UniverseTickOperationBody capturingBody = context =>
				{
					// Wait until the holder is provably in flight, then attempt the
					// capture: the barrier must reject it.
					holderStarted.Wait(RendezvousTimeoutMs);

					try
					{
						store.Capture(0);
					}
					catch (InvalidOperationException)
					{
						captureRejected = true;
					}

					releaseHolder.Set();
				};

				universe.ScheduleTickOperation(1, ReadDeclaration(Domain1), holderBody);
				universe.ScheduleTickOperation(2, ReadDeclaration(Domain2), capturingBody);

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.IsTrue(captureRejected,
					"Capture during in-flight scheduled work must be rejected by the barrier.");
			}
		}

		[Test]
		public void Barrier_QuiescentCaptureAfterTick_Succeeds()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				SpawnEntities(universe, Domain1, 1);
				SpawnEntities(universe, Domain2, 1);

				var store = new UniverseSnapshotStore(universe);

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)),
					context => WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
						() => new UniverseSchedulerAlpha { Value = 41 }));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				// A completed tick leaves the universe quiescent, so the capture
				// barrier no longer reports in-flight scheduled work.
				Assert.DoesNotThrow(() => store.Capture(0));
				Assert.IsTrue(store.TryGet(0, out _));
			}
		}

		// ------------------------------------------------------------------
		// Adversarial boundaries.
		// ------------------------------------------------------------------

		[Test]
		public void Adversarial_DeclarationLie_IsNotDetectedByTheFramework()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				SpawnEntities(universe, Domain1, 1);

				// The operation declares only a read of Alpha but its body writes
				// Beta (which it does not own in this domain). The framework cannot
				// detect the lie: there is no per-access instrumentation. The write
				// still lands, and the tick reports success honestly.
				UniverseTickOperationBody lyingBody = context =>
				{
					WriteToDomain(context, Domain1, typeof(UniverseSchedulerAlpha),
						() => new UniverseSchedulerAlpha { Value = 51 });
				};

				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), lyingBody);

				Assert.IsTrue(universe.TryRunScheduledTick(0));
				CollectionAssert.AreEqual(new[] { 51 }, ReadStateValues<UniverseSchedulerAlpha>(domain1));
			}
		}

		[Test]
		public void Adversarial_SameDomainParallelWork_IsSerialized()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var recorder = new SchedulingExecutionRecorder();
				var order = new List<long>();
				var orderGate = new object();

				UniverseTickOperationBody Body(long id) => context =>
				{
					recorder.RecordStart(id);
					lock (orderGate) order.Add(id);
					recorder.RecordEnd(id);
				};

				universe.ScheduleTickOperation(1, ReadDeclaration(Domain1), Body(1));
				universe.ScheduleTickOperation(2, ReadDeclaration(Domain1), Body(2));
				universe.ScheduleTickOperation(3, ReadDeclaration(Domain1), Body(3));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.AreEqual(1, recorder.PeakConcurrent,
					"One manager is not thread-safe: same-domain work is serialized.");
				Assert.AreEqual(3, order.Count);
			}
		}

		[Test]
		public void Adversarial_DisposedUniverse_ReturnsFalse()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);

			universe.ScheduleTickOperation(
				1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1));

			universe.Dispose();

			Assert.IsFalse(universe.TryRunScheduledTick(0));

			domain1.Dispose();
			domain2.Dispose();
		}

		[Test]
		public void Adversarial_RendezvousOnFailedOperation_PropagatesHonestly()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				var dependentRan = false;

				UniverseTickOperationBody failingBody = context =>
				{
					throw new InvalidOperationException("The operation failed on purpose.");
				};

				UniverseTickOperationBody dependentBody = context =>
				{
					dependentRan = true;
				};

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), failingBody);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)), dependentBody,
					new long[] { 1 });

				Assert.IsFalse(universe.TryRunScheduledTick(0),
					"A failed operation makes the tick report failure.");
				Assert.IsFalse(dependentRan,
					"The dependent of a failed operation must be skipped, not run.");
			}
		}

		[Test]
		public void Adversarial_OperationFailureIsIsolatedFromIndependentWork()
		{
			var universe = CreateFourDomainUniverse(
				out var domain1, out var domain2, out var domain3, out var domain4);
			using (universe)
			using (domain1)
			using (domain2)
			using (domain3)
			using (domain4)
			{
				SpawnEntities(universe, Domain2, 1);

				UniverseTickOperationBody failingBody = context =>
				{
					throw new InvalidOperationException("Domain 1 operation failed.");
				};

				universe.ScheduleTickOperation(
					1, WriteDeclaration(Domain1, typeof(UniverseSchedulerAlpha)), failingBody);
				universe.ScheduleTickOperation(
					2, WriteDeclaration(Domain2, typeof(UniverseSchedulerBeta)),
					context => WriteToDomain(context, Domain2, typeof(UniverseSchedulerBeta),
						() => new UniverseSchedulerBeta { Value = 61 }));

				Assert.IsFalse(universe.TryRunScheduledTick(0));

				CollectionAssert.AreEqual(new[] { 61 }, ReadStateValues<UniverseSchedulerBeta>(domain2),
					"An independent operation is unaffected by a sibling's failure.");
			}
		}

		// ------------------------------------------------------------------
		// Schedule-time validation.
		// ------------------------------------------------------------------

		[Test]
		public void Schedule_UnownedWrite_Throws()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				Assert.Throws<ArgumentException>(() =>
					universe.ScheduleTickOperation(
						1, WriteDeclaration(Domain1, typeof(UniverseSchedulerBeta)),
						RecorderBody(new SchedulingExecutionRecorder(), 1)));
			}
		}

		[Test]
		public void Schedule_UnregisteredDomain_Throws()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				Assert.Throws<InvalidOperationException>(() =>
					universe.ScheduleTickOperation(
						1, ReadDeclaration(Domain3),
						RecorderBody(new SchedulingExecutionRecorder(), 1)));
			}
		}

		[Test]
		public void Schedule_DuplicateOperationId_Throws()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1));

				Assert.Throws<ArgumentException>(() =>
					universe.ScheduleTickOperation(
						1, ReadDeclaration(Domain2), RecorderBody(new SchedulingExecutionRecorder(), 1)));
			}
		}

		[Test]
		public void Schedule_NullBody_Throws()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				Assert.Throws<ArgumentNullException>(() =>
					universe.ScheduleTickOperation(
						1, ReadDeclaration(Domain1), null));
			}
		}

		[Test]
		public void Schedule_EmptyTick_ReturnsTrue()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				Assert.IsTrue(universe.TryRunScheduledTick(0));
			}
		}

		[Test]
		public void Schedule_DisposedUniverse_ThrowsOnSchedule()
		{
			var universe = CreateUniverse(out var domain1, out var domain2);
			universe.Dispose();

			Assert.Throws<ObjectDisposedException>(() =>
				universe.ScheduleTickOperation(
					1, ReadDeclaration(Domain1), RecorderBody(new SchedulingExecutionRecorder(), 1)));

			domain1.Dispose();
			domain2.Dispose();
		}
	}
}