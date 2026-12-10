using System;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.Collections.Factories;
using HereticalSolutions.Collections.DI;

using NUnit.Framework;

namespace HereticalSolutions.Collections.Tests
{
	[TestFixture]
	public class CollectionsBinderTests
	{
		[Test]
		public void Binder_RegistersSingletonCollectionFactory()
		{
			var attribute = typeof(CollectionsBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("Collections", attribute.Module);
			CollectionAssert.AreEqual(new[] { typeof(ICollectionFactory) }, attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new CollectionsBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(
				new[] { typeof(ICollectionFactory), typeof(CollectionFactory) },
				proxy.LastRegistrationTypes);
		}
	}

	public class ContainerProxy : DispatchProxy
	{
		public Type[] LastRegistrationTypes { get; private set; }

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
			{
				LastRegistrationTypes = targetMethod.GetGenericArguments();
				return null;
			}

			throw new NotImplementedException(targetMethod.Name);
		}
	}
}
