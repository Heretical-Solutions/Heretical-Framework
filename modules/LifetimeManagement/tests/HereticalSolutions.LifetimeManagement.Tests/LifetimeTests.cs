using System;

using HereticalSolutions.LifetimeManagement.Factories;

using NUnit.Framework;

namespace HereticalSolutions.LifetimeManagement.Tests
{
	[TestFixture]
	public class LifetimeTests
	{
		[Test]
		public void SetupAndInitialize_AreOrderedAndIdempotent()
		{
			int setups = 0;
			int initializations = 0;
			var lifetime = new Lifetime(
				setUp: () => { setups++; return true; },
				initialize: () => { initializations++; return true; });

			Assert.IsTrue(lifetime.Initialize());
			Assert.IsTrue(lifetime.Initialize());
			Assert.IsTrue(lifetime.SetUp());
			Assert.AreEqual(1, setups);
			Assert.AreEqual(1, initializations);
			Assert.IsTrue(lifetime.IsSetUp);
			Assert.IsTrue(lifetime.IsInitialized);
		}

		[Test]
		public void FailedSetup_PreventsInitializationAndPermitsRetry()
		{
			int attempts = 0;
			var lifetime = new Lifetime(setUp: () => ++attempts >= 2);

			Assert.IsFalse(lifetime.Initialize());
			Assert.IsFalse(lifetime.IsSetUp);
			Assert.IsFalse(lifetime.IsInitialized);
			Assert.IsTrue(lifetime.Initialize());
			Assert.AreEqual(2, attempts);
		}

		[Test]
		public void Cleanup_OnlyRunsWhileInitialized()
		{
			int cleanups = 0;
			var lifetime = new Lifetime(cleanup: () => cleanups++);

			lifetime.Cleanup();
			Assert.AreEqual(0, cleanups);

			lifetime.Initialize();
			lifetime.Cleanup();
			lifetime.Cleanup();

			Assert.AreEqual(1, cleanups);
			Assert.IsFalse(lifetime.IsInitialized);
			Assert.IsTrue(lifetime.IsSetUp);
		}

		[Test]
		public void TearDown_CleansUpAndRetainsRecurringCallbacks()
		{
			int cleanups = 0;
			int teardowns = 0;
			var lifetime = new Lifetime(
				cleanup: () => cleanups++,
				tearDown: () => teardowns++);
			lifetime.OnSetUp = _ => { };
			lifetime.OnInitialized = _ => { };
			lifetime.OnCleanedUp = _ => { };
			lifetime.OnTornDown = _ => { };
			lifetime.Initialize();

			lifetime.TearDown();
			lifetime.TearDown();

			Assert.AreEqual(1, cleanups);
			Assert.AreEqual(1, teardowns);
			Assert.IsFalse(lifetime.IsSetUp);
			Assert.IsNotNull(lifetime.OnSetUp);
			Assert.IsNotNull(lifetime.OnInitialized);
			Assert.IsNotNull(lifetime.OnCleanedUp);
			Assert.IsNull(lifetime.OnTornDown);
		}

		[Test]
		public void Dispose_TearsDown()
		{
			int teardowns = 0;
			var lifetime = new Lifetime(tearDown: () => teardowns++);
			lifetime.Initialize();

			lifetime.Dispose();

			Assert.AreEqual(1, teardowns);
			Assert.IsFalse(lifetime.IsSetUp);
		}

		[Test]
		public void SynchronizationFlags_AreExposed()
		{
			var lifetime = new Lifetime(ESynchronizationFlags.NONE);

			Assert.AreEqual(ESynchronizationFlags.NONE, lifetime.SetUpFlags);
			Assert.IsTrue(Lifetime.HasFlags(
				ESynchronizationFlags.SYNC_WITH_PARENT,
				ESynchronizationFlags.SYNC_WITH_PARENT));
			Assert.AreEqual("Project lifetime", LifetimeConsts.PROJECT_LIFETIME);
		}

