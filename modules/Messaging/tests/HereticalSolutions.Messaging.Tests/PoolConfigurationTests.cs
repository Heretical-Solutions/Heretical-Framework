using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Pool configuration surface: the framework default amounts and the
	/// allocation-rule validation at registration and first growth.
	/// </summary>
	public class PoolConfigurationTests
	{
		[Test]
		public void DefaultConfiguration_IsEightInitialEightAdditionalPredefined()
		{
			Assert.AreEqual(
				EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				MessagePoolConfiguration.Default.InitialAllocation.Rule);

			Assert.AreEqual(
				8,
				MessagePoolConfiguration.Default.InitialAllocation.Amount);

			Assert.AreEqual(
				EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				MessagePoolConfiguration.Default.AdditionalAllocation.Rule);

			Assert.AreEqual(
				8,
				MessagePoolConfiguration.Default.AdditionalAllocation.Amount);
		}

		[Test]
		public void UnspecifiedConfiguration_PoolsEightInitialThenGrows()
		{
			var bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();

			var instances = new List<TestMessage>();

			// Nothing is sent back: the first 8 pops come from the default
			// initial pool and the 9th from the default growth batch, so
			// all 9 must be distinct instances.
			for (int i = 0; i < 9; i++)
			{
				instances.Add(
					bus.Pop<TestMessage>().Message);
			}

			Assert.AreEqual(9, instances.Count);

			Assert.AreEqual(
				9,
				instances.Distinct().Count());
		}

		[Test]
		public void DoublingInitialRule_ThrowsAtRegistration()
		{
			var bus = BusFixture.CreateBus();

			// DOUBLE_AMOUNT is only valid for additional allocations: the
			// initial amount is resolved (and rule-validated) when the
			// channel is built at registration.
			var configuration = new MessagePoolConfiguration
			{
				InitialAllocation = new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.DOUBLE_AMOUNT,
				},

				AdditionalAllocation =
					MessagePoolConfiguration.Default.AdditionalAllocation,
			};

			Assert.Throws<ArgumentException>(
				() => bus.RegisterMessageType<TestMessage>(
					configuration));
		}

		[Test]
		public void NegativePredefinedInitialAmount_ThrowsAtRegistration()
		{
			var bus = BusFixture.CreateBus();

			var configuration = new MessagePoolConfiguration
			{
				InitialAllocation = new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,

					Amount = -1,
				},

				AdditionalAllocation =
					MessagePoolConfiguration.Default.AdditionalAllocation,
			};

			Assert.Throws<ArgumentException>(
				() => bus.RegisterMessageType<TestMessage>(
					configuration));
		}

		[Test]
		public void ZeroAdditionalRule_ThrowsOnFirstGrowth()
		{
			var bus = BusFixture.CreateBus();

			// The additional amount is only resolved when the pool runs
			// dry. The nonzero additional amount keeps the configuration
			// from normalizing to the default (unset = both amounts zero).
			var configuration = new MessagePoolConfiguration
			{
				InitialAllocation = new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
				},

				AdditionalAllocation = new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,

					Amount = 5,
				},
			};

			bus.RegisterMessageType<TestMessage>(configuration);

			Assert.Throws<ArgumentException>(
				() => bus.Pop<TestMessage>());
		}
	}
}