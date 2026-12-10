namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Pool of reusable metadata containers.
	/// </summary>
	public interface IMetadataPool
	{
		IMetadataPoolLease Rent();
	}
}
