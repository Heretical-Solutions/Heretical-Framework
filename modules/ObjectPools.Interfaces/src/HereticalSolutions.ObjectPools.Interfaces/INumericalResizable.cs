namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool that can grow by an explicit number of additional elements.
	/// </summary>
	public interface INumericalResizable
	{
		/// <summary>
		/// Grows the pool by <paramref name="additionalAmount"/> elements, clamped
		/// by its maximum capacity.
		/// </summary>
		/// <param name="additionalAmount">The number of additional elements.</param>
		void Resize(
			int additionalAmount);
	}
}