		[Test]
		public void Initialize_SetUpFailed_DoesNotInitialize()
		{
			var lifetime = new Lifetime(
				setUp: () => false,
				initialize: () => true);

			bool result = lifetime.Initialize();

			Assert.IsFalse(result);
			Assert.IsFalse(lifetime.IsSetUp);
			Assert.IsFalse(
				lifetime.IsInitialized,
				"Initialization must not proceed after a failed setup");
		}

		[Test]
		public void Initialize_ImplicitlySetUps()
		{
			int setUps = 0;

			var lifetime = new Lifetime(
				setUp: () =>
				{
					setUps++;
					return true;
				},
				initialize: () => true);

			Assert.IsTrue(lifetime.Initialize());
			Assert.AreEqual(1, setUps);
			Assert.IsTrue(lifetime.IsSetUp);
		}

		[Test]
		public void TearDown_ImplicitlyCleansUp()
		{
			int cleanUps = 0;

			var lifetime = new Lifetime(
				setUp: () => true,
				initialize: () => true,
				cleanup: () => cleanUps++);

			lifetime.Initialize();
			lifetime.TearDown();

			Assert.AreEqual(1, cleanUps);
			Assert.IsFalse(lifetime.IsSetUp);
			Assert.IsFalse(lifetime.IsInitialized);
		}
	}

	[TestFixture]
	public class HierarchicalLifetimeTests
	{
		[Test]
		public void Constructor_CatchesUpToParent()
		{
			var parent = new Lifetime();
			parent.Initialize();

			var child = new HierarchicalLifetime(parent);

			Assert.IsTrue(child.IsSetUp);
			Assert.IsTrue(child.IsInitialized);
		}

		[Test]
		public void ParentEvents_SynchronizeChildAndAlwaysTearDown()
		{
			var parent = new Lifetime();
			var child = new HierarchicalLifetime(parent);

			parent.Initialize();
			Assert.IsTrue(child.IsInitialized);
			parent.Cleanup();
			Assert.IsFalse(child.IsInitialized);
			parent.TearDown();
			Assert.IsFalse(child.IsSetUp);
		}

		[Test]
		public void TearDown_IsRepeatableAcrossParentCycles()
		{
			var parent = new Lifetime();

			parent.Initialize();
			parent.TearDown();
			Assert.IsTrue(parent.Initialize());
			Assert.IsTrue(parent.IsInitialized);

			parent.TearDown();
			Assert.IsFalse(parent.IsSetUp);
			Assert.IsFalse(parent.IsInitialized);
		}

		[Test]
		public void AttachedChild_SynchronizesWhenParentRestarts()
		{
			var parent = new Lifetime();
			var child = new HierarchicalLifetime(parent);
			parent.Initialize();
			parent.TearDown();

			Assert.IsFalse(child.IsSetUp);
			Assert.IsFalse(child.IsInitialized);

			parent.Initialize();
			Assert.IsTrue(child.IsSetUp);
			Assert.IsTrue(child.IsInitialized);
		}

		[Test]
		public void DetachedChild_DoesNotResurrectOnParentCycle()
		{
			var parent = new Lifetime();
			var child = new HierarchicalLifetime(parent);
			parent.Initialize();

			child.Detach();
			child.TearDown();
			parent.TearDown();
			parent.Initialize();

			Assert.IsTrue(parent.IsInitialized);
			Assert.IsFalse(child.IsSetUp);
			Assert.IsFalse(child.IsInitialized);
		}

		[Test]
		public void DisabledSyncFlags_DoNotPreventCleanupOrTeardown()
		{
			var parent = new Lifetime();
			var child = new HierarchicalLifetime(
				parent,
				ESynchronizationFlags.NONE,
				ESynchronizationFlags.NONE);

			parent.Initialize();
			Assert.IsFalse(child.IsSetUp);
			Assert.IsFalse(child.IsInitialized);
			Assert.DoesNotThrow(parent.TearDown);
		}

