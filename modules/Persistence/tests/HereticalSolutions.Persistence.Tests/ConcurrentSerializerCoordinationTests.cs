using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Coordination regressions for <see cref="ConcurrentSerializer"/>: every
	/// verb of the decorated serializer must run under the shared semaphore, and
	/// the command stack must be usable and coordinated through the decorator.
	/// The probe medium records the shared semaphore's free count from inside its
	/// own lifecycle methods, which is a race-free observation because the tests
	/// touch one medium at a time.
	/// </summary>
	[TestFixture]
	public class ConcurrentSerializerCoordinationTests
	{
		private HereticalSolutions.Persistence.Factories.PersistenceFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new HereticalSolutions.Persistence.Factories.PersistenceFactory(
				new RepositoryFactory(null));
		}

		private (Serializer inner, ConcurrentSerializer concurrent, SemaphoreSlim semaphore) BuildDecorator()
		{
			var inner = factory.BuildSerializer();

			var semaphore = new SemaphoreSlim(1, 1);

			var concurrent = new ConcurrentSerializer(inner, semaphore);

			return (inner, concurrent, semaphore);
		}

		[Test]
		public void MediumControl_HoldsSemaphore()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			probe.ObservedFreeCounts.Clear();

			concurrent.EnsureMediumInitializedForDeserialization();
			concurrent.EnsureMediumFinalizedForDeserialization();
			concurrent.EnsureMediumInitializedForSerialization();
			concurrent.EnsureMediumFinalizedForSerialization();

			Assert.IsNotEmpty(probe.ObservedFreeCounts, "the probe medium was never reached");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"a medium-control verb ran without holding the shared semaphore");
		}

		[Test]
		public void IODestinationControl_HoldsSemaphore()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			probe.ObservedFreeCounts.Clear();

			concurrent.EnsureIODestinationExists();
			concurrent.IODestinationExists();
			concurrent.CreateIODestination();
			concurrent.EraseIODestination();

			Assert.IsNotEmpty(probe.ObservedFreeCounts, "the probe medium was never reached");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"an IO-destination verb ran without holding the shared semaphore");
		}

		[Test]
		public void ReadWriteControl_HoldsSemaphore()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			probe.ObservedFreeCounts.Clear();

			concurrent.InitializeRead();
			concurrent.FinalizeRead();
			concurrent.InitializeWrite();
			concurrent.FinalizeWrite();
			concurrent.InitializeAppend();
			concurrent.FinalizeAppend();
			concurrent.InitializeReadAndWrite();
			concurrent.FinalizeReadAndWrite();

			Assert.IsNotEmpty(probe.ObservedFreeCounts, "the probe medium was never reached");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"a read/write-control verb ran without holding the shared semaphore");
		}

		[Test]
		public void SupportsSimultaneousReadAndWrite_Read_HoldsSemaphore()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			probe.ObservedFreeCounts.Clear();

			bool supported = concurrent.SupportsSimultaneousReadAndWrite;

			Assert.IsTrue(supported);

			Assert.IsNotEmpty(probe.ObservedFreeCounts, "the probe medium was never reached");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"the read/write-control property was read without holding the shared semaphore");
		}

		[Test]
		public void Operation_HoldsSemaphore()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			probe.ObservedFreeCounts.Clear();

			concurrent.Serialize(42);

			Assert.IsNotEmpty(probe.ObservedFreeCounts, "the probe medium was never reached");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"a whole-object operation ran without holding the shared semaphore");
		}

		[Test]
		public void CommandStack_ThroughDecorator_IsCoordinated()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			Assert.IsTrue(
				concurrent is ISerializerWithCommandStackInternal,
				"the decorator must expose the internal command-stack surface so push/pop can be coordinated");

			var stack = (ISerializerWithCommandStackInternal)concurrent;

			concurrent.New().AsMedium(() => probe).Build(concurrent);

			var current = concurrent.CurrentCommand;

			Assert.IsNotNull(current);

			Assert.IsTrue(stack.PopCommand(), "the pushed command must be poppable through the decorator");

			Assert.Throws<InvalidOperationException>(() =>
			{
				var _ = concurrent.CurrentCommand;
			});
		}

		[Test]
		public void NestedScopes_ThroughDecorator_AreBalanced_AndReentrant()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			Assert.IsNotNull(
				concurrent as ISerializerWithCommandStackInternal,
				"the decorator must expose the internal command-stack surface");

			concurrent.New().AsMedium(() => probe).Build(concurrent);

			var outer = concurrent.CurrentCommand;

			using (concurrent.New().AsMedium(() => probe).BuildScoped(concurrent))
			{
				var scoped = concurrent.CurrentCommand;

				Assert.IsNotNull(scoped);

				Assert.AreNotSame(outer, scoped);

				// Reentrancy: a command body calls other decorator verbs.
				concurrent.Serialize(7);

				concurrent.EnsureMediumInitializedForDeserialization();

				Assert.AreSame(scoped, concurrent.CurrentCommand);
			}

			Assert.AreSame(
				outer,
				concurrent.CurrentCommand,
				"the scope pop must restore the previous command without a lost pop");
		}

		[Test]
		public async Task AsyncOperation_HoldsSemaphoreAcrossAwait()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			probe.AsyncWriteEntered = new TaskCompletionSource<bool>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			probe.AsyncWriteGate = new TaskCompletionSource<bool>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			inner.New().AsMedium(() => probe).ToRawObject().Build(inner);

			var asyncContext = new AsyncExecutionContext
			{
				CancellationToken = CancellationToken.None
			};

			var operation = concurrent.SerializeAsync(42, asyncContext);

			await probe.AsyncWriteEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

			Assert.AreEqual(
				0,
				semaphore.CurrentCount,
				"the semaphore must stay held across the asynchronous suspension");

			probe.AsyncWriteGate.SetResult(true);

			Assert.IsTrue(await operation);
		}

		[Test]
		public void Operations_OnDecorator_AreSerialized()
		{
			var (inner, concurrent, semaphore) = BuildDecorator();

			var probe = new CoordinationProbeMedium { SharedSemaphore = semaphore };

			inner.New().AsMedium(() => probe).Build(inner);

			Exception caught = null;

			using (var start = new ManualResetEventSlim(false))
			{
				var thread = new Thread(() =>
				{
					try
					{
						start.Wait();

						for (int i = 0; i < 300; i++)
						{
							concurrent.Serialize(i);
						}
					}
					catch (Exception exception)
					{
						caught = exception;
					}
				});

				thread.Start();

				start.Set();

				for (int i = 0; i < 300; i++)
				{
					concurrent.Serialize(i);
				}

				thread.Join();
			}

			Assert.IsNull(caught, "concurrent operations must not interleave inside the wrapped serializer");

			Assert.That(
				probe.ObservedFreeCounts,
				Is.All.EqualTo(0),
				"a whole-object operation ran without holding the shared semaphore");
		}

		[Test]
		public void SingleThreaded_SerializerBehavior_Unchanged()
		{
			var serializer = factory.BuildSerializer();

			var medium = factory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			Assert.IsTrue(serializer.Serialize(1234));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<int>(out var value));

			Assert.AreEqual(1234, value);
		}

		/// <summary>
		/// Medium that records the shared semaphore's free count whenever one of
		/// its lifecycle methods is invoked, and can suspend an asynchronous write.
		/// </summary>
		private sealed class CoordinationProbeMedium
			: ISerializationMedium,
			  IMediumWithTypeFilter,
			  IAsyncSerializationMedium,
			  IHasReadWriteControl,
			  IHasIODestination
		{
			public SemaphoreSlim SharedSemaphore;

			public readonly List<int> ObservedFreeCounts = new List<int>();

			public TaskCompletionSource<bool> AsyncWriteEntered;

			public TaskCompletionSource<bool> AsyncWriteGate;

			public object LastWritten;

			private void Record()
			{
				if (SharedSemaphore != null)
				{
					ObservedFreeCounts.Add(SharedSemaphore.CurrentCount);
				}
			}

			#region ISerializationMedium

			public bool Read<TValue>(out TValue value)
			{
				value = default;

				return true;
			}

			public bool Read(Type valueType, out object valueObject)
			{
				valueObject = null;

				return true;
			}

			public bool Write<TValue>(TValue value)
			{
				LastWritten = value;

				return true;
			}

			public bool Write(Type valueType, object valueObject)
			{
				LastWritten = valueObject;

				return true;
			}

			public bool Append<TValue>(TValue value)
			{
				LastWritten = value;

				return true;
			}

			public bool Append(Type valueType, object valueObject)
			{
				LastWritten = valueObject;

				return true;
			}

			#endregion

			#region IMediumWithTypeFilter

			public bool AllowsType<TValue>() => true;

			public bool AllowsType(Type valueType) => true;

			#endregion

			#region IAsyncSerializationMedium

			public async Task<bool> WriteAsync<TValue>(
				TValue value,
				AsyncExecutionContext asyncContext)
			{
				LastWritten = value;

				AsyncWriteEntered?.TrySetResult(true);

				if (AsyncWriteGate != null)
				{
					await AsyncWriteGate.Task;
				}

				return true;
			}

			public async Task<bool> WriteAsync(
				Type valueType,
				object valueObject,
				AsyncExecutionContext asyncContext)
			{
				LastWritten = valueObject;

				AsyncWriteEntered?.TrySetResult(true);

				if (AsyncWriteGate != null)
				{
					await AsyncWriteGate.Task;
				}

				return true;
			}

			public Task<(bool, TValue)> ReadAsync<TValue>(AsyncExecutionContext asyncContext)
				=> Task.FromResult((true, default(TValue)));

			public Task<(bool, object)> ReadAsync(Type valueType, AsyncExecutionContext asyncContext)
				=> Task.FromResult((true, (object)null));

			public Task<bool> AppendAsync<TValue>(TValue value, AsyncExecutionContext asyncContext)
				=> Task.FromResult(true);

			public Task<bool> AppendAsync(Type valueType, object valueObject, AsyncExecutionContext asyncContext)
				=> Task.FromResult(true);

			#endregion

			#region IHasReadWriteControl

			public bool SupportsSimultaneousReadAndWrite
			{
				get
				{
					Record();

					return true;
				}
			}

			public void InitializeRead() => Record();

			public void FinalizeRead() => Record();

			public void InitializeWrite() => Record();

			public void FinalizeWrite() => Record();

			public void InitializeAppend() => Record();

			public void FinalizeAppend() => Record();

			public void InitializeReadAndWrite() => Record();

			public void FinalizeReadAndWrite() => Record();

			#endregion

			#region IHasIODestination

			public void EnsureIODestinationExists() => Record();

			public bool IODestinationExists()
			{
				Record();

				return true;
			}

			public void CreateIODestination() => Record();

			public void EraseIODestination() => Record();

			#endregion
		}
	}
}
