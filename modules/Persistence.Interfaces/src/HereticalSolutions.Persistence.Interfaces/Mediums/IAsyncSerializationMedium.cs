using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous typed storage medium. Mediums that are genuinely
	/// IO-bound implement this natively; mediums that aren't may pass through
	/// synchronously — they never emulate async via Task.Run.
	/// </summary>
	public interface IAsyncSerializationMedium
	{
		#region Read

		/// <summary>Asynchronously reads a value from the medium.</summary>
		Task<(bool, TValue)> ReadAsync<TValue>(
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously reads a value of the given type from the medium.</summary>
		Task<(bool, object)> ReadAsync(
			Type valueType,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Write

		/// <summary>Asynchronously writes a value to the medium.</summary>
		Task<bool> WriteAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously writes a value of the given type to the medium.</summary>
		Task<bool> WriteAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Append

		/// <summary>Asynchronously appends a value to the medium.</summary>
		Task<bool> AppendAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously appends a value of the given type to the medium.</summary>
		Task<bool> AppendAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion
	}
}
