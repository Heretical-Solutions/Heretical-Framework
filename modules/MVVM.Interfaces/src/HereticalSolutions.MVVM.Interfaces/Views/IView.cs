namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A passive view. Binds to a view model, reflects its state onto a
	/// display target, forwards user input to commands.
	/// Bind/unbind are teardown-class operations: they resolve and subscribe
	/// (bind) or unsubscribe and release (unbind). Frequent activation /
	/// deactivation (e.g. window toggling) is handled by the lifetime
	/// initialize/cleanup phases, NOT by unbind.
	/// </summary>
	public interface IView
	{
		/// <summary>
		/// The currently bound view model. Null when unbound.
		/// </summary>
		IViewModel ViewModel { get; }

		/// <summary>
		/// Binds the view to a view model. If the view is already bound,
		/// unbinds first. Resolves properties and commands, subscribes to
		/// them, and replays current values.
		/// </summary>
		void Bind(
			IViewModel viewModel);

		/// <summary>
		/// Unbinds the view: unsubscribes everything and releases the view
		/// model reference. Idempotent.
		/// </summary>
		void Unbind();
	}
}
