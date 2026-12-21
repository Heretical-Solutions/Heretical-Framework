using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Messaging.Concurrent;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// MainThreadCommand + dispatcher (T1–T10). Includes regressions for the
	/// historical defects: null lock (T1), wrong-method NRE (T2/T4), stuck
	/// IN_PROGRESS on throw (T3/T5), spin-wait consumption (T4/T9), missing
	/// dispatcher (T7–T10).
	/// </summary>
	public class MainThreadCommandTests
	{
		private const int TIMEOUT_MS = 30000;

		[Test]
		public void T1_BothConstructors_ProduceFullyUsableCommands()
		{
			var syncCommand = new MainThreadCommand(
				() => { });

			var asyncCommand = new MainThreadCommand(
				() => Task.CompletedTask);

			// Regression: an earlier async ctor left the lock null and
			// EVERY member threw. Here every member must work on both
			// commands.
			foreach (var command in new[] { syncCommand, asyncCommand })
			{
				Assert.AreEqual(ECommandStatus.QUEUED, command.Status);
				Assert.IsNull(command.Error);
				Assert.NotNull(command.Completion);
			}

			Assert.IsFalse(syncCommand.Async);
			Assert.IsTrue(asyncCommand.Async);
		}

		[Test]
		public void T2_Execute_TransitionsToDone_DoubleExecuteRejected()
		{
			int invocations = 0;

			var command = new MainThreadCommand(
				() => invocations++);

			command.Execute();

			Assert.AreEqual(1, invocations);
			Assert.AreEqual(ECommandStatus.DONE, command.Status);

			Assert.Throws<InvalidOperationException>(
				() => command.Execute());

			// Async command executed via the sync path is a validation failure.
			var asyncCommand = new MainThreadCommand(
				() => Task.CompletedTask);

			Assert.Throws<InvalidOperationException>(
				() => asyncCommand.Execute());
		}

		[Test]
		public void T3_SyncCommandThrows_Failed_ErrorCaptured_CompletionFaults()
		{
			var failure = new InvalidOperationException("boom");

			// NOTE: must be unambiguously an Action — a bare '() => throw x'
			// lambda is vacuously convertible to BOTH Action and Func<Task>,
			// and overload resolution prefers the non-void return
			// (Func<Task>), silently constructing an ASYNC command.
			Action throwingHandler = () => throw failure;

			var command = new MainThreadCommand(
				throwingHandler);

			Assert.Throws<InvalidOperationException>(
				() => command.Execute());

			// Regression: status stayed IN_PROGRESS forever.
			Assert.AreEqual(ECommandStatus.FAILED, command.Status);
			Assert.AreSame(failure, command.Error);

			// Awaiters see the real exception — no spin, no limbo.
			Assert.ThrowsAsync<InvalidOperationException>(
				async () => await command.Completion);
		}

		[Test]
		public async Task T4_AsyncCommand_ExecuteAsync_Completes_WithoutStatusPolling()
		{
			int invocations = 0;

			var command = new MainThreadCommand(
				async () =>
				{
					await Task.Delay(10);

					invocations++;
				});

			await command.ExecuteAsync(null);

			Assert.AreEqual(1, invocations);
			Assert.AreEqual(ECommandStatus.DONE, command.Status);

			// Completion is awaitable after the fact (no polling anywhere).
			await command.Completion;

			// Sync command executed via the async path is a validation failure.
			var syncCommand = new MainThreadCommand(
				() => { });

			Assert.ThrowsAsync<InvalidOperationException>(
				async () => await syncCommand.ExecuteAsync(null));
		}

		[Test]
		public async Task T5_AsyncCommandThrows_Failed_CompletionFaults()
		{
			var failure = new InvalidOperationException("async boom");

			var command = new MainThreadCommand(
				async () =>
				{
					await Task.Delay(1);

					throw failure;
				});

			// NOTE: no Assert.ThrowsAsync here. ThrowsAsync BLOCKS the main
			// thread until the awaited task completes, while the delegate's
			// continuation is posted to the main thread's
			// SynchronizationContext — on a host that does not pump that
			// context this deadlocks. Await directly instead.
			InvalidOperationException executionError = null;

			try
			{
				await command.ExecuteAsync(null);
			}
			catch (InvalidOperationException exception)
			{
				executionError = exception;
			}

			Assert.AreSame(failure, executionError);

			Assert.AreEqual(ECommandStatus.FAILED, command.Status);
			Assert.AreSame(failure, command.Error);

			InvalidOperationException completionError = null;

			try
			{
				await command.Completion;
			}
			catch (InvalidOperationException exception)
			{
				completionError = exception;
			}

			Assert.AreSame(failure, completionError);
		}

		[Test]
		public void T6_Completion_IsLazy_NoTaskBeforeFirstAccess()
		{
			var command = new MainThreadCommand(
				() => { });

			var field = typeof(MainThreadCommand).GetField(
				"completionSource",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.NotNull(field, "Test expects the lazy TCS field name");
			Assert.IsNull(field.GetValue(command));

			command.Execute();

			// Fire-and-forget: executed without anyone asking for a task —
			// none was created.
			Assert.IsNull(field.GetValue(command));

			var _ = command.Completion;

			Assert.NotNull(field.GetValue(command));
		}

		[Test]
		public void T7_Dispatcher_FifoPump_Count_ReEnqueueWithoutDeadlock()
		{
			var dispatcher = new MainThreadCommandDispatcher();

			var order = new List<int>();

			dispatcher.Enqueue(
				new MainThreadCommand(
					() =>
					{
						order.Add(1);

						// Re-enqueue from within execution: lands after the
						// current snapshot — executed on the next pump.
						dispatcher.Enqueue(
							new MainThreadCommand(
								() => order.Add(4)));
					}));

			dispatcher.Enqueue(
				new MainThreadCommand(
					() => order.Add(2)));

			dispatcher.Enqueue(
				new MainThreadCommand(
					() => order.Add(3)));

			Assert.AreEqual(3, dispatcher.PendingCount);

			int executed = dispatcher.Pump();

			Assert.AreEqual(3, executed);

			CollectionAssert.AreEqual(
				new[] { 1, 2, 3 },
				order);

			Assert.AreEqual(1, dispatcher.PendingCount);

			dispatcher.Pump();

			CollectionAssert.AreEqual(
				new[] { 1, 2, 3, 4 },
				order);
		}

		[Test]
		public void T8_Dispatcher_Bounded_EnqueueFalseWhenFull_AcceptsAfterPump()
		{
			var dispatcher = new MainThreadCommandDispatcher(
				capacity: 2);

			Assert.IsTrue(
				dispatcher.Enqueue(
					new MainThreadCommand(() => { })));

			Assert.IsTrue(
				dispatcher.Enqueue(
					new MainThreadCommand(() => { })));

			Assert.IsFalse(
				dispatcher.Enqueue(
					new MainThreadCommand(() => { })));

			dispatcher.Pump();

			Assert.IsTrue(
				dispatcher.Enqueue(
					new MainThreadCommand(() => { })));
		}

		[Test]
		public void T9_CrossThreadHammer_AllCommandsExecutedExactlyOnce_AllCompletionsObserved()
		{
			const int PRODUCERS = 4;
			const int COMMANDS_PER_PRODUCER = 100;

			var dispatcher = new MainThreadCommandDispatcher(
				capacity: 64);

			int executedTotal = 0;

			var completions = new List<Task>(
				PRODUCERS * COMMANDS_PER_PRODUCER);

			Task[] producers = new Task[PRODUCERS];

			for (int p = 0; p < PRODUCERS; p++)
			{
				producers[p] = Task.Run(
					() =>
					{
						for (int j = 0; j < COMMANDS_PER_PRODUCER; j++)
						{
							var command = new MainThreadCommand(
								() => Interlocked.Increment(ref executedTotal));

							// Backpressure: retry until accepted.
							while (!dispatcher.Enqueue(command))
							{
								Thread.Yield();
							}

							lock (completions)
							{
								completions.Add(command.Completion);
							}
						}
					});
			}

			// Consumer pumps until every command is executed.
			var consumer = Task.Run(
				() =>
				{
					while (Volatile.Read(ref executedTotal)
						< PRODUCERS * COMMANDS_PER_PRODUCER)
					{
						dispatcher.Pump();

						Thread.Yield();
					}
				});

			Assert.IsTrue(
				Task.WaitAll(producers, TIMEOUT_MS),
				"Producers deadlocked");

			Assert.IsTrue(
				consumer.Wait(TIMEOUT_MS),
				"Consumer deadlocked");

			Assert.AreEqual(
				PRODUCERS * COMMANDS_PER_PRODUCER,
				executedTotal);

			// Every completion observed DONE via await — no Task.Yield spin
			// on Status anywhere (the old consumption pattern).
			Assert.IsTrue(
				Task.WhenAll(completions).Wait(TIMEOUT_MS),
				"Not all completions finished");

			foreach (var completion in completions)
			{
				Assert.IsTrue(completion.IsCompletedSuccessfully);
			}
		}

		[Test]
		public async Task T10_PumpAsync_AwaitsAsyncCommandsInOrder()
		{
			var dispatcher = new MainThreadCommandDispatcher();

			var order = new List<string>();

			dispatcher.Enqueue(
				new MainThreadCommand(
					() => order.Add("s1")));

			dispatcher.Enqueue(
				new MainThreadCommand(
					async () =>
					{
						await Task.Delay(20);

						order.Add("a1");
					}));

			dispatcher.Enqueue(
				new MainThreadCommand(
					() => order.Add("s2")));

			int executed = await dispatcher.PumpAsync(null);

			Assert.AreEqual(3, executed);

			CollectionAssert.AreEqual(
				new[] { "s1", "a1", "s2" },
				order);
		}
	}
}
