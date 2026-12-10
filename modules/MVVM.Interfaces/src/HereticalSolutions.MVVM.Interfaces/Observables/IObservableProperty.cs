namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// A typed, mutable observable value cell.
	/// Setting the value to an equal value (per
	/// <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/>)
	/// does not notify subscribers and does not invoke the sink.
	/// Notification is re-entrancy safe: setting the value from inside a
	/// change handler stores the new value and coalesces a follow-up
	/// notification instead of recursing.
	/// </summary>
	/// <typeparam name="T">The type of the observed value.</typeparam>
	public interface IObservableProperty<T>
		: IReadOnlyObservableProperty<T>
	{
		/// <summary>
		/// The current value. Setting an equal value is a no-op.
		/// </summary>
		new T Value { get; set; }

		/// <summary>
		/// Attempts to set the value from an untyped source.
		/// Returns false and leaves the value untouched on type mismatch.
		/// Never throws on a wrong type.
		/// </summary>
		bool TrySetObjectValue(
			object value);

		/// <summary>
		/// Returns the current value boxed as object.
		/// </summary>
		object GetObjectValue();

		/// <summary>
		/// Re-reads the value from the backing source (if any) and updates
		/// the property if it changed. No-op when no source is wired.
		/// </summary>
		void PollValue();

		/// <summary>
		/// Resets the value to default. Does NOT unsubscribe listeners and
		/// does NOT remove the source/sink wiring.
		/// </summary>
		void ClearValue();
	}
}
