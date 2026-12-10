using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Repositories.DI;

using NUnit.Framework;

namespace HereticalSolutions.Repositories.Tests
{
	[TestFixture]
	public class RepositoriesBinderTests
	{
		[Test]
		public void Binder_RegistersRepositoryFactories()
		{
			var attribute = typeof(RepositoriesBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("Repositories", attribute.Module);
			CollectionAssert.AreEqual(
				new[] { typeof(IRepositoryFactory), typeof(RepositoryFactory) },
				attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new RepositoriesBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(
				new[] { typeof(RepositoryFactory), typeof(IRepositoryFactory) },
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
