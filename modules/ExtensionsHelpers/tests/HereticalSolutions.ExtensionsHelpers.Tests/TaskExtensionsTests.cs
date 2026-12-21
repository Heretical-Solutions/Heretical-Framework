using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class TaskExtensionsTests
	{
		private sealed class Marker
		{
		}

		#region LookForExceptions

		[Test]
		public void LookForExceptions_CompletedTaskIsNoOp()
		{
			bool called = false;

			TaskExtensions.LookForExceptions(
				Task.CompletedTask,
				_ => called = true);

			Assert.IsFalse(called);
		}

		[Test]
		public void LookForExceptions_FaultedTaskBuildsMessage()
		{
			Exception cause = new InvalidOperationException("boom");
			Task faulted = Task.FromException(cause);
			string captured = null;

			TaskExtensions.LookForExceptions(
				faulted,
				message => captured = message);

			Assert.IsNotNull(captured);
			StringAssert.StartsWith(
				"TASK WAS TERMINATED WITH EXCEPTION: ",
				captured);
			StringAssert.Contains("INNER EXCEPTIONS:", captured);
			StringAssert.Contains(
				"-------------------------------------",
				captured);
			StringAssert.Contains(
				cause.ToString(),
				captured);
		}

		[Test]
		public void LookForExceptions_InnerExceptionsAreIncluded()
		{
			Exception inner = new InvalidOperationException("inner");
			Exception outer = new Exception("outer", inner);
			Task faulted = Task.FromException(outer);
			string captured = null;

			TaskExtensions.LookForExceptions(
				faulted,
				message => captured = message);

			StringAssert.Contains(
				outer.ToString(),
				captured);
		}

		[Test]
		public void LookForExceptions_NullActionIsNoOp()
		{
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			Assert.DoesNotThrow(
				() => TaskExtensions.LookForExceptions(faulted, null));
		}

		#endregion

		#region Task exception-logging surface (pinned await-rethrow behavior)

		// The pinned source awaits the task before inspecting it, so for a
		// faulted task the await rethrows and the LookForExceptions call below
		// it is never reached; for a completed task LookForExceptions returns
		// early because the task is not faulted. The tests pin exactly that.

		[Test]
		public void LogExceptionsIfAny_CompletedTaskWritesNothing()
		{
			TextWriter original = Console.Out;
			StringWriter writer = new StringWriter();

			try
			{
				Console.SetOut(writer);

				Task completed = Task.CompletedTask.LogExceptionsIfAny();

				completed.GetAwaiter().GetResult();
			}
			finally
			{
				Console.SetOut(original);
			}

			Assert.AreEqual(string.Empty, writer.ToString());
		}

		[Test]
		public void LogExceptionsIfAny_FaultedTaskRethrowsWithoutLogging()
		{
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			TextWriter original = Console.Out;
			StringWriter writer = new StringWriter();

			try
			{
				Console.SetOut(writer);

				Assert.ThrowsAsync<InvalidOperationException>(
					() => faulted.LogExceptionsIfAny());
			}
			finally
			{
				Console.SetOut(original);
			}

			Assert.AreEqual(string.Empty, writer.ToString());
		}

		[Test]
		public void ThrowExceptionsIfAny_FaultedTaskRethrowsCause()
		{
			Exception cause = new InvalidOperationException("boom");
			Task faulted = Task.FromException(cause);

			// Pinned source behavior: the method awaits the task before its
			// LookForExceptions call, so a faulted task rethrows the unwrapped
			// cause here and the throwing lambda below it is never reached.
			InvalidOperationException thrown = Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.ThrowExceptionsIfAny());

			StringAssert.Contains("boom", thrown.Message);
		}

		[Test]
		public void LogExceptionsIfAnyGeneric_CompletedTaskIsNoOp()
		{
			RecordingLogger logger = new RecordingLogger();

			Task completed = Task.CompletedTask
				.LogExceptionsIfAny<Marker>(logger);

			completed.GetAwaiter().GetResult();

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public void LogExceptionsIfAnyGeneric_FaultedTaskRethrowsWithoutLogging()
		{
			RecordingLogger logger = new RecordingLogger();
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.LogExceptionsIfAny<Marker>(logger));

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public void ThrowExceptionsIfAnyGeneric_FaultedTaskRethrowsWithoutLogging()
		{
			RecordingLogger logger = new RecordingLogger();
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.ThrowExceptionsIfAny<Marker>(logger));

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public void LogExceptionsIfAnyTyped_CompletedTaskIsNoOp()
		{
			RecordingLogger logger = new RecordingLogger();

			Task completed = Task.CompletedTask
				.LogExceptionsIfAny(typeof(Marker), logger);

			completed.GetAwaiter().GetResult();

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public void LogExceptionsIfAnyTyped_FaultedTaskRethrowsWithoutLogging()
		{
			RecordingLogger logger = new RecordingLogger();
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.LogExceptionsIfAny(typeof(Marker), logger));

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public void ThrowExceptionsIfAnyTyped_FaultedTaskRethrowsWithoutLogging()
		{
			RecordingLogger logger = new RecordingLogger();
			Task faulted = Task.FromException(
				new InvalidOperationException("boom"));

			Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.ThrowExceptionsIfAny(typeof(Marker), logger));

			Assert.IsEmpty(logger.Entries);
		}

		[Test]
		public async Task LogExceptionsIfAnyOfT_CompletedTaskReturnsResult()
		{
			int result = await Task
				.FromResult(42)
				.LogExceptionsIfAny();

			Assert.AreEqual(42, result);
		}

		[Test]
		public void LogExceptionsIfAnyOfT_FaultedTaskRethrows()
		{
			Task<int> faulted = Task.FromException<int>(
				new InvalidOperationException("boom"));

			InvalidOperationException thrown = Assert.ThrowsAsync<InvalidOperationException>(
				() => faulted.LogExceptionsIfAny());

			StringAssert.Contains("boom", thrown.Message);
		}

		[Test]
		public async Task ThrowExceptionsIfAnyOfT_CompletedTaskReturnsResult()
		{
			int result = await Task
				.FromResult(42)
				.ThrowExceptionsIfAny();

			Assert.AreEqual(42, result);
		}

		#endregion

		#region RunSync

		[Test]
		public void RunSync_ExecutesTaskSynchronously()
		{
			bool executed = false;

			TaskExtensions.RunSync(() =>
			{
				executed = true;
				return Task.CompletedTask;
			});

			Assert.IsTrue(executed);
		}

		[Test]
		public void RunSyncOfT_ReturnsResult()
		{
			int result = TaskExtensions.RunSync(
				() => Task.FromResult(42));

			Assert.AreEqual(42, result);
		}

		[Test]
		public void RunSync_PropagatesTaskException()
		{
			// Pinned source behavior: the posted callback rethrows the task
			// exception after recording it, and the exception escapes RunSync
			// on the calling thread. The synchronization context is restored
			// here so a leaking context cannot affect later tests.
			SynchronizationContext original = SynchronizationContext.Current;

			try
			{
				Exception escaped = null;

				try
				{
					TaskExtensions.RunSync(() =>
						Task.FromException(
							new InvalidOperationException("boom")));
				}
				catch (Exception exception)
				{
					escaped = exception;
				}

				Assert.IsNotNull(
					escaped,
					"RunSync is pinned to propagate the task exception.");
				StringAssert.Contains(
					"boom",
					escaped.ToString());
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(original);
			}
		}

		#endregion
	}
}