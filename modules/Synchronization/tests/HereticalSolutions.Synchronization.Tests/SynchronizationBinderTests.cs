using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.Delegates.DI;
using HereticalSolutions.ObjectPools.DI;
using HereticalSolutions.Synchronization.DI;
using HereticalSolutions.Synchronization.Time.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers.Factories;
using HereticalSolutions.Synchronization.Time.Timers.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Synchronization.Tests
{
	[TestFixture]
	public class SynchronizationBinderTests
	{
		[Test]
		public void Binder_RegistersAcceptedV2Surface()
		{
			var attribute = typeof(SynchronizationBinder)
				.GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(20, attribute.Priority);
			Assert.AreEqual("Synchronization", attribute.Module);
			CollectionAssert.AreEqual(
				new[] { typeof(DelegatesBinder), typeof(ObjectPoolsBinder) },
				attribute.Dependencies);
			CollectionAssert.AreEqual(
				new[]
				{
					typeof(TimerFactory),
					typeof(TimeUpdaterFactory),
					typeof(TimerManagerFactory)
				},
				attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();

			new SynchronizationBinder().Bind(container);

			var proxy = (ContainerProxy)container;

			CollectionAssert.AreEqual(
				new[]
				{
					typeof(TimerFactory),
					typeof(TimeUpdaterFactory),
					typeof(TimerManagerFactory)
				},
				proxy.Factories);
		}
	}

	public class ContainerProxy : DispatchProxy
	{
		public List<Type> Factories { get; } = new List<Type>();

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			if (targetMethod.Name == "RegisterFactory" && targetMethod.GetGenericArguments().Length == 1)
			{
				Factories.Add(targetMethod.GetGenericArguments()[0]);

				return null;
			}

			throw new NotImplementedException(targetMethod.Name);
		}
	}
}
