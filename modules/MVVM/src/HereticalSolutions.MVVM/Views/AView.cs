using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Base view. Bind/unbind are teardown-class operations: Bind resolves
	/// and subscribes (via the setup chain), Unbind unsubscribes and releases
	/// (via the teardown chain). Frequent activation / deactivation belongs
	/// to the initialize/cleanup phases (see BoundView).
	/// </summary>
	public abstract class AView
		: IView,
		  IContainsLifetime,
		  ISetUppable,
		  ITearDownable
	{
		protected readonly ILogger Logger;

		private bool bound;

		protected AView(
			ILogger logger = null)
		{
			Logger = logger;
		}

		#region IView

		public IViewModel ViewModel { get; private set; }

		public void Bind(
			IViewModel viewModel)
		{
			if (ReferenceEquals(
				ViewModel,
				viewModel))
			{
				return;
			}

			Unbind();

			ViewModel = viewModel;

			if (ViewModel != null)
			{
				SetUp();
			}
		}

		public void Unbind()
		{
			TearDown();

			ViewModel = null;
		}

		#endregion

		#region IContainsLifetime

		public ILifetimeable Lifetime { get; set; }

		#endregion

		#region ISetUppable

		public bool SetUp()
		{
			if (bound)
			{
				return true;
			}

			if (ViewModel == null)
			{
				return false;
			}

			bound = OnBind();

			return bound;
		}

		#endregion

		#region ITearDownable

		public void TearDown()
		{
			if (!bound)
			{
				return;
			}

			OnUnbind();

			bound = false;
		}

		#endregion

		/// <summary>
		/// Resolves properties/commands from the view model and subscribes.
		/// Returns false (after logging) when a required binding fails —
		/// views degrade, they do not throw.
		/// </summary>
		protected abstract bool OnBind();

		/// <summary>
		/// Unsubscribes everything subscribed in <see cref="OnBind"/>.
		/// </summary>
		protected abstract void OnUnbind();
	}
}
