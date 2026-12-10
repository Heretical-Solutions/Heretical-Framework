using System;

using NUnit.Framework;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers the full rule/context validity matrix of
	/// <see cref="AllocationDescriptorExtensions"/>.
	/// </summary>
	[TestFixture]
	public class AllocationDescriptorExtensionsTests
	{
		#region Initial allocation

		[Test]
		public void ResolveInitialAmount_ZeroRule_ReturnsZero()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ZERO
			};

			Assert.AreEqual(0, descriptor.ResolveInitialAmount());
		}

		[Test]
		public void ResolveInitialAmount_AddOneRule_ReturnsOne()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_ONE
			};

			Assert.AreEqual(1, descriptor.ResolveInitialAmount());
		}

		[Test]
		public void ResolveInitialAmount_PredefinedAmountRule_ReturnsAmount()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = 5
			};

			Assert.AreEqual(5, descriptor.ResolveInitialAmount());
		}

		[Test]
		public void ResolveInitialAmount_PredefinedZeroAmount_ReturnsZero()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = 0
			};

			Assert.AreEqual(0, descriptor.ResolveInitialAmount());
		}

		[Test]
		public void ResolveInitialAmount_PredefinedNegativeAmount_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = -3
			};

			var exception = Assert.Throws<ArgumentException>(
				() => descriptor.ResolveInitialAmount());

			StringAssert.Contains(
				nameof(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT),
				exception.Message);
		}

		[Test]
		public void ResolveInitialAmount_DoubleAmountRule_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.DOUBLE_AMOUNT
			};

			var exception = Assert.Throws<ArgumentException>(
				() => descriptor.ResolveInitialAmount());

			StringAssert.Contains(
				nameof(EAllocationAmountRule.DOUBLE_AMOUNT),
				exception.Message);
		}

		[Test]
		public void ResolveInitialAmount_UnknownRule_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = (EAllocationAmountRule)999
			};

			Assert.Throws<ArgumentException>(
				() => descriptor.ResolveInitialAmount());
		}

		#endregion

		#region Additional allocation

		[Test]
		public void ResolveAdditionalAmount_AddOneRule_ReturnsOne()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_ONE
			};

			Assert.AreEqual(1, descriptor.ResolveAdditionalAmount(8));
		}

		[Test]
		public void ResolveAdditionalAmount_DoubleAmountRule_ReturnsCurrentCapacity()
		{
			// Doubling the total: 8 + 8 = 16 in total.
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.DOUBLE_AMOUNT
			};

			Assert.AreEqual(8, descriptor.ResolveAdditionalAmount(8));
		}

		[Test]
		public void ResolveAdditionalAmount_DoubleAmountRuleWithZeroCapacity_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.DOUBLE_AMOUNT
			};

			Assert.Throws<ArgumentOutOfRangeException>(
				() => descriptor.ResolveAdditionalAmount(0));
		}

		[Test]
		public void ResolveAdditionalAmount_PredefinedAmountRule_ReturnsAmount()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = 5
			};

			Assert.AreEqual(5, descriptor.ResolveAdditionalAmount(8));
		}

		[Test]
		public void ResolveAdditionalAmount_PredefinedZeroAmount_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = 0
			};

			Assert.Throws<ArgumentException>(
				() => descriptor.ResolveAdditionalAmount(8));
		}

		[Test]
		public void ResolveAdditionalAmount_PredefinedNegativeAmount_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = -3
			};

			var exception = Assert.Throws<ArgumentException>(
				() => descriptor.ResolveAdditionalAmount(8));

			StringAssert.Contains(
				nameof(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT),
				exception.Message);
		}

		[Test]
		public void ResolveAdditionalAmount_ZeroRule_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ZERO
			};

			var exception = Assert.Throws<ArgumentException>(
				() => descriptor.ResolveAdditionalAmount(8));

			StringAssert.Contains(
				nameof(EAllocationAmountRule.ZERO),
				exception.Message);
		}

		[Test]
		public void ResolveAdditionalAmount_NegativeCapacity_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_ONE
			};

			Assert.Throws<ArgumentOutOfRangeException>(
				() => descriptor.ResolveAdditionalAmount(-1));
		}

		[Test]
		public void ResolveAdditionalAmount_UnknownRule_Throws()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = (EAllocationAmountRule)999
			};

			Assert.Throws<ArgumentException>(
				() => descriptor.ResolveAdditionalAmount(8));
		}

		#endregion
	}
}
