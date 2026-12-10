using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A type that knows how to serialize/populate itself asynchronously.
	/// </summary>
	public interface IAsyncSerializationVisitable
	{
		/// <summary>Asynchronously serializes this instance.</summary>
		Task<bool> AcceptSaveAsync(
			IAsyncSerializationVisitor visitor,
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously populates this instance in place.</summary>
		Task<bool> AcceptPopulateAsync(
			IAsyncSerializationVisitor visitor,
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext);
	}
}
