using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.UUID.Generation.Factories;

using NUnit.Framework;

namespace HereticalSolutions.UUID.Generation.Tests
{
	[TestFixture]
	public class UUIDAllocationTests
	{
		[Test]
		public void GuidAllocation_AllocatesUniqueValuesAndSupportsFree()
		{
			var controller = new GUIDAllocationController(new HashSet<Guid>());

			Assert.IsTrue(controller.AllocateUUID(out var first));
			Assert.IsTrue(controller.AllocateUUID(out var second));
			Assert.AreNotEqual(Guid.Empty, first);
			Assert.AreNotEqual(first, second);
			Assert.IsTrue(controller.ValidateUUID(first));
			Assert.IsTrue(controller.IsAllocated(first));
			Assert.IsFalse(controller.ValidateUUID(Guid.Empty));
			Assert.IsTrue(controller.FreeUUID(first));
			Assert.IsFalse(controller.IsAllocated(first));
			Assert.IsFalse(controller.FreeUUID(first));
			Assert.AreNotEqual(Guid.Empty, GUIDAllocationController.AllocateGUIDStatic());
		}

		[Test]
		public void ByteAllocation_AllocatesSequentiallyAndReusesFreedIDs()
		{
			var controller = new ByteUUIDAllocationController(new Queue<byte>(), null);

			Assert.IsTrue(controller.AllocateUUID(out var first));
			Assert.IsTrue(controller.AllocateUUID(out var second));
			Assert.AreEqual(1, first);
			Assert.AreEqual(2, second);
			Assert.IsTrue(controller.IsAllocated(first));
			Assert.IsTrue(controller.FreeUUID(first));
			Assert.IsFalse(controller.IsAllocated(first));
			Assert.IsFalse(controller.FreeUUID(first));
			Assert.IsTrue(controller.AllocateUUID(out var reused));
			Assert.AreEqual(first, reused);
			Assert.IsFalse(controller.ValidateUUID(0));
		}

		[Test]
		public void ByteAllocation_ExhaustionReturnsInvalidWithoutThrowingWhenLoggerIsNull()
		{
			var controller = new ByteUUIDAllocationController(new Queue<byte>(), null);

			for (int value = 1; value <= byte.MaxValue; value++)
			{
				Assert.IsTrue(controller.AllocateUUID(out _));
			}

			Assert.IsFalse(controller.AllocateUUID(out var exhausted));
			Assert.AreEqual(ByteUUIDAllocationController.INVALID_VALUE, exhausted);
		}

		[Test]
		public void UShortAllocation_ExhaustionReturnsInvalidWithoutThrowingWhenLoggerIsNull()
		{
			var controller = new UShortUUIDAllocationController(new Queue<ushort>(), null);

			for (int value = 1; value <= ushort.MaxValue; value++)
			{
				Assert.IsTrue(controller.AllocateUUID(out _));
			}

			Assert.IsFalse(controller.AllocateUUID(out var exhausted));
			Assert.AreEqual(UShortUUIDAllocationController.INVALID_VALUE, exhausted);
		}

		[Test]
		public void UShortAllocation_AllocatesAndReusesFreedIDs()
		{
			var controller = new UShortUUIDAllocationController(new Queue<ushort>(), null);

			Assert.IsTrue(controller.AllocateUUID(out var first));
			Assert.IsTrue(controller.AllocateUUID(out var second));
			Assert.AreEqual(1, first);
			Assert.AreEqual(2, second);
			Assert.IsTrue(controller.IsAllocated(first));
			Assert.IsTrue(controller.FreeUUID(first));
			Assert.IsFalse(controller.IsAllocated(first));
			Assert.IsTrue(controller.AllocateUUID(out var reused));
			Assert.AreEqual(first, reused);
			Assert.IsFalse(controller.ValidateUUID(0));
		}

		[Test]
		public void Factory_BuildsTypedControllersAndSupportsNullResolver()
		{
			var factory = new UUIDAllocationFactory(null);

			Assert.IsNotNull(factory.BuildByteUUIDAllocationController());
			Assert.IsNotNull(factory.BuildUShortUUIDAllocationController());
			Assert.IsNotNull(factory.BuildGUIDAllocationController());
			Assert.IsInstanceOf<IUUIDAllocationController<byte>>(factory.BuildAllocationController<byte>());
			Assert.IsInstanceOf<IUUIDAllocationController<ushort>>(factory.BuildAllocationController<ushort>());
			Assert.IsInstanceOf<IUUIDAllocationController<Guid>>(factory.BuildAllocationController<Guid>());
		}

		[Test]
		public void Factory_UnsupportedType_ThrowsNotSupportedException()
		{
			var factory = new UUIDAllocationFactory(null);

			Assert.Throws<NotSupportedException>(() => factory.BuildAllocationController<uint>());
		}
	}
}
