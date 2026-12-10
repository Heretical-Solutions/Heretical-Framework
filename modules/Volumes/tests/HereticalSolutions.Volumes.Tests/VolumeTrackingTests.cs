using System;
using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Tests
{
	/// <summary>
	/// Enter/exit tracking: delta events per tracked target, no missed or duplicate
	/// transitions, removal semantics, consumer-driven cadence.
	/// </summary>
	[TestFixture]
	public class VolumeTrackingTests
	{
		private VolumeRegistry registry;

		private EventLog events;

		[SetUp]
		public void SetUp()
		{
			registry = new VolumeRegistry();
			events = new EventLog();
		}

		[Test]
		public void InitialUpdate_EmitsEntersForContainingVolumes()
		{
			var volume = SphereInstance(Vector3.Zero, 2f);

			registry.Add(volume);
			registry.TrackTarget("player");

			Update("player", Vector3.Zero);

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreSame(volume, events.Enters[0].Instance);
			Assert.AreEqual("player", events.Enters[0].Target);
			Assert.AreEqual(0, events.Exits.Count);
		}

		[Test]
		public void StationaryTarget_RepeatedUpdates_EmitNoDuplicates()
		{
			registry.Add(SphereInstance(Vector3.Zero, 2f));
			registry.TrackTarget("player");

			for (int i = 0; i < 5; i++)
				Update("player", Vector3.Zero);

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreEqual(0, events.Exits.Count);
		}

		[Test]
		public void MoveOutThenIn_EmitsExitThenEnter_ExactlyOnceEach()
		{
			var volume = SphereInstance(Vector3.Zero, 1f);

			registry.Add(volume);
			registry.TrackTarget("player");

			Update("player", Vector3.Zero);          // enter
			Update("player", new Vector3(5f, 0f, 0f)); // exit
			Update("player", new Vector3(5f, 0f, 0f)); // nothing
			Update("player", Vector3.Zero);          // enter again

			Assert.AreEqual(2, events.Enters.Count);
			Assert.AreEqual(1, events.Exits.Count);

			Assert.AreSame(volume, events.Exits[0].Instance);
		}

		[Test]
		public void RemovedInstance_EmitsFinalExit()
		{
			var volume = SphereInstance(Vector3.Zero, 2f);

			registry.Add(volume);
			registry.TrackTarget("player");

			Update("player", Vector3.Zero); // enter

			registry.Remove(volume);

			Update("player", Vector3.Zero); // still inside the shape, but it is gone

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreEqual(1, events.Exits.Count);
			Assert.AreSame(volume, events.Exits[0].Instance);
		}

		[Test]
		public void VolumeMovedAway_EmitsExitAfterRegistryUpdate()
		{
			var volume = SphereInstance(Vector3.Zero, 1f);

			registry.Add(volume);
			registry.TrackTarget("player");

			Update("player", Vector3.Zero); // enter

			volume.Position = new Vector3(20f, 0f, 0f);
			registry.Update(volume);

			Update("player", Vector3.Zero); // volume moved away -> exit

			Assert.AreEqual(1, events.Exits.Count);
			Assert.AreSame(volume, events.Exits[0].Instance);
		}

		[Test]
		public void MultipleTargets_AreTrackedIndependently()
		{
			var volume = SphereInstance(Vector3.Zero, 1f);

			registry.Add(volume);
			registry.TrackTarget("a");
			registry.TrackTarget("b");

			Update("a", Vector3.Zero);              // a enters
			Update("b", new Vector3(10f, 0f, 0f));  // b outside: no events

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreEqual("a", events.Enters[0].Target);

			Update("b", Vector3.Zero);              // b enters
			Update("a", new Vector3(10f, 0f, 0f));  // a exits

			Assert.AreEqual(2, events.Enters.Count);
			Assert.AreEqual("b", events.Enters[1].Target);

			Assert.AreEqual(1, events.Exits.Count);
			Assert.AreEqual("a", events.Exits[0].Target);
		}

		[Test]
		public void UntrackedTarget_EmitsNothing()
		{
			registry.Add(SphereInstance(Vector3.Zero, 2f));

			// Never tracked.
			Update("ghost", Vector3.Zero);

			registry.TrackTarget("player");
			Update("player", Vector3.Zero);

			Assert.AreEqual(1, events.Enters.Count);

			registry.UntrackTarget("player");

			// Moving out after untracking: no exit.
			Update("player", new Vector3(50f, 0f, 0f));

			Assert.AreEqual(0, events.Exits.Count);
			Assert.IsFalse(registry.IsTracked("player"));
			Assert.AreEqual(0, registry.TrackedTargetCount);
		}

		[Test]
		public void OverlappingVolumes_EmitPerInstanceDeltas()
		{
			var inner = SphereInstance(Vector3.Zero, 1f);
			var outer = SphereInstance(Vector3.Zero, 3f);

			registry.Add(inner);
			registry.Add(outer);
			registry.TrackTarget("player");

			Update("player", new Vector3(2f, 0f, 0f)); // inside outer only

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreSame(outer, events.Enters[0].Instance);

			Update("player", Vector3.Zero); // now inside both

			Assert.AreEqual(2, events.Enters.Count);

			Update("player", new Vector3(2f, 0f, 0f)); // leaves inner only

			Assert.AreEqual(1, events.Exits.Count);
			Assert.AreSame(inner, events.Exits[0].Instance);
		}

		[Test]
		public void DifferentialFuzz_MembershipDeltasMatchOracle_Seeded()
		{
			// Oracle: per-target expected membership maintained in the test; the
			// registry must transition exactly when the oracle flips.
			var random = new Random(80808);

			var volumes = new List<VolumeInstance>();

			for (int i = 0; i < 12; i++)
			{
				volumes.Add(SphereInstance(
					RandomPoint(random, 6f),
					0.75f + (float)random.NextDouble() * 1.5f));

				registry.Add(volumes[i]);
			}

			registry.TrackTarget("target");

			var oracleMembership = new HashSet<IVolumeInstance>();

			for (int step = 0; step < 200; step++)
			{
				Vector3 position = RandomPoint(random, 8f);

				events.BeginStep();

				Update("target", position);

				var expected = new HashSet<IVolumeInstance>();

				foreach (var v in volumes)
					if (v.ContainsPoint(position))
						expected.Add(v);

				// Every flip must produce exactly one event.
				int expectedEnters = 0;
				int expectedExits = 0;

				foreach (var v in expected)
					if (!oracleMembership.Contains(v))
						expectedEnters++;

				foreach (var v in oracleMembership)
					if (!expected.Contains(v))
						expectedExits++;

				Assert.AreEqual(expectedEnters, events.StepEnters, $"step {step} enters");
				Assert.AreEqual(expectedExits, events.StepExits, $"step {step} exits");

				oracleMembership = expected;
			}
		}

		[Test]
		public void UpdateTracking_NullArguments_Throw()
		{
			Assert.Throws<ArgumentNullException>(
				() => registry.UpdateTracking<string>(null, events));

			Assert.Throws<ArgumentNullException>(
				() => registry.UpdateTracking(
					new VolumeTargetSample<string>[0],
					(IVolumeTrackingListener<string>)null));
		}

		private void Update(string target, Vector3 position)
		{
			var samples = new[]
			{
				new VolumeTargetSample<string>(target, position),
			};

			registry.UpdateTracking(samples, events);
		}

		private static VolumeInstance SphereInstance(Vector3 position, float radius)
		{
			return new VolumeInstance(
				new SphereVolume(Vector3.Zero, radius),
				null,
				0,
				position);
		}

		private static Vector3 RandomPoint(Random random, float extent)
		{
			return new Vector3(
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent);
		}

		private sealed class EventLog : IVolumeTrackingListener<string>
		{
			public readonly List<(string Target, IVolumeInstance Instance)> Enters
				= new List<(string, IVolumeInstance)>();

			public readonly List<(string Target, IVolumeInstance Instance)> Exits
				= new List<(string, IVolumeInstance)>();

			public int StepEnters;
			public int StepExits;

			public void BeginStep()
			{
				StepEnters = 0;
				StepExits = 0;
			}

			public void OnEnteredVolume(string target, IVolumeInstance instance)
			{
				Enters.Add((target, instance));
				StepEnters++;
			}

			public void OnExitedVolume(string target, IVolumeInstance instance)
			{
				Exits.Add((target, instance));
				StepExits++;
			}
		}
	}
}
