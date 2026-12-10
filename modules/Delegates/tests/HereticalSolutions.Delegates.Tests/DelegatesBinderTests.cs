using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.DI;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.DI;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.DI;

using NUnit.Framework;

namespace HereticalSolutions.Delegates.Tests
{
	[TestFixture]
	public class DelegatesBinderTests
	{
		[Test]
		public void Binder_RegistersAcceptedV2Surface()
		{
			var attribute = typeof(DelegatesBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("Delegates", attribute.Module);
			CollectionAssert.AreEqual(
				new[] { typeof(ObjectPoolsBinder) },
				attribute.Dependencies);
			CollectionAssert.AreEqual(
				new[]
				{
					typeof(ILoggerResolver),
					typeof(INonAllocBagFactory),
					typeof(IPublisherFactory),
					typeof(ISubscriptionFactory)
				},
				attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new DelegatesBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(1, proxy.Instances.Count);
			Assert.AreEqual(typeof(ILoggerResolver), proxy.Instances[0].Service);
			Assert.IsInstanceOf<LoggerResolver>(proxy.Instances[0].Instance);
			Assert.IsNull(
				((ILoggerResolver)proxy.Instances[0].Instance).GetDefaultLogger());

			Assert.AreEqual(1, proxy.Singletons.Count);
			Assert.AreEqual(
				new[] { typeof(INonAllocBagFactory), typeof(NonAllocBagFactory) },
				proxy.Singletons[0]);

			Assert.AreEqual(
				new[] { typeof(IPublisherFactory), typeof(ISubscriptionFactory) },
				proxy.Factories);
		}
	}

	public class ContainerProxy : DispatchProxy
	{
		public List<(Type Service, object Instance)> Instances { get; } = new List<(Type, object)>();

		public List<Type[]> Singletons { get; } = new List<Type[]>();

		public List<Type> Factories { get; } = new List<Type>();

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			if (targetMethod.Name == "RegisterInstance" && targetMethod.GetGenericArguments().Length == 1)
			{
				Instances.Add((targetMethod.GetGenericArguments()[0], args[0]));
				return null;
			}

			if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
			{
				Singletons.Add(targetMethod.GetGenericArguments());
				return null;
			}

			if (targetMethod.Name == "RegisterFactory" && targetMethod.GetGenericArguments().Length == 1)
			{
				Factories.Add(targetMethod.GetGenericArguments()[0]);
				return null;
			}

			throw new NotImplementedException(targetMethod.Name);
		}
	}
}
