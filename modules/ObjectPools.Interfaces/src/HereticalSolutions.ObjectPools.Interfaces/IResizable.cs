namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool that can grow using its internally-configured growth policy.
	/// </summary>
	public interface IResizable
	{
		/// <summary>
		/// Grows the pool by an amount determined by its growth policy, clamped by
		/// its maximum capacity.
		/// </summary>
		void Resize();
	}
}
