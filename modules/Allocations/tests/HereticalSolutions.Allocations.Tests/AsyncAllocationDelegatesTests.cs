using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Allocations.Async.Factories;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers the <see cref="AsyncAllocationDelegates"/> adapter library:
	/// completed-task adapters, the genuinely-async pass-through, and the
	/// offload adapter.
	/// </summary>
	[TestFixture]
	public class AsyncAllocationDelegatesTests
	{
		private interface ISample
		{
		}

		private class Sample
			: ISample
		{
		}

		[Test]
		public void NullAllocationDelegate_ReturnsCompletedTaskWithDefault()
		{
			Func<Task<Sample>> allocationDelegate =
				AsyncAllocationDelegates.NullAllocationDelegate<Sample>;

			var task = allocationDelegate();

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsNull(task.Result);
		}

		[Test]
		public void InstanceAllocationDelegate_ReturnsCompletedTaskWithInstance()
		{
			var instance = new Sample();

			var task = AsyncAllocationDelegates.InstanceAllocationDelegate(
				instance);

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.AreSame(instance, task.Result);
		}

		[Test]
		public void SyncFuncAllocationDelegate_ReturnsCompletedTaskWithResult()
		{
			var instance = new Sample();

			var task = AsyncAllocationDelegates.SyncFuncAllocationDelegate(
				(Func<Sample>)(() => instance));

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.AreSame(instance, task.Result);
		}

		[Test]
		public void SyncFuncAllocationDelegate_NullDelegate_ReturnsCompletedTaskWithDefault()
		{
			var task = AsyncAllocationDelegates.SyncFuncAllocationDelegate(
				(Func<Sample>)null);

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsNull(task.Result);
		}

		[Test]
		public void SyncFuncAllocationDelegate_TwoTypeGeneric_ConvertsResult()
		{
			var instance = new Sample();

			var task = AsyncAllocationDelegates.SyncFuncAllocationDelegate<ISample, Sample>(
				() => instance);

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.AreSame(instance, task.Result);
		}

		[Test]
		public async Task AsyncFuncAllocationDelegate_PassesThroughGenuinelyAsyncDelegate()
		{
			var instance = new Sample();

			bool wasAsync = false;

			Func<Task<Sample>> genuinelyAsyncDelegate = async () =>
			{
				await Task.Delay(1);

				wasAsync = true;

				return instance;
			};

			var task = AsyncAllocationDelegates.AsyncFuncAllocationDelegate(
				genuinelyAsyncDelegate);

			var result = await task;

			Assert.IsTrue(wasAsync);

			Assert.AreSame(instance, result);
		}

		[Test]
		public async Task AsyncFuncAllocationDelegate_NullDelegate_ReturnsDefault()
		{
			var task = AsyncAllocationDelegates.AsyncFuncAllocationDelegate(
				(Func<Task<Sample>>)null);

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsNull(await task);
		}

		[Test]
		public async Task OffloadFuncAllocationDelegate_RunsOffCallingThread()
		{
			int callingThreadId = Thread.CurrentThread.ManagedThreadId;

			int delegateThreadId = -1;

			var result = await AsyncAllocationDelegates.OffloadFuncAllocationDelegate(
				(Func<int>)(() =>
				{
					delegateThreadId = Thread.CurrentThread.ManagedThreadId;

					return 42;
				}));

			Assert.AreEqual(42, result);

			Assert.AreNotEqual(callingThreadId, delegateThreadId);
		}

		[Test]
		public void ActivatorAllocationDelegate_ReturnsCompletedTaskWithInstance()
		{
			Func<Task<Sample>> allocationDelegate =
				AsyncAllocationDelegates.ActivatorAllocationDelegate<Sample>;

			var task = allocationDelegate();

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsInstanceOf<Sample>(task.Result);
		}

		[Test]
		public void ActivatorAllocationDelegate_TwoTypeGeneric_ReturnsConcreteAsInterface()
		{
			Func<Task<ISample>> allocationDelegate =
				AsyncAllocationDelegates.ActivatorAllocationDelegate<ISample, Sample>;

			var task = allocationDelegate();

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsInstanceOf<Sample>(task.Result);
		}

		[Test]
		public void ActivatorAllocationDelegate_ByType_ReturnsCompletedTaskWithInstance()
		{
			var task = AsyncAllocationDelegates.ActivatorAllocationDelegate(
				typeof(Sample));

			Assert.IsTrue(task.IsCompletedSuccessfully);

			Assert.IsInstanceOf<Sample>(task.Result);
		}
	}
}
