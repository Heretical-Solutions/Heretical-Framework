using System.Threading;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Tests
{
	/// <summary>
	/// Session factory behavior: the engine-independent factory registers
	/// only the aggregate backend, and the bare factory registers none.
	/// </summary>
	[TestFixture]
	public class ProfilerSessionFactoryTests
	{
		[Test]
		public void Create_RegistersAggregateBackend()
		{
			using var session = ProfilerSessionFactory.Create();

			Assert.AreEqual(1, session.Backends.Count);
			Assert.AreEqual("Aggregate", session.Backends[0].BackendName);
			Assert.IsTrue(session.Backends[0].IsAvailable);
		}

		[Test]
		public void Create_DefaultFrameHistoryCapacity()
		{
			using var session = ProfilerSessionFactory.Create();

			Assert.AreEqual(120, session.FrameHistory.Capacity);
		}

		[Test]
		public void Create_RespectsFrameHistoryCapacity()
		{
			using var session = ProfilerSessionFactory.Create(7);

			Assert.AreEqual(7, session.FrameHistory.Capacity);
		}

		[Test]
		public void CreateBare_RegistersNoBackends()
		{
			using var session = ProfilerSessionFactory.CreateBare();

			Assert.AreEqual(0, session.Backends.Count);
		}

		[Test]
		public void Create_SessionIsEnabledByDefault()
		{
			using var session = ProfilerSessionFactory.Create();

			Assert.IsTrue(session.IsEnabled);
			Assert.IsFalse(session.IsFrameActive);
		}

		[Test]
		public void Create_SessionRunsAFrameCycle()
		{
			using var session = ProfilerSessionFactory.Create();
			var marker = session.GetOrCreateMarker("Factory.Test");

			session.BeginFrame();

			using (marker.Begin())
			{
				Thread.SpinWait(1000);
			}

			Assert.Greater(session.Snapshot().CurrentFrameTimeMs, 0.0);

			session.EndFrame();

			Assert.AreEqual(1, marker.TotalCalls);
			Assert.AreEqual(1, session.FrameHistory.Count);
			Assert.Greater(session.FrameHistory.GetFrame(0).FrameTimeMs, 0.0);
		}
	}
}