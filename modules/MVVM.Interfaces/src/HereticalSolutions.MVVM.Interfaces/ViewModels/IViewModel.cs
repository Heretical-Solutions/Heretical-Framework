namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A view model: a string-keyed catalogue of observable properties and
	/// commands. All retrieval is Try-based: a missing key OR a type mismatch
	/// returns false, never throws.
	/// Keys should be exposed as public const string fields on the concrete
	/// view model type.
	/// </summary>
	public interface IViewModel
	{
		/// <summary>
		/// Attempts to get an observable property by key.
		/// Returns false on missing key or type mismatch.
		/// </summary>
		bool TryGetObservable<T>(
			string key,
			out IObservableProperty<T> observable);

		/// <summary>
		/// Attempts to get a parameterless command by key.
		/// Returns false on missing key.
		/// </summary>
		bool TryGetCommand(
			string key,
			out ICommand command);

		/// <summary>
		/// Attempts to get a typed command by key.
		/// Returns false on missing key or type mismatch.
		/// </summary>
		bool TryGetCommand<T>(
			string key,
			out ICommand<T> command);
	}
}
