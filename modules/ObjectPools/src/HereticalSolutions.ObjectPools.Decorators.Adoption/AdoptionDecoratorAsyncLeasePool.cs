using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools.Decorators.Adoption
{
	/// <summary>
	/// Async variant of <see cref="AdoptionDecoratorLeasePool{T}"/>. Exposes
	/// <see cref="IAsyncLeasePool{T}.TryAdopt"/> through the decorator stack.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class AdoptionDecoratorAsyncLeasePool<T>
		: AAsyncDecoratorLeasePool<T>
	{
		public AdoptionDecoratorAsyncLeasePool(
			IAsyncLeasePool<T> innerPool)
			: base(innerPool)
		{
		}
	}
}
