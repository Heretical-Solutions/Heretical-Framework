using System;

using NUnit.Framework;

using HereticalSolutions.Allocations.Factories;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers the <see cref="AllocationDelegates"/> adapter library, including
	/// method-group conversion usage.
	/// </summary>
	[TestFixture]
	public class AllocationDelegatesTests
	{
		private interface ISample
		{
		}

		private class Sample
			: ISample
		{
		}

		private class SampleWithCtorArgument
		{
			public readonly string Value;

			public SampleWithCtorArgument(
				string value)
			{
				Value = value;
			}
		}

		[Test]
		public void NullAllocationDelegate_ReturnsDefault()
		{
			Func<Sample> allocationDelegate =
				AllocationDelegates.NullAllocationDelegate<Sample>;

			Assert.IsNull(allocationDelegate());
		}

		[Test]
		public void InstanceAllocationDelegate_ReturnsSuppliedInstance()
		{
			var instance = new Sample();

			Func<Sample> allocationDelegate =
				() => AllocationDelegates.InstanceAllocationDelegate(instance);

			Assert.AreSame(instance, allocationDelegate());
		}

		[Test]
		public void FuncAllocationDelegate_InvokesSuppliedDelegate()
		{
			var instance = new Sample();

			Func<Sample> allocationDelegate =
				() => AllocationDelegates.FuncAllocationDelegate(
					(Func<Sample>)(() => instance));

			Assert.AreSame(instance, allocationDelegate());
		}

		[Test]
		public void FuncAllocationDelegate_NullDelegate_ReturnsDefault()
		{
			var result = AllocationDelegates.FuncAllocationDelegate(
				(Func<Sample>)null);

			Assert.IsNull(result);
		}

		[Test]
		public void FuncAllocationDelegate_TwoTypeGeneric_ConvertsResult()
		{
			var instance = new Sample();

			ISample result =
				AllocationDelegates.FuncAllocationDelegate<ISample, Sample>(
					() => instance);

			Assert.AreSame(instance, result);
		}

		[Test]
		public void ActivatorAllocationDelegate_CreatesInstance()
		{
			Func<Sample> allocationDelegate =
				AllocationDelegates.ActivatorAllocationDelegate<Sample>;

			var result = allocationDelegate();

			Assert.IsNotNull(result);

			Assert.IsInstanceOf<Sample>(result);
		}

		[Test]
		public void ActivatorAllocationDelegate_TwoTypeGeneric_ReturnsConcreteAsInterface()
		{
			Func<ISample> allocationDelegate =
				AllocationDelegates.ActivatorAllocationDelegate<ISample, Sample>;

			var result = allocationDelegate();

			Assert.IsInstanceOf<Sample>(result);
		}

		[Test]
		public void ActivatorAllocationDelegate_ByType_CreatesInstance()
		{
			var result = AllocationDelegates.ActivatorAllocationDelegate(
				typeof(Sample));

			Assert.IsInstanceOf<Sample>(result);
		}

		[Test]
		public void ActivatorAllocationDelegate_WithArguments_PassesThemToCtor()
		{
			var result = AllocationDelegates.ActivatorAllocationDelegate<SampleWithCtorArgument>(
				new object[] { "hello" });

			Assert.AreEqual("hello", result.Value);
		}

		[Test]
		public void ActivatorAllocationDelegate_TwoTypeGenericWithArguments_PassesThemToCtor()
		{
			var result = AllocationDelegates.ActivatorAllocationDelegate<object, SampleWithCtorArgument>(
				new object[] { "hello" });

			Assert.AreEqual("hello", ((SampleWithCtorArgument)result).Value);
		}

		[Test]
		public void ActivatorAllocationDelegate_ByTypeWithArguments_PassesThemToCtor()
		{
			var result = AllocationDelegates.ActivatorAllocationDelegate(
				typeof(SampleWithCtorArgument),
				new object[] { "hello" });

			Assert.AreEqual("hello", ((SampleWithCtorArgument)result).Value);
		}
	}
}
