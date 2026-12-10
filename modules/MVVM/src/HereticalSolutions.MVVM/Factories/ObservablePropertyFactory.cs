namespace HereticalSolutions.MVVM.Factories
{
	/// <summary>
	/// Factory for observable properties. Returns interface types.
	/// </summary>
	public static class ObservablePropertyFactory
	{
		public static IObservableProperty<T> Create<T>(
			T initialValue = default)
		{
			return new ObservableProperty<T>(
				initialValue);
		}

		public static IObservableProperty<T> Create<T>(
			T initialValue,
			ObservableSource<T> source,
			ObservableSink<T> sink = null)
		{
			return new ObservableProperty<T>(
				initialValue,
				source,
				sink);
		}
	}
}
