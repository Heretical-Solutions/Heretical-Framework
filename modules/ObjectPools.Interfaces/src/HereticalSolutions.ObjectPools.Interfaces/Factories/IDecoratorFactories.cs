namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Marker bundle for decorator factories. Concrete decorator factory
	/// interfaces are defined per decorator in their own modules (Stage 4) and
	/// composed under this bundle so a consumer injects one object rather than
	/// many individual factories.
	/// </summary>
	public interface IDecoratorFactories
	{
	}
}
