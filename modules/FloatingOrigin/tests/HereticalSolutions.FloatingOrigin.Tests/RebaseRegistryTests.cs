using System;
using System.Linq;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// <see cref="RebaseRegistry"/>: ordered dispatch and exception
	/// isolation.
	/// </summary>
	[TestFixture]
	public class RebaseRegistryTests
	{
		private ThresholdRebasePolicy _policy;

		private WorldOffsetProvider _provider;

		private RebaseRegistry _registry;

		[SetUp]
		public void SetUp()
		{
			_policy = new ThresholdRebasePolicy();

			_provider = new WorldOffsetProvider(_policy);

			_registry = _provider.Registry;
		}

		private void Trigger()
		{
			_provider.Tick(new Vector3(0f, 0f, 200f), 1f);
		}

		[Test]
		public void Dispatch_RespectsOrder()
		{
			var shared = new System.Collections.Generic.List<string>();

			var registry = new RebaseRegistry();

			// Register in a scrambled order; dispatch must follow Order:
			// B (-5), then C (0), then A (10).
			registry.Register(new TaggingHandler("A", 10, shared));
			registry.Register(new TaggingHandler("B", -5, shared));
			registry.Register(new TaggingHandler("C", 0, shared));

			registry.DispatchAll(Vector3.Zero, Vector3.One, 1);

			CollectionAssert.AreEqual(
				new[] { "B", "C", "A", "B", "C", "A", "B", "C", "A" },
				shared);
		}

		[Test]
		public void Dispatch_EqualOrder_PreservesRegistrationOrder()
		{
			var shared = new System.Collections.Generic.List<string>();

			var registry = new RebaseRegistry();

			registry.Register(new TaggingHandler("A", 5, shared));
			registry.Register(new TaggingHandler("C", 5, shared));
			registry.Register(new TaggingHandler("B", 5, shared));

			registry.DispatchAll(Vector3.Zero, Vector3.One, 1);

			CollectionAssert.AreEqual(
				new[] { "A", "C", "B", "A", "C", "B", "A", "C", "B" },
				shared);
		}

		[Test]
		public void ThrowingHandler_DoesNotStopLaterHandlers()
		{
			var bad = new ThrowingHandler(order: 0);
			var good = new RecordingHandler(order: 1);

			_registry.Register(bad);
			_registry.Register(good);

			Trigger();

			// The bad handler attempted all three phases…
			CollectionAssert.AreEqual(new[] { "P", "A", "S" }, bad.Log);

			// …and the good handler still received all three phases.
			CollectionAssert.AreEqual(new[] { "P", "A", "S" }, good.Log);
		}

		[Test]
		public void ThrowingHandler_ExceptionsAreReported()
		{
			var bad = new ThrowingHandler(order: 0);

			_registry.Register(bad);

			var reports =
				new System.Collections.Generic.List<(IRebaseHandler, ERebasePhase)>();

			_registry.HandlerException += (handler, phase, exception) =>
			{
				reports.Add((handler, phase));
			};

			Trigger();

			Assert.AreEqual(3, reports.Count);

			Assert.AreSame(bad, reports[0].Item1);
			Assert.AreSame(bad, reports[1].Item1);
			Assert.AreSame(bad, reports[2].Item1);

			CollectionAssert.AreEqual(
				new[]
				{
					ERebasePhase.Prepare,
					ERebasePhase.Apply,
					ERebasePhase.Settled,
				},
				reports.Select(r => r.Item2).ToArray());
		}

		[Test]
		public void ThrowingHandler_OffsetStillUpdates()
		{
			_registry.Register(new ThrowingHandler());

			Trigger();

			// One bad consumer cannot corrupt the rebase.
			Assert.AreEqual(new Vector3(0f, 0f, 200f), _provider.CurrentOffset);
			Assert.AreEqual(1, _provider.RebaseCount);
		}

		[Test]
		public void Register_Duplicate_Throws()
		{
			var handler = new RecordingHandler();

			_registry.Register(handler);

			Assert.Throws<InvalidOperationException>(
				() => _registry.Register(handler));
		}

		[Test]
		public void Unregister_RemovesHandler()
		{
			var handler = new RecordingHandler();

			_registry.Register(handler);

			Assert.IsTrue(_registry.Unregister(handler));
			Assert.IsFalse(_registry.Unregister(handler));
			Assert.IsFalse(_registry.Contains(handler));

			Trigger();

			Assert.IsEmpty(handler.Log);
		}

		[Test]
		public void RegisterDuringDispatch_TakesEffectOnNextDispatch()
		{
			var registry = new RebaseRegistry();

			var late = new RecordingHandler();

			var registrar = new RegisteringHandler(registry, late);

			registry.Register(registrar);

			registry.DispatchAll(Vector3.Zero, Vector3.One, 1);

			// Registered during Prepare of the first dispatch: the in-flight
			// phase iterates a stable snapshot, so the late handler missed
			// Prepare but received Apply and Settled.
			CollectionAssert.AreEqual(new[] { "A", "S" }, late.Log);

			registry.DispatchAll(Vector3.One, Vector3.One * 2f, 2);

			// Full participation from the next dispatch on.
			CollectionAssert.AreEqual(new[] { "A", "S", "P", "A", "S" }, late.Log);
		}

		[Test]
		public void Clear_RemovesAllHandlers()
		{
			var handler = new RecordingHandler();

			_registry.Register(handler);
			_registry.Register(new RecordingHandler());

			Assert.AreEqual(2, _registry.Count);

			_registry.Clear();

			Assert.AreEqual(0, _registry.Count);

			Trigger();

			Assert.IsEmpty(handler.Log);
		}

		private sealed class TaggingHandler : IRebaseHandler
		{
			private readonly string _tag;

			private readonly System.Collections.Generic.List<string> _shared;

			public TaggingHandler(
				string tag,
				int order,
				System.Collections.Generic.List<string> shared)
			{
				_tag = tag;
				Order = order;
				_shared = shared;
			}

			public int Order { get; }

			public void OnRebasePrepare(RebaseArgs args) => _shared.Add(_tag);

			public void OnRebaseApply(RebaseArgs args) => _shared.Add(_tag);

			public void OnRebaseSettled(RebaseArgs args) => _shared.Add(_tag);
		}

		private sealed class RegisteringHandler : IRebaseHandler
		{
			private readonly RebaseRegistry _registry;

			private readonly IRebaseHandler _toRegister;

			public RegisteringHandler(
				RebaseRegistry registry,
				IRebaseHandler toRegister)
			{
				_registry = registry;
				_toRegister = toRegister;
			}

			public int Order => 0;

			public void OnRebasePrepare(RebaseArgs args)
			{
				_registry.Register(_toRegister);
			}

			public void OnRebaseApply(RebaseArgs args)
			{
			}

			public void OnRebaseSettled(RebaseArgs args)
			{
			}
		}
	}
}
