using System;

namespace HereticalSolutions.LifetimeManagement
{
	/// <summary>
	/// A lifetime synchronized to a parent lifetime.
	/// Setup and initialize propagate only when the respective
	/// <see cref="ESynchronizationFlags.SYNC_WITH_PARENT"/> flag is set.
	/// Cleanup and teardown ALWAYS propagate (documented behavior).
	/// A child may detach from its parent at any time via
	/// <see cref="Detach"/> — e.g. when the child is torn down on its own —
	/// which prevents the parent from resurrecting a dead child on its next
	/// cycle.
	/// </summary>
	public class HierarchicalLifetime
		: Lifetime
	{
		protected readonly ILifetimeable parentLifetime;

		private Action<ILifetimeable> setUpDelegate;

		private Action<ILifetimeable> initializeDelegate;

		private Action<ILifetimeable> cleanUpDelegate;

		private Action<ILifetimeable> tearDownDelegate;

		private bool attached;

		public HierarchicalLifetime(
			ILifetimeable parentLifetime = null,

			ESynchronizationFlags setUpFlags =
				ESynchronizationFlags.SYNC_WITH_PARENT,

			ESynchronizationFlags initializeFlags =
				ESynchronizationFlags.SYNC_WITH_PARENT,

			Func<bool> setUp = null,
			Func<bool> initialize = null,
			Action cleanup = null,
			Action tearDown = null)
			: base(
				setUpFlags,
				initializeFlags,
				setUp,
				initialize,
				cleanup,
				tearDown)
		{
			this.parentLifetime = parentLifetime;

			Attach();

			CatchUp();
		}

		/// <summary>
		/// Detaches this lifetime from its parent: unsubscribes all synced
		/// delegates. Idempotent. Call when the child is torn down
		/// independently of the parent.
		/// </summary>
		public void Detach()
		{
			if (!attached
				|| parentLifetime == null)
			{
				return;
			}

			attached = false;

			if (setUpDelegate != null)
			{
				parentLifetime.OnSetUp -= setUpDelegate;

				setUpDelegate = null;
			}

			if (initializeDelegate != null)
			{
				parentLifetime.OnInitialized -= initializeDelegate;

				initializeDelegate = null;
			}

			if (cleanUpDelegate != null)
			{
				parentLifetime.OnCleanedUp -= cleanUpDelegate;

				cleanUpDelegate = null;
			}

			if (tearDownDelegate != null)
			{
				parentLifetime.OnTornDown -= tearDownDelegate;

				tearDownDelegate = null;
			}
		}

		private void Attach()
		{
			if (parentLifetime == null)
			{
				return;
			}

			attached = true;

			if (SetUpFlags
				.HasFlag(ESynchronizationFlags.SYNC_WITH_PARENT)
				&& this is ISetUppable targetSetUppable)
			{
				setUpDelegate = (_) =>
					targetSetUppable.SetUp();

				parentLifetime.OnSetUp += setUpDelegate;
			}

			if (InitializeFlags
				.HasFlag(ESynchronizationFlags.SYNC_WITH_PARENT)
				&& this is IInitializable targetInitializable)
			{
				initializeDelegate = (_) =>
					targetInitializable.Initialize();

				parentLifetime.OnInitialized += initializeDelegate;
			}

			if (this is ICleanuppable targetCleanuppable)
			{
				cleanUpDelegate = (_) =>
					targetCleanuppable.Cleanup();

				parentLifetime.OnCleanedUp += cleanUpDelegate;
			}

			if (this is ITearDownable targetTearDownable)
			{
				tearDownDelegate = (_) =>
				{
					// Parent-driven teardown propagates without detaching so
					// attached children can synchronize with later parent cycles.
					// Call Detach explicitly before independently tearing down a
					// child to prevent a parent from resurrecting it.
					targetTearDownable.TearDown();
				};

				parentLifetime.OnTornDown += tearDownDelegate;
			}
		}

		protected void CatchUp()
		{
			if (parentLifetime == null)
			{
				return;
			}

			if (setUpFlags.HasFlag(ESynchronizationFlags.SYNC_WITH_PARENT)
				&& !isSetUp
				&& parentLifetime.IsSetUp)
			{
				SetUp();
			}

			if (initializeFlags.HasFlag(ESynchronizationFlags.SYNC_WITH_PARENT)
				&& !isInitialized
				&& parentLifetime.IsInitialized)
			{
				Initialize();
			}
		}
	}
}
