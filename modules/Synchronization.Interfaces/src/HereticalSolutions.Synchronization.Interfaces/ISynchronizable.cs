namespace HereticalSolutions.Synchronization
{
	/// <summary>
	/// An object that can be driven by a synchronization pulse without a delta value.
	/// </summary>
	public interface ISynchronizable
	{
		void Synchronize();
	}
}
