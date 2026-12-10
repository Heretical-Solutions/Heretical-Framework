using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Bags.DI;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.DI;

using NUnit.Framework;

namespace HereticalSolutions.Bags.Tests
{
	[TestFixture]
	public class BagsBinderTests
	{
		[Test]
		public void Binder_RegistersSingletonBagFactory()
		{
			var attribute = typeof(BagsBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("Bags", attribute.Module);
			CollectionAssert.AreEqual(new[] { typeof(IBagFactory) }, attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new BagsBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(
				new[] { typeof(IBagFactory), typeof(BagFactory) },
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
