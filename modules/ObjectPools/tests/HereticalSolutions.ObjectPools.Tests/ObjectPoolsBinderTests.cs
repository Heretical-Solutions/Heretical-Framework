using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.DI;
using HereticalSolutions.ObjectPools.Factories;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	[TestFixture]
	public class ObjectPoolsBinderTests
	{
		[Test]
		public void Binder_RegistersPoolFactories()
		{
			var attribute = typeof(ObjectPoolsBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(20, attribute.Priority);
			Assert.AreEqual("ObjectPools", attribute.Module);
			CollectionAssert.AreEqual(
				new[] { typeof(IPoolCoreFactory), typeof(IPoolStorageFactory), typeof(IPoolLeaseFactory) },
				attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new ObjectPoolsBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(2, proxy.Singletons.Count);
			Assert.AreEqual(
				new[] { typeof(IPoolCoreFactory), typeof(PoolCoreFactory) },
				proxy.Singletons[0]);
			Assert.AreEqual(
				new[] { typeof(IPoolStorageFactory), typeof(PoolStorageFactory) },
				proxy.Singletons[1]);

			Assert.AreEqual(1, proxy.Instances.Count);
			Assert.AreEqual(typeof(IPoolLeaseFactory), proxy.Instances[0].Service);
			Assert.AreSame(PoolLeaseFactory.Instance, proxy.Instances[0].Instance);
		}
	}

	public class ContainerProxy : DispatchProxy
	{
		public List<Type[]> Singletons { get; } = new List<Type[]>();

		public List<(Type Service, object Instance)> Instances { get; } = new List<(Type, object)>();

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
			{
				Singletons.Add(targetMethod.GetGenericArguments());
				return null;
			}

			if (targetMethod.Name == "RegisterInstance" && targetMethod.GetGenericArguments().Length == 1)
			{
				Instances.Add((targetMethod.GetGenericArguments()[0], args[0]));
				return null;
			}

			throw new NotImplementedException(targetMethod.Name);
		}
	}
}
