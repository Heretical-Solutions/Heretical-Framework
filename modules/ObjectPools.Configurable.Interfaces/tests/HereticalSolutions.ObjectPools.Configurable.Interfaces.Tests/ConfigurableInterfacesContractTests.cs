using System;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Configurable.Interfaces.Tests
{
	/// <summary>
	/// Contract-shape tests for the ObjectPools.Configurable.Interfaces
	/// package. The package ships one contract; these tests pin its identity,
	/// shape, and generic form so a future accidental redesign fails loudly.
	/// </summary>
	[TestFixture]
	public class ConfigurableInterfacesContractTests
	{
		[Test]
		public void IAllocationContextResizable_IsAnInterface()
		{
			Assert.IsTrue(
				typeof(IAllocationContextResizable<>).IsInterface);
		}

		[Test]
		public void IAllocationContextResizable_IsGenericWithOneParameter()
		{
			Type type = typeof(IAllocationContextResizable<>);

			Assert.AreEqual(1, type.GetGenericArguments().Length);
		}

		[Test]
		public void IAllocationContextResizable_DeclaresExactlyOneResizeMethod()
		{
			var methods = typeof(IAllocationContextResizable<>)
				.GetMethods();

			Assert.AreEqual(1, methods.Length);

			Assert.AreEqual("Resize", methods[0].Name);
		}

		[Test]
		public void Resize_TakesOneAllocationContextParameter()
		{
			var method = typeof(IAllocationContextResizable<>)
				.GetMethod("Resize");

			var parameters = method.GetParameters();

			Assert.AreEqual(1, parameters.Length);

			Type parameterType = parameters[0].ParameterType;

			Assert.IsTrue(parameterType.IsGenericType);
			Assert.AreEqual(
				typeof(global::HereticalSolutions.Allocations.IAllocationContext<>),
				parameterType.GetGenericTypeDefinition());
		}

		[Test]
		public void Resize_ReturnsVoid()
		{
			var method = typeof(IAllocationContextResizable<>)
				.GetMethod("Resize");

			Assert.AreEqual(typeof(void), method.ReturnType);
		}
	}
}