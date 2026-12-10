namespace HereticalSolutions.Synchronization
{
	/// <summary>
	/// An object that can be driven by a synchronization pulse carrying a delta value
	/// (for example, elapsed time in seconds).
	/// </summary>
	/// <typeparam name="TDelta">The type of the delta value.</typeparam>
	public interface ISynchronizableWithDelta<TDelta>
	{
		void Synchronize(
			TDelta delta);
	}
}
