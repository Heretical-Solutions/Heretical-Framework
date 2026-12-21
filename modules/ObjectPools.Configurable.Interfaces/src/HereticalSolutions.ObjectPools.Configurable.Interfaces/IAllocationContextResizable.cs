using HereticalSolutions.Allocations;

namespace HereticalSolutions.ObjectPools
{
	public interface IAllocationContextResizable<T>
	{
		void Resize(
			IAllocationContext<T> allocationContext);
	}
}
