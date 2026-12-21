using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Thread safety: markers can be used from multiple threads concurrently
	/// without data corruption.
	/// </summary>
	[TestFixture]
	public class ThreadSafetyTests
	{
		private ProfilerSession session;

		[SetUp]
		public void SetUp()
		{
			session = new ProfilerSession();
		}

		[TearDown]
		public void TearDown()
		{
			session?.Dispose();
		}

		[Test]
		public void SameMarker_MultipleThreads_AggregatesCorrectly()
		{
			var marker = session.GetOrCreateMarker("Concurrent");
			const int threadCount = 4;
			const int callsPerThread = 100;

			var tasks = new Task[threadCount];

			for (int t = 0; t < threadCount; t++)
			{
				tasks[t] = Task.Run(() =>
				{
					for (int i = 0; i < callsPerThread; i++)
					{
						using (marker.Begin())
						{
							Thread.SpinWait(100);
						}
					}
				});
			}

			Task.WaitAll(tasks);

			Assert.AreEqual(
				threadCount * callsPerThread,
				marker.TotalCalls);
			Assert.Greater(marker.TotalElapsedMs, 0.0);
		}

		[Test]
		public void DifferentMarkers_MultipleThreads_IndependentCounts()
		{
			var markerA = session.GetOrCreateMarker("A");
			var markerB = session.GetOrCreateMarker("B");

			var taskA = Task.Run(() =>
			{
				for (int i = 0; i < 50; i++)
				{
					using (markerA.Begin())
						Thread.SpinWait(100);
				}
			});

			var taskB = Task.Run(() =>
			{
				for (int i = 0; i < 75; i++)
				{
					using (markerB.Begin())
						Thread.SpinWait(100);
				}
			});

			Task.WaitAll(taskA, taskB);

			Assert.AreEqual(50, markerA.TotalCalls);
			Assert.AreEqual(75, markerB.TotalCalls);
		}
	}
}
