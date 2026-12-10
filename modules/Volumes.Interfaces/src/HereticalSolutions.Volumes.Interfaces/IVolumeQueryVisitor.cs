namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Allocation-free registry query callback.
	/// </summary>
	public interface IVolumeQueryVisitor
	{
		/// <summary>Return false to early-out the query.</summary>
		bool Visit(IVolumeInstance instance);
	}
}
