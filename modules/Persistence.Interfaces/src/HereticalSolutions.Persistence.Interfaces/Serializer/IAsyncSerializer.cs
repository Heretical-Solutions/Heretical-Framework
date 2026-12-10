using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous whole-object serializer. Mirrors <see cref="ISerializer"/>
	/// with async signatures. Async-ness lives at the medium edge: the
	/// visitor/format work is the same pipeline, mediums that are genuinely
	/// IO-bound implement async IO natively; mediums that aren't may pass
	/// through synchronously.
	/// </summary>
	/// <remarks>
	/// If a component in the chain does not support async and the command
	/// carries <see cref="IFallbackToSyncArgument"/>, the call falls back to the
	/// synchronous pipeline; otherwise it fails with a logged error.
	/// </remarks>
	public interface IAsyncSerializer
		: ISerializerWithMediumControls,
		  ISerializerWithCommandStack,
		  IHasIODestination,
		  IHasReadWriteControl
	{
		#region Serialize

		/// <summary>
		/// Asynchronously serializes the value through the current command's pipeline.
		/// </summary>
		Task<bool> SerializeAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Asynchronously serializes the value as the given type.
		/// </summary>
		Task<bool> SerializeAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Deserialize

		/// <summary>
		/// Asynchronously deserializes a value from the current command's pipeline.
		/// </summary>
		Task<(bool, TValue)> DeserializeAsync<TValue>(
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Asynchronously deserializes a value of the given type.
		/// </summary>
		Task<(bool, object)> DeserializeAsync(
			Type valueType,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Populate

		/// <summary>
		/// Asynchronously populates an existing target, mutating it in place.
		/// </summary>
		Task<bool> PopulateAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Asynchronously populates an existing target of the given type.
		/// </summary>
		Task<bool> PopulateAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext);

		#endregion
	}
}
