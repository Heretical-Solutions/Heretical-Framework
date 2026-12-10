namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Pull-sync source for an observable property. Receives the current
	/// value (allows allocation-free reuse of reference-type instances) and
	/// outputs the new value. The returned value is assigned to the property
	/// ONLY if the delegate returns true.
	/// </summary>
	/// <returns>True if the value changed and should be applied.</returns>
	public delegate bool ObservableSource<T>(
		T currentValue,
		out T newValue);

	/// <summary>
	/// Push-sync sink for an observable property. Invoked after the value
	/// actually changed, before listeners are notified.
	/// </summary>
	public delegate void ObservableSink<T>(
		T newValue);
}
