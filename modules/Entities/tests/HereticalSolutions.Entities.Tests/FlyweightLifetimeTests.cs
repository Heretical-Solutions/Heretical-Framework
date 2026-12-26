using System;

using System.Collections.Generic;

using System.Reflection;

using NUnit.Framework;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Record lifetime contracts (LT1–LT14): lease acquire/release, duplicate,
	/// foreign, unissued, underflow, overflow, and stale releases as contract
	/// failures, retirement refusal while leased, generation bump on retirement,
	/// slot reuse after retirement, and stale references staying invalid.
	/// Underflow/overflow/stale-release states are produced through reflection
	/// seams into the operational lease/generation bookkeeping; no production
	/// surface exposes them.
	/// </summary>
	public class FlyweightLifetimeTests
	{
		private const uint MovementId = 1;

		private const string Domain = "TestDomain";

		private IntrinsicRegistry registry;

		private IntrinsicDefinitionId grunt;

		private IntrinsicRef record;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f })
			});
		}

		[Test]
		public void LT1_Lease_AcquireAndRelease()
		{
			var lease = registry.AcquireLease(record);

			Assert.IsTrue(lease.LeaseId > 0);
			Assert.AreEqual(record, lease.Reference);

			lease.Dispose();

			Assert.IsTrue(registry.TryResolve(record, out _));
			Assert.IsTrue(registry.TryRetire(record));
		}

		[Test]
		public void LT2_DuplicateRelease_Throws()
		{
			var lease = registry.AcquireLease(record);
			lease.Dispose();

			Assert.Throws<InvalidOperationException>(() => lease.Dispose());
			Assert.Throws<InvalidOperationException>(() => registry.ReleaseLease(lease));
		}

		[Test]
		public void LT3_ForeignRegistryRelease_Throws()
		{
			var other = new IntrinsicRegistry();
			other.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);

			var lease = registry.AcquireLease(record);

			Assert.Throws<InvalidOperationException>(() => other.ReleaseLease(lease));

			lease.Dispose();
		}

		[Test]
		public void LT4_UnissuedLease_Dispose_Throws()
		{
			Assert.Throws<InvalidOperationException>(() => default(IntrinsicLease).Dispose());
		}

		[Test]
		public void LT5_ReleaseUnderflow_Throws()
		{
			var lease = registry.AcquireLease(record);

			SetLeaseCount(registry, record.Slot, 0);

			Assert.Throws<InvalidOperationException>(() => lease.Dispose());
		}

		[Test]
		public void LT6_AcquireOverflow_Throws()
		{
			SetLeaseCount(registry, record.Slot, int.MaxValue - 1);

			var lease = registry.AcquireLease(record);
			Assert.DoesNotThrow(() => lease.Dispose());

			SetLeaseCount(registry, record.Slot, int.MaxValue);

			Assert.Throws<OverflowException>(() => registry.AcquireLease(record));
		}

		[Test]
		public void LT7_StaleRelease_Throws()
		{
			var lease = registry.AcquireLease(record);

			BumpSlotGeneration(registry, record.Slot);

			Assert.Throws<InvalidOperationException>(() => lease.Dispose());
		}

		[Test]
		public void LT8_Retire_WhileLeased_Refused()
		{
			var lease = registry.AcquireLease(record);

			Assert.IsFalse(registry.TryRetire(record));
			Assert.IsTrue(registry.TryResolve(record, out _));

			lease.Dispose();

			Assert.IsTrue(registry.TryRetire(record));
		}

		[Test]
		public void LT9_Retire_InvalidatesReferences()
		{
			Assert.IsTrue(registry.TryRetire(record));

			Assert.IsFalse(registry.TryResolve(record, out _));
			Assert.Throws<InvalidOperationException>(
				() => registry.GetComponent<FlyweightMovementConfig>(record, MovementId));
			Assert.Throws<InvalidOperationException>(
				() => registry.AcquireLease(record));
			Assert.IsFalse(registry.TryRetire(record));
			Assert.IsFalse(registry.TryResolve(grunt, record.Revision, out _));
		}

		[Test]
		public void LT10_SlotReuseAfterRetirement_GenerationAdvances()
		{
			Assert.IsTrue(registry.TryRetire(record));

			var next = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Warlord"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 9f })
			});

			Assert.AreEqual(record.Slot, next.Slot);
			Assert.AreNotEqual(record.Generation, next.Generation);
			Assert.IsTrue(registry.TryResolve(next, out _));
			Assert.IsFalse(registry.TryResolve(record, out _));

			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(next, MovementId);
			Assert.AreEqual(9f, movement.Speed);
		}

		[Test]
		public void LT11_MultipleLeases_AllReleased_BeforeRetirement()
		{
			var first = registry.AcquireLease(record);
			var second = registry.AcquireLease(record);

			Assert.AreNotEqual(first.LeaseId, second.LeaseId);

			first.Dispose();
			Assert.IsFalse(registry.TryRetire(record));

			second.Dispose();
			Assert.IsTrue(registry.TryRetire(record));
		}

		[Test]
		public void LT12_LeaseOnRetiredReference_Throws()
		{
			Assert.IsTrue(registry.TryRetire(record));

			Assert.Throws<InvalidOperationException>(() => registry.AcquireLease(record));
		}

		[Test]
		public void LT13_RetireOldRevision_KeepsLatestLive()
		{
			var second = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 2f })
			});

			Assert.IsTrue(registry.TryRetire(record));

			Assert.IsFalse(registry.TryResolve(record, out _));
			Assert.IsFalse(registry.TryResolve(grunt, record.Revision, out _));
			Assert.IsTrue(registry.TryResolve(grunt, second.Revision, out _));

			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(second, MovementId);
			Assert.AreEqual(2f, movement.Speed);
		}

		[Test]
		public void LT14_RetireLatest_EndsLiveLineage()
		{
			Assert.IsTrue(registry.TryRetire(record));

			Assert.IsFalse(registry.TryResolve(grunt, record.Revision, out _));
			Assert.Throws<InvalidOperationException>(
				() => registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig())
				}));
		}

		private static void SetLeaseCount(IntrinsicRegistry target, int slot, int value)
		{
			var field = typeof(IntrinsicRegistry).GetField(
				"leaseCounts", BindingFlags.Instance | BindingFlags.NonPublic);

			var counts = (int[])field.GetValue(target);
			counts[slot] = value;
		}

		private static void BumpSlotGeneration(IntrinsicRegistry target, int slot)
		{
			var field = typeof(IntrinsicRegistry).GetField(
				"generations", BindingFlags.Instance | BindingFlags.NonPublic);

			var generations = (uint[])field.GetValue(target);
			generations[slot]++;
		}
	}
}