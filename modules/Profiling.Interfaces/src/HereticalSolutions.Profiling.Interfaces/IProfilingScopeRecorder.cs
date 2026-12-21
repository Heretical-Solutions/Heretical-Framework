namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Internal recording seam for <see cref="ProfilingScope"/>. The concrete
	/// marker implementation in the HereticalSolutions.Profiling assembly
	/// implements this interface (the contract assembly declares it
	/// <c>internal</c> and links the implementation assembly via
	/// <c>InternalsVisibleTo</c>), so a disposed scope can record its elapsed
	/// time and allocation delta without the scope struct referencing the
	/// implementation type or the public <see cref="IProfilingMarker"/> surface.
	/// </summary>
	internal interface IProfilingScopeRecorder
	{
		/// <summary>
		/// Records a completed scope's elapsed time and allocated bytes.
		/// </summary>
		/// <param name="elapsedTicks">
		/// Elapsed ticks between scope begin and dispose.
		/// </param>
		/// <param name="allocatedBytes">
		/// GC bytes allocated on the calling thread across the scope.
		/// </param>
		void RecordScope(
			long elapsedTicks,
			long allocatedBytes);
	}
}