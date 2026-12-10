using System;
using System.Threading;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

using NUnit.Framework;

namespace HereticalSolutions.Asynchronous.Tests
{
	[TestFixture]
	public class AsyncExecutionContextTests
	{
		[Test]
		public void Constructor_DefaultsToEmptyOptionalFields()
		{
			var context = new AsyncExecutionContext();

			Assert.AreEqual(CancellationToken.None, context.CancellationToken);
			Assert.IsNull(context.Progress);
			Assert.IsNull(context.ProgressLogger);
		}

		[Test]
		public void Fields_PreserveAssignedValues()
		{
			using var cancellationSource = new CancellationTokenSource();
			IProgress<float> progress = new Progress<float>();
			ILogger logger = null;

			var context = new AsyncExecutionContext
			{
				CancellationToken = cancellationSource.Token,
				Progress = progress,
				ProgressLogger = logger,
			};

			Assert.AreEqual(cancellationSource.Token, context.CancellationToken);
			Assert.AreSame(progress, context.Progress);
			Assert.AreSame(logger, context.ProgressLogger);

			cancellationSource.Cancel();
			Assert.IsTrue(context.CancellationToken.IsCancellationRequested);
		}
	}
}
