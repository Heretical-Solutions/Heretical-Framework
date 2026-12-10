using System;
using System.Reflection;

using HereticalSolutions.BidirectionalMaps.DI;
using HereticalSolutions.BidirectionalMaps.Factories;
using HereticalSolutions.DI;

using NUnit.Framework;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	[TestFixture]
	public class BidirectionalMapsBinderTests
	{
		[Test]
		public void Binder_RegistersSingletonFactory()
		{
			var attribute = typeof(BidirectionalMapsBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("BidirectionalMaps", attribute.Module);
			CollectionAssert.AreEqual(new[] { typeof(IBidirectionalMapFactory) }, attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new BidirectionalMapsBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(
				new[] { typeof(IBidirectionalMapFactory), typeof(BidirectionalMapFactory) },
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
