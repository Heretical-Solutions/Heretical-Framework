namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Marker argument: when a component in the chain does not support the
	/// requested variant (async/block), fall back to the synchronous pipeline
	/// instead of failing.
	/// </summary>
	public interface IFallbackToSyncArgument
	{
	}
}
