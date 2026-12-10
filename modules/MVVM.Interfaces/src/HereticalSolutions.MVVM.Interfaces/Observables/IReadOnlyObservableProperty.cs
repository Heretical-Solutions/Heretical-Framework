namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A read-only observable value cell.
	/// </summary>
	/// <typeparam name="T">The type of the observed value.</typeparam>
	public interface IReadOnlyObservableProperty<T>
		: IPropertyChangedNotifier<T>
	{
		/// <summary>
		/// The current value.
		/// </summary>
		T Value { get; }
	}
}
