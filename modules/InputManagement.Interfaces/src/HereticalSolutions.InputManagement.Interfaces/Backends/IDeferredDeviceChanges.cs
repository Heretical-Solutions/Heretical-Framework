namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Optional backend capability for threaded polling: device
	/// connect/disconnect detected on the input thread is deferred and applied
	/// on the main thread. The manager calls
	/// <see cref="ApplyPendingDeviceChanges"/> during its main-thread Update,
	/// before draining events.
	/// </summary>
	public interface IDeferredDeviceChanges
	{
		/// <summary>
		/// Applies any device connect/disconnect deferred from the input
		/// thread. Main thread only.
		/// </summary>
		void ApplyPendingDeviceChanges();
	}
}
