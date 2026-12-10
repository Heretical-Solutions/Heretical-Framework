using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// <see cref="WorldOffsetProvider"/>: policy-driven shift triggers,
	/// cooldown handling, and the phased rebase orchestration.
	/// </summary>
	[TestFixture]
	public class WorldOffsetProviderTests
	{
		private ThresholdRebasePolicy _policy;

		private WorldOffsetProvider _provider;

		private RecordingHandler _recorder;

		[SetUp]
		public void SetUp()
		{
			_policy = new ThresholdRebasePolicy();

			_provider = new WorldOffsetProvider(_policy);

			_recorder = new RecordingHandler(0, _provider);

			_provider.Registry.Register(_recorder);
		}

		#region Shift triggers

		[Test]
		public void Tick_PivotBelowThreshold_NoRebase()
		{
			bool rebased = _provider.Tick(new Vector3(0f, 0f, 10f), 1f);

			Assert.IsFalse(rebased);
			Assert.AreEqual(Vector3.Zero, _provider.CurrentOffset);
			Assert.AreEqual(0, _provider.RebaseCount);
		}

		[Test]
		public void Tick_PivotBeyondThreshold_RebasesAndSnapsOffset()
		{
			bool rebased = _provider.Tick(new Vector3(0f, 0f, 150.4f), 1f);

			Assert.IsTrue(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 150f), _provider.CurrentOffset);
			Assert.AreEqual(1, _provider.RebaseCount);
		}

		[Test]
		public void Tick_WithinCooldown_BlocksRebase()
		{
			Assert.IsTrue(_provider.Tick(new Vector3(0f, 0f, 150f), 1f));

			// 0.2 s later, pivot beyond threshold again: cooldown is 0.5 s.
			bool rebased = _provider.Tick(new Vector3(0f, 0f, 300f), 0.2f);

			Assert.IsFalse(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 150f), _provider.CurrentOffset);
			Assert.AreEqual(1, _provider.RebaseCount);
		}

		[Test]
		public void Tick_AfterCooldown_AllowsRebase()
		{
			Assert.IsTrue(_provider.Tick(new Vector3(0f, 0f, 150f), 1f));

			bool rebased = _provider.Tick(new Vector3(0f, 0f, 300f), 0.6f);

			Assert.IsTrue(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 450f), _provider.CurrentOffset);
			Assert.AreEqual(2, _provider.RebaseCount);
		}

		[Test]
		public void Tick_FirstRebase_IsNotCooldownBlocked()
		{
			// Zero elapsed time since construction: the cooldown must not
			// block the very first rebase.
			bool rebased = _provider.Tick(new Vector3(0f, 0f, 500f), 0f);

			Assert.IsTrue(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 500f), _provider.CurrentOffset);
		}

		[Test]
		public void Tick_CooldownAccumulatesAcrossNonTriggeringTicks()
		{
			Assert.IsTrue(_provider.Tick(new Vector3(0f, 0f, 150f), 1f));

			// Two small ticks below threshold accumulate past the cooldown.
			Assert.IsFalse(_provider.Tick(Vector3.Zero, 0.3f));
			Assert.IsFalse(_provider.Tick(Vector3.Zero, 0.3f));

			bool rebased = _provider.Tick(new Vector3(0f, 0f, 250f), 0f);

			Assert.IsTrue(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 400f), _provider.CurrentOffset);
		}

		[Test]
		public void AdvanceTime_NegativeDelta_IsClamped()
		{
			_provider.AdvanceTime(-10f);

			// Still effectively infinite/elapsed: far pivot rebases.
			Assert.IsTrue(_provider.Tick(new Vector3(0f, 0f, 500f), 0f));
		}

		#endregion

		#region Phased event ordering

		[Test]
		public void Rebase_NotifiesPrepareApplySettled_InOrder()
		{
			_provider.Tick(new Vector3(0f, 0f, 200f), 1f);

			CollectionAssert.AreEqual(
				new[] { "P", "A", "S" },
				_recorder.Log);

			CollectionAssert.AreEqual(
				new[]
				{
					ERebasePhase.Prepare,
					ERebasePhase.Apply,
					ERebasePhase.Settled,
				},
				_recorder.Phases);
		}

		[Test]
		public void Prepare_ObservesOldOffset_Apply_ObservesNewOffset()
		{
			_provider.Tick(new Vector3(0f, 0f, 150.4f), 1f);

			// The offset is updated exactly between Prepare and Apply.
			Assert.AreEqual(Vector3.Zero, _recorder.ObservedProviderOffsets[0]);

			Assert.AreEqual(
				new Vector3(0f, 0f, 150f),
				_recorder.ObservedProviderOffsets[1]);

			Assert.AreEqual(
				new Vector3(0f, 0f, 150f),
				_recorder.ObservedProviderOffsets[2]);
		}

		[Test]
		public void RebaseArgs_AreConsistentAcrossPhases()
		{
			_provider.Tick(new Vector3(0f, 0f, 150.4f), 1f);

			for (int i = 0; i < 3; i++)
			{
				Assert.AreEqual(Vector3.Zero, _recorder.PreviousOffsets[i]);
				Assert.AreEqual(new Vector3(0f, 0f, 150f), _recorder.NewOffsets[i]);
				Assert.AreEqual(new Vector3(0f, 0f, 150f), _recorder.Deltas[i]);
				Assert.AreEqual(1, _recorder.Sequences[i]);
			}
		}

		[Test]
		public void RebaseCount_IncrementsPerRebase()
		{
			_provider.Tick(new Vector3(0f, 0f, 150f), 1f);
			_provider.Tick(new Vector3(0f, 0f, 300f), 1f);

			Assert.AreEqual(2, _provider.RebaseCount);

			CollectionAssert.AreEqual(
				new long[] { 1, 1, 1, 2, 2, 2 },
				_recorder.Sequences);
		}

		#endregion

		#region Pivot placement and determinism

		[Test]
		public void AfterRebase_PivotIsWithinHalfQuantumOfOrigin()
		{
			_provider.Tick(new Vector3(0f, 0f, 150.4f), 1f);

			var pivotGlobal = new GlobalPosition(0f, 0f, 150.4f);

			Vector3 presentation = _provider.ToPresentation(pivotGlobal);

			Assert.LessOrEqual(
				presentation.Length(),
				0.5f * _policy.SnapQuantum + 1e-3f);
		}

		[Test]
		public void ForceRebase_BypassesPolicyAndCooldown()
		{
			bool rebased = _provider.ForceRebase(new Vector3(0f, 0f, 1000f));

			Assert.IsTrue(rebased);
			Assert.AreEqual(new Vector3(0f, 0f, 1000f), _provider.CurrentOffset);

			// Immediately after, a policy-driven tick is cooldown-blocked…
			Assert.IsFalse(_provider.Tick(new Vector3(0f, 0f, 500f), 0f));

			// …but another force is not.
			Assert.IsTrue(_provider.ForceRebase(new Vector3(0f, 0f, 2000f)));
			Assert.AreEqual(new Vector3(0f, 0f, 2000f), _provider.CurrentOffset);
		}

		[Test]
		public void ForceRebase_SameOffset_IsIgnored()
		{
			bool rebased = _provider.ForceRebase(Vector3.Zero);

			Assert.IsFalse(rebased);
			Assert.AreEqual(0, _provider.RebaseCount);
			Assert.IsEmpty(_recorder.Log);
		}

		[Test]
		public void RebaseCompleted_RaisedAfterSettled_WithNewOffset()
		{
			var completions = new System.Collections.Generic.List<Vector3>();

			var probe = new RecordingHandler(0);

			_provider.Registry.Register(probe);

			_provider.RebaseCompleted += offset =>
			{
				completions.Add(offset);

				// Already after Settled: the probe saw all three phases.
				Assert.AreEqual(3, probe.Log.Count);
			};

			_provider.Tick(new Vector3(0f, 0f, 200f), 1f);

			CollectionAssert.AreEqual(
				new[] { new Vector3(0f, 0f, 200f) },
				completions);
		}

		[Test]
		public void Rebase_IsSynchronousAndDiscrete()
		{
			var flags = new RecordingHandler(0);

			bool beforeTickReturned = false;

			var completedProbe = new RecordingHandler(0);

			_provider.Registry.Register(flags);
			_provider.Registry.Register(completedProbe);

			_provider.RebaseCompleted += _ =>
			{
				// By the time the completion event fires, the caller is still
				// inside Tick: every phase already ran synchronously.
				Assert.IsFalse(beforeTickReturned);
				Assert.AreEqual(3, completedProbe.Log.Count);
			};

			bool rebased = _provider.Tick(new Vector3(0f, 0f, 200f), 1f);

			beforeTickReturned = true;

			Assert.IsTrue(rebased);
			Assert.AreEqual(3, flags.Log.Count);
		}

		[Test]
		public void NestedRebase_FromHandler_IsRefused()
		{
			var nested = new NestedRebaseHandler(_provider);

			_provider.Registry.Register(nested);

			bool rebased = _provider.Tick(new Vector3(0f, 0f, 200f), 1f);

			Assert.IsTrue(rebased);

			// The handler attempted a rebase from inside every phase…
			Assert.AreEqual(3, nested.Attempts);

			// …and every attempt was refused: only one rebase happened.
			Assert.AreEqual(1, _provider.RebaseCount);
		}

		[Test]
		public void MultipleRebases_StayOnQuantumGrid()
		{
			_provider.Tick(new Vector3(0f, 0f, 100.5f), 1f);
			_provider.Tick(new Vector3(0f, 0f, 203.25f), 1f);
			_provider.Tick(new Vector3(-350.75f, 0f, 100f), 1f);

			Vector3 offset = _provider.CurrentOffset;

			Assert.AreEqual(0f, offset.X % 1f);
			Assert.AreEqual(0f, offset.Y % 1f);
			Assert.AreEqual(0f, offset.Z % 1f);

			Assert.AreEqual(3, _provider.RebaseCount);
		}

		#endregion

		private sealed class NestedRebaseHandler : IRebaseHandler
		{
			private readonly WorldOffsetProvider _provider;

			public NestedRebaseHandler(WorldOffsetProvider provider)
			{
				_provider = provider;
			}

			public int Order => 0;

			public int Attempts;

			public void OnRebasePrepare(RebaseArgs args) => Attempt();

			public void OnRebaseApply(RebaseArgs args) => Attempt();

			public void OnRebaseSettled(RebaseArgs args) => Attempt();

			private void Attempt()
			{
				Attempts++;

				_provider.ForceRebase(new Vector3(999f, 0f, 0f));
			}
		}
	}
}
