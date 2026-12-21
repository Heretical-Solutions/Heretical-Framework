using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Configurable.Factories;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Configurable.Tests
{
	/// <summary>
	/// Behavioural tests for the configurable pool factories and pools:
	/// initial allocation through the allocation context, grow-on-empty pop,
	/// capacity accounting through resize, cleanup/dispose cascades, and the
	/// packed-array push protocol with its logger-reported error paths.
	/// </summary>
	[TestFixture]
	public class ConfigurablePoolTests
	{
		#region Test doubles

		/// <summary>
		/// Minimal recording <see cref="ILogger"/>: captures error text so the
		/// packed-array push guard paths can be asserted.
		/// </summary>
		private sealed class RecordingLogger
			: ILogger
		{
			public readonly List<string> Errors = new List<string>();

			public void Log(
				string message)
			{
			}

			public void LogWarning(
				string message)
			{
			}

			public void LogError(
				string message)
			{
				Errors.Add(message);
			}

			public string FormatException(
				string message)
			{
				return message;
			}

			public ILogStatement Prepare()
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare(
				Type sourceType)
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare<TSource>()
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare(
				Type sourceType,
				ESeverity severity)
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare<TSource>(
				ESeverity severity)
			{
				return new RecordingStatement(this);
			}
		}

		private sealed class RecordingStatement
			: ILogStatement
		{
			private readonly RecordingLogger owner;

			public RecordingStatement(
				RecordingLogger owner)
			{
				this.owner = owner;
			}

			public bool IsActive => true;

			public ILogStatement SetSeverity(
				ESeverity severity)
			{
				return this;
			}

			public ILogStatement SetSource(
				Type sourceType)
			{
				return this;
			}

			public ILogStatement SetSource<TSource>()
			{
				return this;
			}

			public ILogStatement SetSource(
				string sourceName)
			{
				return this;
			}

			public ILogStatement AddStackTrace()
			{
				return this;
			}

			public ILogStatement AddMetadata(
				string key,
				object value)
			{
				return this;
			}

			public void Log(
				string message)
			{
			}

			public void Log(
				string message,
				object[] arguments)
			{
			}

			public void LogWarning(
				string message)
			{
			}

			public void LogWarning(
				string message,
				object[] arguments)
			{
			}

			public void LogError(
				string message)
			{
				owner.Errors.Add(message);
			}

			public void LogError(
				string message,
				object[] arguments)
			{
				owner.Errors.Add(message);
			}

			public string FormatException(
				string message)
			{
				return message;
			}
		}

		private sealed class RecordingResolver
			: ILoggerResolver
		{
			public readonly RecordingLogger Logger = new RecordingLogger();

			public ILogger GetDefaultLogger()
			{
				return Logger;
			}

			public ILogger GetLogger<TLogSource>()
			{
				return Logger;
			}

			public ILogger GetLogger(
				Type logSourceType)
			{
				return Logger;
			}
		}

		/// <summary>
		/// Counts allocations and records each allocated element, so the
		/// allocation-callback path and the exact allocation counts can be
		/// asserted.
		/// </summary>
		private sealed class RecordingCallback
			: IAllocationCallback<int>
		{
			public readonly List<int> Allocated = new List<int>();

			public void OnAllocated(
				int instance)
			{
				Allocated.Add(instance);
			}
		}

		/// <summary>
		/// Implements <see cref="ICleanuppable"/> to observe the cleanup cascade.
		/// </summary>
		private sealed class Cleanable
			: ICleanuppable
		{
			public bool Cleaned;

			public void Cleanup()
			{
				Cleaned = true;
			}
		}

		/// <summary>
		/// Implements <see cref="IDisposable"/> to observe the dispose cascade.
		/// </summary>
		private sealed class Disposable
			: IDisposable
		{
			public bool Disposed;

			public void Dispose()
			{
				Disposed = true;
			}
		}

		#endregion

		#region Helpers

		private int counter;

		[SetUp]
		public void SetUp()
		{
			counter = 0;
		}

		private int Allocate() => ++counter;

		private AllocationContext<int> FixedContext(
			EAllocationAmountRule rule,
			int amount,
			IAllocationCallback<int> callback = null)
		{
			return new AllocationContext<int>(
				new AllocationDescriptor
				{
					Rule = rule,
					Amount = amount,
				},
				Allocate,
				callback);
		}

		private AllocationContext<Cleanable> CleanableContext(
			EAllocationAmountRule rule,
			int amount)
		{
			return new AllocationContext<Cleanable>(
				new AllocationDescriptor
				{
					Rule = rule,
					Amount = amount,
				},
				() => new Cleanable());
		}

		private AllocationContext<Disposable> DisposableContext(
			EAllocationAmountRule rule,
			int amount)
		{
			return new AllocationContext<Disposable>(
				new AllocationDescriptor
				{
					Rule = rule,
					Amount = amount,
				},
				() => new Disposable());
		}

		#endregion

		#region Stack pool

		[Test]
		public void StackFactory_InitialAllocation_PushesInOrderAndInvokesCallback()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableStackPoolFactory(null);

			var pool = factory.BuildConfigurableStackPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			Assert.AreEqual(3, callback.Allocated.Count);
			// Stack pushes 1,2,3 in order; pops come back LIFO: 3,2,1.
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(1, pool.Pop());
		}

		[Test]
		public void StackPool_EmptyPop_GrowsThroughAdditionalContext()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableStackPoolFactory(null);

			var pool = factory.BuildConfigurableStackPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 4, callback));

			Assert.AreEqual(2, callback.Allocated.Count);

			pool.Pop();
			pool.Pop();

			// The next pop finds the pool empty and grows it by 4 first.
			// AddPredefined(4) pushes 3,4,5,6; the stack front is 6.
			int grown = pool.Pop();

			Assert.AreEqual(6, callback.Allocated.Count);
			Assert.AreEqual(6, grown);

			// The four added elements plus the one popped leave three.
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void StackPool_TryPop_DoesNotGrowWhenEmpty()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableStackPoolFactory(null);

			var pool = factory.BuildConfigurableStackPool<int>(
				FixedContext(EAllocationAmountRule.ZERO, 0),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 4));

			Assert.IsFalse(pool.TryPop(out int element));
			Assert.AreEqual(0, element);
			Assert.AreEqual(0, callback.Allocated.Count);
		}

		[Test]
		public void StackPool_ResizeWithExplicitContext_GrowsStorage()
		{
			var factory = new ConfigurableStackPoolFactory(null);
			var stack = new Stack<int>();
			var pool = new ConfigurableStackPool<int>(
				stack,
				FixedContext(EAllocationAmountRule.ZERO, 0),
				factory);

			Assert.IsFalse(pool.TryPop(out _));

			pool.Resize(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 5));

			Assert.AreEqual(5, stack.Count);
			Assert.IsTrue(pool.TryPop(out _));
		}

		[Test]
		public void StackPool_Cleanup_CleansElementsAndEmptiesPool()
		{
			var factory = new ConfigurableStackPoolFactory(null);
			var first = new Cleanable();
			var second = new Cleanable();
			var context = new AllocationContext<Cleanable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Cleanable());
			var pool = new ConfigurableStackPool<Cleanable>(
				new Stack<Cleanable>(new[] { first, second }),
				context,
				factory);

			pool.Cleanup();

			Assert.IsTrue(first.Cleaned);
			Assert.IsTrue(second.Cleaned);
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void StackPool_Dispose_DisposesElementsAndEmptiesPool()
		{
			var factory = new ConfigurableStackPoolFactory(null);
			var first = new Disposable();
			var second = new Disposable();
			var context = new AllocationContext<Disposable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Disposable());
			var pool = new ConfigurableStackPool<Disposable>(
				new Stack<Disposable>(new[] { first, second }),
				context,
				factory);

			pool.Dispose();

			Assert.IsTrue(first.Disposed);
			Assert.IsTrue(second.Disposed);
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void StackPool_PopWithArguments_DelegatesToPlainPop()
		{
			var factory = new ConfigurableStackPoolFactory(null);

			var pool = factory.BuildConfigurableStackPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1));

			// Pop(args) forwards to the plain pop: LIFO order 2 then 1.
			Assert.AreEqual(2, pool.Pop(new IPoolPopArgument[] { null }));
			Assert.AreEqual(1, pool.Pop(null));
		}

		#endregion

		#region Queue pool

		[Test]
		public void QueueFactory_InitialAllocation_PopsInFifoOrder()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableQueuePoolFactory(null);

			var pool = factory.BuildConfigurableQueuePool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			Assert.AreEqual(1, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(3, callback.Allocated.Count);
		}

		[Test]
		public void QueuePool_EmptyPop_GrowsThroughAdditionalContext()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableQueuePoolFactory(null);

			var pool = factory.BuildConfigurableQueuePool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback));

			Assert.AreEqual(1, pool.Pop());

			// Empty: grows by 3 (elements 2,3,4), then pops 2.
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(4, callback.Allocated.Count);
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(4, pool.Pop());
		}

		[Test]
		public void QueuePool_TryPop_DoesNotGrowWhenEmpty()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableQueuePoolFactory(null);

			var pool = factory.BuildConfigurableQueuePool<int>(
				FixedContext(EAllocationAmountRule.ZERO, 0),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 4));

			Assert.IsFalse(pool.TryPop(out int element));
			Assert.AreEqual(0, element);
			Assert.AreEqual(0, callback.Allocated.Count);
		}

		[Test]
		public void QueuePool_ResizeWithExplicitContext_GrowsStorage()
		{
			var factory = new ConfigurableQueuePoolFactory(null);
			var queue = new Queue<int>();
			var pool = new ConfigurableQueuePool<int>(
				queue,
				FixedContext(EAllocationAmountRule.ZERO, 0),
				factory);

			pool.Resize(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2));

			Assert.AreEqual(2, queue.Count);
			Assert.AreEqual(1, pool.Pop());
		}

		[Test]
		public void QueuePool_Cleanup_CleansElementsAndEmptiesPool()
		{
			var factory = new ConfigurableQueuePoolFactory(null);
			var first = new Cleanable();
			var context = new AllocationContext<Cleanable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Cleanable());
			var pool = new ConfigurableQueuePool<Cleanable>(
				new Queue<Cleanable>(new[] { first }),
				context,
				factory);

			pool.Cleanup();

			Assert.IsTrue(first.Cleaned);
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void QueuePool_Dispose_DisposesElementsAndEmptiesPool()
		{
			var factory = new ConfigurableQueuePoolFactory(null);
			var first = new Disposable();
			var context = new AllocationContext<Disposable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Disposable());
			var pool = new ConfigurableQueuePool<Disposable>(
				new Queue<Disposable>(new[] { first }),
				context,
				factory);

			pool.Dispose();

			Assert.IsTrue(first.Disposed);
			Assert.IsFalse(pool.TryPop(out _));
		}

		#endregion

		#region Linked list pool

		[Test]
		public void LinkedListFactory_InitialAllocation_PopsInReversedAllocationOrder()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableLinkedListPoolFactory(null);

			var pool = factory.BuildConfigurableLinkedListPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			// AddFirst pushes 1,2,3; the front is 3.
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(1, pool.Pop());
			Assert.AreEqual(3, callback.Allocated.Count);
		}

		[Test]
		public void LinkedListPool_EmptyPop_GrowsThroughAdditionalContext()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableLinkedListPoolFactory(null);

			var pool = factory.BuildConfigurableLinkedListPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback));

			Assert.AreEqual(1, pool.Pop());

			// Empty: adds 2 then 3 at the front; pop yields 3.
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(3, callback.Allocated.Count);
		}

		[Test]
		public void LinkedListPool_TryPop_DoesNotGrowWhenEmpty()
		{
			var callback = new RecordingCallback();
			var factory = new ConfigurableLinkedListPoolFactory(null);

			var pool = factory.BuildConfigurableLinkedListPool<int>(
				FixedContext(EAllocationAmountRule.ZERO, 0),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 4));

			Assert.IsFalse(pool.TryPop(out int element));
			Assert.AreEqual(0, element);
			Assert.AreEqual(0, callback.Allocated.Count);
		}

		[Test]
		public void LinkedListPool_Push_AddsToFrontAndPopsFirst()
		{
			var factory = new ConfigurableLinkedListPoolFactory(null);

			var pool = factory.BuildConfigurableLinkedListPool<int>(
				FixedContext(EAllocationAmountRule.ZERO, 0),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1));

			pool.Push(10);
			pool.Push(20);

			Assert.AreEqual(20, pool.Pop());
			Assert.AreEqual(10, pool.Pop());
		}

		[Test]
		public void LinkedListPool_ResizeWithExplicitContext_GrowsStorage()
		{
			var factory = new ConfigurableLinkedListPoolFactory(null);
			var list = new LinkedList<int>();
			var pool = new ConfigurableLinkedListPool<int>(
				list,
				FixedContext(EAllocationAmountRule.ZERO, 0),
				factory);

			pool.Resize(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			Assert.AreEqual(3, list.Count);
			Assert.IsTrue(pool.TryPop(out _));
		}

		[Test]
		public void LinkedListPool_Cleanup_CleansElementsAndEmptiesPool()
		{
			var factory = new ConfigurableLinkedListPoolFactory(null);
			var first = new Cleanable();
			var context = new AllocationContext<Cleanable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Cleanable());
			var pool = new ConfigurableLinkedListPool<Cleanable>(
				new LinkedList<Cleanable>(new[] { first }),
				context,
				factory);

			pool.Cleanup();

			Assert.IsTrue(first.Cleaned);
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void LinkedListPool_Dispose_DisposesElementsAndEmptiesPool()
		{
			var factory = new ConfigurableLinkedListPoolFactory(null);
			var first = new Disposable();
			var context = new AllocationContext<Disposable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Disposable());
			var pool = new ConfigurableLinkedListPool<Disposable>(
				new LinkedList<Disposable>(new[] { first }),
				context,
				factory);

			pool.Dispose();

			Assert.IsTrue(first.Disposed);
			Assert.IsFalse(pool.TryPop(out _));
		}

		#endregion

		#region Packed array pool

		[Test]
		public void PackedArrayFactory_InitialAllocation_PopsInAllocationOrder()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			Assert.AreEqual(1, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(3, callback.Allocated.Count);
		}

		[Test]
		public void PackedArrayPool_EmptyPop_GrowsAndPreservesContents()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback));

			Assert.AreEqual(1, pool.Pop());

			// The second element was already allocated but not popped.
			Assert.AreEqual(2, pool.Pop());

			// Now empty: grows by 2 (3,4) and pops 3.
			Assert.AreEqual(3, pool.Pop());
			Assert.AreEqual(4, callback.Allocated.Count);
			Assert.AreEqual(4, pool.Pop());
		}

		[Test]
		public void PackedArrayPool_TryPop_DoesNotGrowWhenExhausted()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 4));

			Assert.IsTrue(pool.TryPop(out int first));
			Assert.AreEqual(1, first);
			Assert.IsFalse(pool.TryPop(out int exhausted));
			Assert.AreEqual(0, exhausted);
			Assert.AreEqual(1, callback.Allocated.Count);
		}

		[Test]
		public void PackedArrayPool_PushInLifoOrder_RewindsAllocation()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			int a = pool.Pop();
			int b = pool.Pop();
			int c = pool.Pop();

			// Pushing in reverse pop order rewinds to the start.
			pool.Push(c);
			pool.Push(b);
			pool.Push(a);

			Assert.AreEqual(a, pool.Pop());
			Assert.AreEqual(b, pool.Pop());
			Assert.AreEqual(c, pool.Pop());
		}

		[Test]
		public void PackedArrayPool_PushWithNoAllocation_LogsErrorAndChangesNothing()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2));

			pool.Push(99);

			Assert.AreEqual(1, resolver.Logger.Errors.Count);
			StringAssert.Contains(
				"ATTEMPT TO PUSH AN ITEM WHEN NO ITEMS ARE ALLOCATED",
				resolver.Logger.Errors[0]);

			// Both elements are still available in order.
			Assert.AreEqual(1, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
		}

		[Test]
		public void PackedArrayPool_PushOfForeignItem_LogsErrorAndChangesNothing()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2));

			pool.Pop();
			pool.Push(99);

			Assert.AreEqual(1, resolver.Logger.Errors.Count);
			StringAssert.Contains(
				"ATTEMPT TO PUSH AN ITEM TO PACKED ARRAY IT DOES NOT BELONG TO",
				resolver.Logger.Errors[0]);

			Assert.AreEqual(2, pool.Pop());
		}

		[Test]
		public void PackedArrayPool_PushOfAlreadyPushedItem_LogsErrorAndChangesNothing()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var pool = factory.BuildConfigurablePackedArrayPool<int>(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3, callback),
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 3));

			int a = pool.Pop();
			int b = pool.Pop();
			int c = pool.Pop();

			pool.Push(c);
			pool.Push(a);

			// a sits below the rewind point; pushing it again is a double push.
			pool.Push(a);

			Assert.AreEqual(1, resolver.Logger.Errors.Count);
			StringAssert.Contains(
				"ATTEMPT TO PUSH AN ALREADY PUSHED ITEM",
				resolver.Logger.Errors[0]);

			// Pushing a twice without an intervening pop is rejected; the
			// rejected push changed nothing. The rewind point sits at index 1
			// (array is [b, a, c], count 1): a pops first, then c.
			Assert.AreEqual(a, pool.Pop());
			Assert.AreEqual(c, pool.Pop());
		}

		[Test]
		public void PackedArrayPool_ResizeWithExplicitContext_GrowsStorage()
		{
			var callback = new RecordingCallback();
			var resolver = new RecordingResolver();
			var factory = new ConfigurablePackedArrayPoolFactory(resolver);

			var contents = new[] { 7, 8 };
			var pool = new ConfigurablePackedArrayPool<int>(
				contents,
				FixedContext(EAllocationAmountRule.ZERO, 0),
				factory,
				resolver.Logger);

			pool.Resize(
				FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 2));

			// Resize returns a NEW backing array; the original reference keeps
			// its old length, so assert through the pool's own pops instead.
			Assert.AreEqual(7, pool.Pop());
			Assert.AreEqual(8, pool.Pop());
			Assert.AreEqual(1, pool.Pop());
			Assert.AreEqual(2, pool.Pop());
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void PackedArrayPool_Cleanup_ResetsAllocationAndCleansElements()
		{
			var factory = new ConfigurablePackedArrayPoolFactory(new RecordingResolver());
			var first = new Cleanable();
			var second = new Cleanable();
			var context = new AllocationContext<Cleanable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Cleanable());
			var contents = new[] { first, second };
			var pool = new ConfigurablePackedArrayPool<Cleanable>(
				contents,
				context,
				factory,
				null);

			pool.Cleanup();

			Assert.IsTrue(first.Cleaned);
			Assert.IsTrue(second.Cleaned);
			// Cleanup does NOT clear the backing array: the slots still hold
			// the cleaned elements and the allocation rewinds, so they pop
			// again from the start instead of growing.
			Assert.AreSame(first, pool.Pop());
			Assert.AreSame(second, pool.Pop());
			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void PackedArrayPool_Dispose_DisposesElementsAndResetsArray()
		{
			var factory = new ConfigurablePackedArrayPoolFactory(new RecordingResolver());
			var first = new Disposable();
			var second = new Disposable();
			var context = new AllocationContext<Disposable>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ZERO,
					Amount = 0,
				},
				() => new Disposable());
			var contents = new[] { first, second };
			var pool = new ConfigurablePackedArrayPool<Disposable>(
				contents,
				context,
				factory,
				null);

			pool.Dispose();

			Assert.IsTrue(first.Disposed);
			Assert.IsTrue(second.Disposed);
			Assert.IsNull(contents[0]);
			Assert.IsNull(contents[1]);
		}

		#endregion

		#region Invalid rules

		[Test]
		public void Factory_InvalidInitialRule_Throws()
		{
			var factory = new ConfigurableStackPoolFactory(null);

			Assert.Throws<ArgumentException>(
				() => factory.BuildConfigurableStackPool<int>(
					FixedContext(EAllocationAmountRule.DOUBLE_AMOUNT, 0),
					FixedContext(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, 1)));
		}

		[Test]
		public void Pool_InvalidAdditionalRule_ThrowsOnGrow()
		{
			var factory = new ConfigurableStackPoolFactory(null);

			var pool = factory.BuildConfigurableStackPool<int>(
				FixedContext(EAllocationAmountRule.ZERO, 0),
				FixedContext(EAllocationAmountRule.ZERO, 0));

			Assert.Throws<ArgumentException>(
				() => pool.Pop());
		}

		[Test]
		public void Factory_InvalidAdditionalRule_ThrowsOnResize()
		{
			var factory = new ConfigurablePackedArrayPoolFactory(new RecordingResolver());

			// DOUBLE_AMOUNT on a zero-capacity container is rejected with a
			// precise ArgumentOutOfRangeException by the amount resolver.
			Assert.Throws<ArgumentOutOfRangeException>(
				() => factory.ResizeConfigurablePackedArrayPool<int>(
					new int[0],
					FixedContext(EAllocationAmountRule.DOUBLE_AMOUNT, 0)));
		}

		#endregion
	}
}