namespace HereticalSolutions.Stateful
{
	//TODO: consider implementing for
	// - Pools
	// - Blackboards
	// - Collections
	// - Repositories (done?)
	// - DAGs
	// - Others
	public interface IGenericClonable<TCloneType>
	{
		TCloneType Clone();
	}
}