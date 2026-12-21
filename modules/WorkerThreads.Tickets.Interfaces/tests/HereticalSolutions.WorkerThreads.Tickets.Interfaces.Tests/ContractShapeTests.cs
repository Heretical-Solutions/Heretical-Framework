using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AssetPipeline.ResourceHandling;
using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Structural contract tests for the worker-thread tickets interfaces
	/// package: the job-ticket, read-only ticket, ticket-worker, and
	/// worker-thread controller contracts plus the two status enums that the
	/// deferred WorkerThreads.Tickets core and any host bind to. These pin the
	/// contract shape (exported surface, enum layout, generic constraints,
	/// member signatures, and the resource-handle registry the controller
	/// exposes) so a rename or a removed member in a future revision fails
	/// here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private const string ExpectedNamespace = "HereticalSolutions.WorkerThreads.Tickets";

		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				method,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				property,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return property;
		}

		[Test]
		public void PackageExportsExactlyThePinnedContractSurface()
		{
			Assembly package = typeof(IJobTicket<>).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.EqualTo(6));

			string[] names = exported
				.Select(type => type.Name)
				.ToArray();

			Assert.That(
				names,
				Is.EquivalentTo(new[]
				{
					"EJobTicketStatus",
					"ETicketWorkerThreadState",
					"IJobTicket`1",
					"IReadOnlyJobTicket`1",
					"ITicketWorker`2",
					"ITicketWorkerThreadController`2",
				}));

			foreach (Type type in exported)
			{
				Assert.That(
					type.Namespace,
					Is.EqualTo(ExpectedNamespace),
					$"'{type.Name}' must live in the {ExpectedNamespace} namespace.");
			}
		}

		[Test]
		public void PackageReferencesNoUnityAssemblies()
		{
			Assembly package = typeof(IJobTicket<>).Assembly;

			foreach (AssemblyName reference in package.GetReferencedAssemblies())
			{
				Assert.That(
					reference.Name,
					Does.Not.Contain("Unity"),
					$"The contracts package must stay engine-free; '{reference.Name}' is referenced.");
			}
		}

		[Test]
		public void PackageCarriesNoContractImplementations()
		{
			// The interfaces package must stay contract-only: every exported
			// type is an interface or an enum, and no concrete class or struct
			// lives in the package (the default job ticket, the default worker,
			// and the worker-thread controller live in the deferred core
			// package).
			Assembly package = typeof(IJobTicket<>).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(
				exported.Count(type => !type.IsInterface && !type.IsEnum),
				Is.EqualTo(0));
		}

		[Test]
		public void JobTicketStatusOrderIsStable()
		{
			Assert.That((int)EJobTicketStatus.NONE, Is.EqualTo(0));
			Assert.That((int)EJobTicketStatus.PENDING, Is.EqualTo(1));
			Assert.That((int)EJobTicketStatus.SUCCESS, Is.EqualTo(2));
			Assert.That((int)EJobTicketStatus.FAIL, Is.EqualTo(3));

			Assert.That(
				Enum.GetNames(typeof(EJobTicketStatus)),
				Is.EqualTo(new[]
				{
					"NONE",
					"PENDING",
					"SUCCESS",
					"FAIL",
				}));

			Assert.That(
				Enum.GetUnderlyingType(typeof(EJobTicketStatus)),
				Is.EqualTo(typeof(int)));
		}

		[Test]
		public void TicketWorkerThreadStateOrderIsStable()
		{
			Assert.That((int)ETicketWorkerThreadState.STOPPED, Is.EqualTo(0));
			Assert.That((int)ETicketWorkerThreadState.IDLE, Is.EqualTo(1));
			Assert.That((int)ETicketWorkerThreadState.PROCESSING_TICKETS, Is.EqualTo(2));

			Assert.That(
				Enum.GetNames(typeof(ETicketWorkerThreadState)),
				Is.EqualTo(new[]
				{
					"STOPPED",
					"IDLE",
					"PROCESSING_TICKETS",
				}));

			Assert.That(
				Enum.GetUnderlyingType(typeof(ETicketWorkerThreadState)),
				Is.EqualTo(typeof(int)));
		}

		[Test]
		public void ReadOnlyJobTicketContractExposesTheReadSurface()
		{
			Type contract = typeof(IReadOnlyJobTicket<>);

			Assert.That(contract.IsInterface, Is.True);

			Type ticketId = contract.GetGenericArguments()[0];

			Assert.That(
				ticketId.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { typeof(ValueType) }),
				"The ticket id must be constrained to a struct.");

			PropertyInfo id = RequireProperty(contract, "ID");
			PropertyInfo status = RequireProperty(contract, "Status");

			Assert.That(id.PropertyType, Is.EqualTo(ticketId));
			Assert.That(id.CanRead, Is.True);
			Assert.That(id.CanWrite, Is.False);

			Assert.That(status.PropertyType, Is.EqualTo(typeof(EJobTicketStatus)));
			Assert.That(status.CanRead, Is.True);
			Assert.That(status.CanWrite, Is.False);
		}

		[Test]
		public void JobTicketContractHidesTheReadSurfaceWithSetters()
		{
			Type contract = typeof(IJobTicket<>);

			Assert.That(contract.IsInterface, Is.True);

			Type ticketId = contract.GetGenericArguments()[0];

			Assert.That(
				ticketId.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { typeof(ValueType) }),
				"The ticket id must be constrained to a struct.");

			// IJobTicket<T> derives from IReadOnlyJobTicket<T> instantiated with
			// the same ticket-id parameter.
			Type[] bases = contract.GetInterfaces();

			Assert.That(bases.Length, Is.EqualTo(1));
			Assert.That(
				bases[0],
				Is.EqualTo(typeof(IReadOnlyJobTicket<>).MakeGenericType(ticketId)));

			// The `new` members re-declare ID and Status as read/write on the
			// mutable ticket, hiding the read-only base surface. Reflection
			// resolves the most-derived declaration, so these come from
			// IJobTicket itself and are writable.
			PropertyInfo id = RequireProperty(contract, "ID");
			PropertyInfo status = RequireProperty(contract, "Status");

			Assert.That(id.DeclaringType, Is.SameAs(contract));
			Assert.That(id.PropertyType, Is.EqualTo(ticketId));
			Assert.That(id.CanRead, Is.True);
			Assert.That(id.CanWrite, Is.True);

			Assert.That(status.DeclaringType, Is.SameAs(contract));
			Assert.That(status.PropertyType, Is.EqualTo(typeof(EJobTicketStatus)));
			Assert.That(status.CanRead, Is.True);
			Assert.That(status.CanWrite, Is.True);
		}

		[Test]
		public void TicketWorkerContractExposesTheTicketLifecycle()
		{
			Type contract = typeof(ITicketWorker<,>);

			Assert.That(contract.IsInterface, Is.True);

			Type[] arguments = contract.GetGenericArguments();
			Type ticketId = arguments[0];
			Type jobTicket = arguments[1];

			Assert.That(
				ticketId.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { typeof(ValueType) }),
				"The ticket id must be constrained to a struct.");

			Assert.That(
				jobTicket.GenericParameterAttributes & GenericParameterAttributes.ReferenceTypeConstraint,
				Is.Not.EqualTo(0),
				"The job ticket must be constrained to a class.");

			Type expectedBase = typeof(IReadOnlyJobTicket<>).MakeGenericType(ticketId);

			Assert.That(
				jobTicket.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { expectedBase }),
				"The job ticket must implement IReadOnlyJobTicket<TTicketID>.");

			MethodInfo newTicket = RequireMethod(contract, "NewTicket");
			MethodInfo disposeTicket = RequireMethod(contract, "DisposeTicket");

			Assert.That(newTicket.GetParameters(), Is.Empty);
			Assert.That(newTicket.ReturnType, Is.EqualTo(jobTicket));

			Assert.That(disposeTicket.GetParameters().Length, Is.EqualTo(1));
			Assert.That(disposeTicket.GetParameters()[0].ParameterType, Is.EqualTo(jobTicket));
			Assert.That(disposeTicket.ReturnType, Is.EqualTo(typeof(void)));
		}

		[Test]
		public void TicketWorkerThreadControllerContractExposesStateRegistryAndLifecycle()
		{
			Type contract = typeof(ITicketWorkerThreadController<,>);

			Assert.That(contract.IsInterface, Is.True);

			Type[] arguments = contract.GetGenericArguments();
			Type ticketId = arguments[0];
			Type jobTicket = arguments[1];

			Assert.That(
				ticketId.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { typeof(ValueType) }),
				"The ticket id must be constrained to a struct.");

			Assert.That(
				jobTicket.GenericParameterAttributes & GenericParameterAttributes.ReferenceTypeConstraint,
				Is.Not.EqualTo(0),
				"The job ticket must be constrained to a class.");

			Type expectedBase = typeof(IReadOnlyJobTicket<>).MakeGenericType(ticketId);

			Assert.That(
				jobTicket.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { expectedBase }),
				"The job ticket must implement IReadOnlyJobTicket<TTicketID>.");

			PropertyInfo state = RequireProperty(contract, "WorkerThreadState");
			PropertyInfo registry = RequireProperty(contract, "JobTicketRegistry");

			Assert.That(state.PropertyType, Is.EqualTo(typeof(ETicketWorkerThreadState)));
			Assert.That(state.CanRead, Is.True);
			Assert.That(state.CanWrite, Is.False);

			// The registry is IResourceHandleRegistry<TJobTicket, TTicketID>:
			// the resource type is the job ticket, the handle type is the
			// ticket id (reversed relative to the controller's own arguments).
			Type expectedRegistry = typeof(IResourceHandleRegistry<,>).MakeGenericType(jobTicket, ticketId);

			Assert.That(registry.PropertyType, Is.EqualTo(expectedRegistry));
			Assert.That(registry.CanRead, Is.True);
			Assert.That(registry.CanWrite, Is.False);

			string[] lifecycle =
			{
				"StartWorkerThread",
				"PauseWorkerThread",
				"ResumeWorkerThread",
				"StopWorkerThread",
			};

			foreach (string name in lifecycle)
			{
				MethodInfo method = RequireMethod(contract, name);

				Assert.That(method.GetParameters(), Is.Empty, $"'{name}' must take no parameters.");
				Assert.That(method.ReturnType, Is.EqualTo(typeof(void)), $"'{name}' must return void.");
			}
		}

		[Test]
		public void ContractsComposeOverAStructTicketIdAndAClassTicket()
		{
			// A closed instantiation over int + a class ticket must satisfy the
			// read/write relationship and the registry generic arguments.
			Type readContract = typeof(IReadOnlyJobTicket<int>);
			Type writeContract = typeof(IJobTicket<int>);

			Assert.That(
				writeContract.GetInterfaces(),
				Does.Contain(readContract));

			Type controller = typeof(ITicketWorkerThreadController<int, ClosedTestTicket>);

			PropertyInfo registry = RequireProperty(controller, "JobTicketRegistry");

			Assert.That(
				registry.PropertyType,
				Is.EqualTo(typeof(IResourceHandleRegistry<ClosedTestTicket, int>)));

			MethodInfo workerNew = RequireMethod(
				typeof(ITicketWorker<int, ClosedTestTicket>),
				"NewTicket");

			Assert.That(workerNew.ReturnType, Is.EqualTo(typeof(ClosedTestTicket)));
		}

		private sealed class ClosedTestTicket : IJobTicket<int>
		{
			public int ID { get; set; }

			public EJobTicketStatus Status { get; set; }
		}
	}
}