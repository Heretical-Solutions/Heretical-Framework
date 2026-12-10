using System;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.Readline.DI;

using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class ReadlineBinderTests
	{
		[Test]
		public void Binder_RegistersSingletonCommandRegistry()
		{
			var attribute = typeof(ReadlineBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("Readline", attribute.Module);
			CollectionAssert.AreEqual(new[] { typeof(ICommandRegistry) }, attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new ReadlineBinder().Bind(container);
			var proxy = (ContainerProxy)container;

			Assert.AreEqual(
				new[] { typeof(ICommandRegistry), typeof(CommandRegistry) },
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