		[Test]
		public void Hierarchical_ChildCatchesUpToReadyParent()
		{
			var parent = new Lifetime(setUp: () => true, initialize: () => true);
			parent.Initialize();

			int childSetUps = 0;
			var child = new HierarchicalLifetime(
				parent,
				setUp: () =>
				{
					childSetUps++;
					return true;
				},
				initialize: () => true);

			Assert.AreEqual(1, childSetUps);
			Assert.IsTrue(child.IsInitialized);
		}

		[Test]
		public void Hierarchical_ParentPropagatesToChild()
		{
			var parent = new Lifetime(setUp: () => true, initialize: () => true);

			int childSetUps = 0;
			int childCleanUps = 0;

			var child = new HierarchicalLifetime(
				parent,
				setUp: () =>
				{
					childSetUps++;
					return true;
				},
				initialize: () => true,
				cleanup: () => childCleanUps++);

			parent.Initialize();
			Assert.AreEqual(1, childSetUps);
			Assert.IsTrue(child.IsInitialized);

			parent.Cleanup();
			Assert.AreEqual(1, childCleanUps);
		}

		[Test]
		public void Hierarchical_DetachedChild_IsNotResurrectedByParent()
		{
			var parent = new Lifetime(setUp: () => true, initialize: () => true);
			parent.Initialize();

			int childSetUps = 0;
			int childTearDowns = 0;

			var child = new HierarchicalLifetime(
				parent,
				setUp: () =>
				{
					childSetUps++;
					return true;
				},
				initialize: () => true,
				tearDown: () => childTearDowns++);

			// Child tears down on its own (e.g. pooled view) and detaches.
			child.Detach();
			child.TearDown();

			Assert.AreEqual(1, childTearDowns);

			// Parent cycles: the dead child must NOT be resurrected.
			parent.TearDown();
			parent.Initialize();

			Assert.AreEqual(
				1,
				childSetUps,
				"Detached child must not be set up by the parent again");
			Assert.IsFalse(child.IsSetUp);
		}

		[Test]
		public void Hierarchical_Detach_IsIdempotent()
		{
			var parent = new Lifetime(setUp: () => true, initialize: () => true);

			var child = new HierarchicalLifetime(
				parent,
				setUp: () => true,
				initialize: () => true);

			child.Detach();
			child.Detach();

			Assert.Pass("Double detach must not throw");
		}
	}

	[TestFixture]
	public class LifetimeFactoryTests
	{
		private sealed class LifecycleTarget : ISetUppable, IInitializable, ICleanuppable, ITearDownable, IContainsLifetime
		{
			public ILifetimeable Lifetime { get; set; }

			public int Setups;

			public int Initializations;

			public int Cleanups;

			public int Teardowns;

			public bool SetUp() { Setups++; return true; }

			public bool Initialize() { Initializations++; return true; }

			public void Cleanup() { Cleanups++; }

			public void TearDown() { Teardowns++; }
		}

		[Test]
		public void BuildLifetime_UsesTargetAndAssignsContainer()
		{
			var target = new LifecycleTarget();

			var lifetime = LifetimeFactory.BuildLifetime(target);
			lifetime.Initialize();
			lifetime.TearDown();

			Assert.AreSame(lifetime, target.Lifetime);
			Assert.AreEqual(1, target.Setups);
			Assert.AreEqual(1, target.Initializations);
			Assert.AreEqual(1, target.Cleanups);
			Assert.AreEqual(1, target.Teardowns);
		}

		[Test]
		public void BuildHierarchicalLifetime_UsesTargetAndParent()
		{
			var parent = new Lifetime();
			parent.Initialize();
			var target = new LifecycleTarget();

			var child = LifetimeFactory.BuildHierarchicalLifetime(parent, target);
			parent.TearDown();

			Assert.AreSame(child, target.Lifetime);
			Assert.AreEqual(1, target.Setups);
			Assert.AreEqual(1, target.Initializations);
			Assert.AreEqual(1, target.Cleanups);
			Assert.AreEqual(1, target.Teardowns);
		}
	}
}
