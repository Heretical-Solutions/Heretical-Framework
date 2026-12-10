using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using HereticalSolutions;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Async;
using HereticalSolutions.LifetimeManagement;

using NUnit.Framework;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Contract tests for the engine-free <c>Delegates.Async.Interfaces</c>
	/// snapshot: assembly surface, base-interface composition with the merged
	/// public core contracts, argument variance, factory shapes, and
	/// implementability of the async contracts over their public bases. The
	/// async implementation package is unavailable at this contracts-only rung,
	/// so nothing here references or fabricates a concrete async publisher.
	/// </summary>
	[TestFixture]
	public class AsyncInterfacesContractTests
	{
		private const string ContractsAssembly = "HereticalSolutions.Delegates.Async.Interfaces";

		private static Type[] AllContracts => new[]
		{
			typeof(IAsyncPublisherFactory),
			typeof(IAsyncSubscriptionFactory),
			typeof(IAsyncInvokableNoArgs),
			typeof(IAsyncInvokableSingleArg<>),
			typeof(IAsyncInvokableTwoArgs<,>),
			typeof(IAsyncInvokableThreeArgs<,,>),
			typeof(IAsyncBroadcasterSingleArg<>),
			typeof(IAsyncBroadcasterTwoArgs<,>),
			typeof(IAsyncBroadcasterThreeArgs<,,>),
			typeof(IAsyncPinger),
			typeof(IAsyncPublisherNoArgs),
			typeof(IAsyncPublisherSingleArg<>),
			typeof(IAsyncPublisherTwoArgs<,>),
			typeof(IAsyncPublisherThreeArgs<,,>),
			typeof(IAsyncSubscribableNoArgs),
			typeof(IAsyncSubscribableSingleArg<>),
			typeof(IAsyncSubscribableTwoArgs<,>),
			typeof(IAsyncSubscribableThreeArgs<,,>),
			typeof(IAsyncSubscriptionNoArgs),
			typeof(IAsyncSubscriptionSingleArg<>),
			typeof(IAsyncSubscriptionTwoArgs<,>),
			typeof(IAsyncSubscriptionThreeArgs<,,>)
		};

		[Test]
		public void AsyncContracts_AreTwentyTwoInterfacesInTheContractsAssembly()
		{
			Assert.AreEqual(22, AllContracts.Length);

			foreach (var contract in AllContracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(
					ContractsAssembly,
					contract.Assembly.GetName().Name,
					contract.FullName);
			}
		}

		[Test]
		public void AsyncSubscriptionContracts_ExtendCoreSubscriptionAndMatchingInvokable()
		{
			AssertInterfaces(
				typeof(IAsyncSubscriptionNoArgs),
				typeof(ISubscription),
				typeof(IAsyncInvokableNoArgs));

			AssertInterfaces(
				typeof(IAsyncSubscriptionSingleArg<int>),
				typeof(ISubscription),
				typeof(IAsyncInvokableSingleArg<int>));

			AssertInterfaces(
				typeof(IAsyncSubscriptionTwoArgs<int, string>),
				typeof(ISubscription),
				typeof(IAsyncInvokableTwoArgs<int, string>));

			AssertInterfaces(
				typeof(IAsyncSubscriptionThreeArgs<int, string, float>),
				typeof(ISubscription),
				typeof(IAsyncInvokableThreeArgs<int, string, float>));

			Assert.IsTrue(typeof(ISubscription).GetInterfaces().Contains(typeof(ICleanuppable)));
			Assert.IsTrue(typeof(ISubscription).GetInterfaces().Contains(typeof(IDisposable)));
		}

		[Test]
		public void AsyncSubscribableContracts_ExtendCoreSubscribableAndExposeAllSubscriptions()
		{
			AssertSubscribable(
				typeof(IAsyncSubscribableNoArgs),
				typeof(IAsyncSubscriptionNoArgs));

			AssertSubscribable(
				typeof(IAsyncSubscribableSingleArg<int>),
				typeof(IAsyncSubscriptionSingleArg<int>));

			AssertSubscribable(
				typeof(IAsyncSubscribableTwoArgs<int, string>),
				typeof(IAsyncSubscriptionTwoArgs<int, string>));

			AssertSubscribable(
				typeof(IAsyncSubscribableThreeArgs<int, string, float>),
				typeof(IAsyncSubscriptionThreeArgs<int, string, float>));
		}

		[Test]
		public void AsyncPublisherContracts_ExposeAwaitablePublishWithAsyncContextTail()
		{
			AssertPublishAsync(typeof(IAsyncPublisherNoArgs), new[] { typeof(AsyncExecutionContext) });

			AssertPublishAsync(
				typeof(IAsyncPublisherSingleArg<int>),
				new[] { typeof(int), typeof(AsyncExecutionContext) });

			AssertPublishAsync(
				typeof(IAsyncPublisherTwoArgs<int, string>),
				new[] { typeof(int), typeof(string), typeof(AsyncExecutionContext) });

			AssertPublishAsync(
				typeof(IAsyncPublisherThreeArgs<int, string, float>),
				new[] { typeof(int), typeof(string), typeof(float), typeof(AsyncExecutionContext) });
		}

		[Test]
		public void AsyncPublisherContracts_AreContravariantInTheirArguments()
		{
			AssertContravariant(typeof(IAsyncPublisherSingleArg<>), 1);
			AssertContravariant(typeof(IAsyncPublisherTwoArgs<,>), 2);
			AssertContravariant(typeof(IAsyncPublisherThreeArgs<,,>), 3);
		}

		[Test]
		public void AsyncPingerAndBroadcasters_ComposeInvokerProviderAndLifetime()
		{
			AssertInterfaces(
				typeof(IAsyncPinger),
				typeof(IAsyncPublisherNoArgs),
				typeof(IAsyncSubscribableNoArgs),
				typeof(ICleanuppable),
				typeof(IDisposable));

			AssertInterfaces(
				typeof(IAsyncBroadcasterSingleArg<int>),
				typeof(IAsyncPublisherSingleArg<int>),
				typeof(IAsyncSubscribableSingleArg<int>),
				typeof(ICleanuppable),
				typeof(IDisposable));

			AssertInterfaces(
				typeof(IAsyncBroadcasterTwoArgs<int, string>),
				typeof(IAsyncPublisherTwoArgs<int, string>),
				typeof(IAsyncSubscribableTwoArgs<int, string>),
				typeof(ICleanuppable),
				typeof(IDisposable));

			AssertInterfaces(
				typeof(IAsyncBroadcasterThreeArgs<int, string, float>),
				typeof(IAsyncPublisherThreeArgs<int, string, float>),
				typeof(IAsyncSubscribableThreeArgs<int, string, float>),
				typeof(ICleanuppable),
				typeof(IDisposable));
		}

		[Test]
		public void AsyncInvokableContracts_ExposeInvokeAsyncReturningTask()
		{
			AssertInvokeAsync(typeof(IAsyncInvokableNoArgs), new[] { typeof(AsyncExecutionContext) });

			AssertInvokeAsync(
				typeof(IAsyncInvokableSingleArg<int>),
				new[] { typeof(int), typeof(AsyncExecutionContext) });

			AssertInvokeAsync(
				typeof(IAsyncInvokableTwoArgs<int, string>),
				new[] { typeof(int), typeof(string), typeof(AsyncExecutionContext) });

			AssertInvokeAsync(
				typeof(IAsyncInvokableThreeArgs<int, string, float>),
				new[] { typeof(int), typeof(string), typeof(float), typeof(AsyncExecutionContext) });
		}

		[Test]
		public void AsyncPublisherFactory_ExposesEveryArityBuilder()
		{
			var factory = typeof(IAsyncPublisherFactory);

			var pinger = factory.GetMethod("BuildAsyncPinger");
			Assert.IsNotNull(pinger);
			Assert.IsFalse(pinger.IsGenericMethodDefinition);
			Assert.AreEqual(0, pinger.GetParameters().Length);
			Assert.AreEqual(typeof(IAsyncPinger), pinger.ReturnType);

			AssertBuilderReturn(
				factory.GetMethod("BuildAsyncBroadcasterSingleArg"),
				1,
				typeof(IAsyncBroadcasterSingleArg<>));

			AssertBuilderReturn(
				factory.GetMethod("BuildAsyncBroadcasterTwoArgs"),
				2,
				typeof(IAsyncBroadcasterTwoArgs<,>));

			AssertBuilderReturn(
				factory.GetMethod("BuildAsyncBroadcasterThreeArgs"),
				3,
				typeof(IAsyncBroadcasterThreeArgs<,,>));
		}

		[Test]
		public void AsyncSubscriptionFactory_ExposesHandlerShapedBuilders()
		{
			AssertSubscriptionBuilder(
				"BuildAsyncSubscriptionNoArgs",
				0,
				typeof(IAsyncSubscriptionNoArgs));

			AssertSubscriptionBuilder(
				"BuildAsyncSubscriptionSingleArg",
				1,
				typeof(IAsyncSubscriptionSingleArg<>));

			AssertSubscriptionBuilder(
				"BuildAsyncSubscriptionTwoArgs",
				2,
				typeof(IAsyncSubscriptionTwoArgs<,>));

			AssertSubscriptionBuilder(
				"BuildAsyncSubscriptionThreeArgs",
				3,
				typeof(IAsyncSubscriptionThreeArgs<,,>));
		}

		[Test]
		public void AsyncContracts_AreImplementableOverTheirPublicBases()
		{
			AsyncExecutionContext asyncContext = new AsyncExecutionContext();

			int invoked = 0;

			ProbeSubscriptionNoArgs subscription = new ProbeSubscriptionNoArgs(
				_ => invoked++);

			ProbeSubscribableNoArgs publisher = new ProbeSubscribableNoArgs();

			Assert.IsFalse(subscription.Active);

			Assert.IsTrue(subscription.Subscribe(publisher));
			Assert.IsTrue(subscription.Active);

			subscription.InvokeAsync(asyncContext).GetAwaiter().GetResult();

			Assert.AreEqual(1, invoked);

			Assert.IsTrue(subscription.Unsubscribe());
			Assert.IsFalse(subscription.Active);

			Assert.IsFalse(subscription.Unsubscribe());

			Assert.AreEqual(0, publisher.SubscriptionCount);
			Assert.AreEqual(0, publisher.AllSubscriptions.Count());
		}

		[Test]
		public void AsyncPublisherFactory_IsImplementableAndBuildsUsablePinger()
		{
			IAsyncPublisherFactory factory = new ProbePublisherFactory();

			IAsyncPinger pinger = factory.BuildAsyncPinger();

			Assert.NotNull(pinger);

			pinger.PublishAsync(new AsyncExecutionContext()).GetAwaiter().GetResult();

			Assert.AreEqual(1, ((ProbePinger)pinger).Published);
		}

		private static void AssertInterfaces(Type type, params Type[] expected)
		{
			var implemented = type.GetInterfaces();

			foreach (var expectedInterface in expected)
			{
				Assert.IsTrue(
					implemented.Contains(expectedInterface),
					$"{type.Name} should implement {expectedInterface.Name}");
			}
		}

		private static void AssertSubscribable(Type subscribable, Type subscription)
		{
			Assert.IsTrue(subscribable.GetInterfaces().Contains(typeof(ISubscribable)));

			var allSubscriptions = subscribable.GetProperty("AllSubscriptions");

			Assert.IsNotNull(allSubscriptions, subscribable.Name);
			Assert.AreEqual(
				typeof(LinkedListEnumerable<>).MakeGenericType(subscription),
				allSubscriptions.PropertyType,
				subscribable.Name);

			var subscribe = subscribable.GetMethod("Subscribe", new[] { subscription });

			Assert.IsNotNull(subscribe, subscribable.Name);
			Assert.AreEqual(typeof(bool), subscribe.ReturnType);

			var unsubscribe = subscribable.GetMethod("Unsubscribe", new[] { subscription });

			Assert.IsNotNull(unsubscribe, subscribable.Name);
			Assert.AreEqual(typeof(bool), unsubscribe.ReturnType);
		}

		private static void AssertPublishAsync(Type publisher, Type[] parameterTypes)
		{
			var publish = publisher.GetMethod("PublishAsync");

			Assert.IsNotNull(publish, publisher.Name);
			Assert.AreEqual(typeof(Task), publish.ReturnType);

			var actual = publish.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

			CollectionAssert.AreEqual(parameterTypes, actual, publisher.Name);
		}

		private static void AssertInvokeAsync(Type invokable, Type[] parameterTypes)
		{
			var invoke = invokable.GetMethod("InvokeAsync");

			Assert.IsNotNull(invoke, invokable.Name);
			Assert.AreEqual(typeof(Task), invoke.ReturnType);

			var actual = invoke.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

			CollectionAssert.AreEqual(parameterTypes, actual, invokable.Name);
		}

		private static void AssertContravariant(Type openPublisher, int arity)
		{
			var arguments = openPublisher.GetGenericArguments();

			Assert.AreEqual(arity, arguments.Length, openPublisher.Name);

			foreach (var argument in arguments)
			{
				Assert.IsTrue(
					(argument.GenericParameterAttributes & GenericParameterAttributes.Contravariant)
						== GenericParameterAttributes.Contravariant,
					openPublisher.Name);
			}
		}

		private static void AssertBuilderReturn(MethodInfo builder, int genericArity, Type openReturn)
		{
			Assert.IsNotNull(builder);
			Assert.IsTrue(builder.IsGenericMethodDefinition);
			Assert.AreEqual(genericArity, builder.GetGenericArguments().Length);
			Assert.AreEqual(openReturn, builder.ReturnType.GetGenericTypeDefinition());
		}

		private static void AssertSubscriptionBuilder(string name, int genericArity, Type openReturn)
		{
			var builder = typeof(IAsyncSubscriptionFactory).GetMethod(name);

			Assert.IsNotNull(builder, name);
			Assert.IsTrue(builder.IsGenericMethodDefinition || genericArity == 0);
			Assert.AreEqual(genericArity, builder.GetGenericArguments().Length);

			if (genericArity == 0)
			{
				Assert.AreEqual(openReturn, builder.ReturnType);
			}
			else
			{
				Assert.AreEqual(openReturn, builder.ReturnType.GetGenericTypeDefinition());
			}

			var parameters = builder.GetParameters();

			Assert.AreEqual(1, parameters.Length, name);

			var handler = parameters[0].ParameterType;

			Assert.AreEqual(genericArity + 2, handler.GetGenericArguments().Length, name);
			Assert.AreEqual(typeof(AsyncExecutionContext), handler.GetGenericArguments()[handler.GetGenericArguments().Length - 2]);
			Assert.AreEqual(typeof(Task), handler.GetGenericArguments()[handler.GetGenericArguments().Length - 1]);
		}

		private sealed class ProbeSubscriptionNoArgs : IAsyncSubscriptionNoArgs
		{
			private readonly Action<AsyncExecutionContext> handler;

			public ProbeSubscriptionNoArgs(Action<AsyncExecutionContext> handler)
			{
				this.handler = handler;
			}

			public bool Active { get; private set; }

			public bool Subscribe(IAsyncSubscribableNoArgs publisher)
			{
				if (Active)
				{
					return false;
				}

				Active = true;

				return true;
			}

			public bool Unsubscribe()
			{
				if (!Active)
				{
					return false;
				}

				Active = false;

				return true;
			}

			public void Cleanup() => Unsubscribe();

			public void Dispose() => Unsubscribe();

			public Task InvokeAsync(AsyncExecutionContext asyncContext)
			{
				handler?.Invoke(asyncContext);

				return Task.CompletedTask;
			}
		}

		private sealed class ProbeSubscribableNoArgs : IAsyncSubscribableNoArgs
		{
			public int SubscriptionCount => 0;

			public void UnsubscribeAll()
			{
			}

			public bool Subscribe(IAsyncSubscriptionNoArgs subscription) => true;

			public bool Unsubscribe(IAsyncSubscriptionNoArgs subscription) => true;

			public LinkedListEnumerable<IAsyncSubscriptionNoArgs> AllSubscriptions =>
				new LinkedListEnumerable<IAsyncSubscriptionNoArgs>(null);
		}

		private sealed class ProbePinger : IAsyncPinger
		{
			public int Published { get; private set; }

			public Task PublishAsync(AsyncExecutionContext asyncContext)
			{
				Published++;

				return Task.CompletedTask;
			}

			public int SubscriptionCount => 0;

			public void UnsubscribeAll()
			{
			}

			public bool Subscribe(IAsyncSubscriptionNoArgs subscription) => true;

			public bool Unsubscribe(IAsyncSubscriptionNoArgs subscription) => true;

			public LinkedListEnumerable<IAsyncSubscriptionNoArgs> AllSubscriptions =>
				new LinkedListEnumerable<IAsyncSubscriptionNoArgs>(null);

			public void Cleanup()
			{
			}

			public void Dispose()
			{
			}
		}

		private sealed class ProbePublisherFactory : IAsyncPublisherFactory
		{
			public IAsyncPinger BuildAsyncPinger() => new ProbePinger();

			public IAsyncBroadcasterSingleArg<T1> BuildAsyncBroadcasterSingleArg<T1>() =>
				throw new NotSupportedException();

			public IAsyncBroadcasterTwoArgs<T1, T2> BuildAsyncBroadcasterTwoArgs<T1, T2>() =>
				throw new NotSupportedException();

			public IAsyncBroadcasterThreeArgs<T1, T2, T3> BuildAsyncBroadcasterThreeArgs<T1, T2, T3>() =>
				throw new NotSupportedException();
		}
	}
}
