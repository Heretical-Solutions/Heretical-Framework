using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous whole-object serializer. Entry point of the persistence
	/// pipeline: visitor → format → data converter → medium.
	/// </summary>
	/// <remarks>
	/// Populate mutates the target in place: visitors own the mutation
	/// semantics (collections Clear+re-add; POCOs via compiled member accessor
	/// plans; immutable types produce a new instance assigned into the holder).
	/// All failures are reported as <c>false</c> with ILogger diagnostics —
	/// no exceptions for expected failures (missing file, unknown type,
	/// unsupported capability).
	/// </remarks>
	public interface ISerializer
		: ISerializerWithMediumControls,
		  ISerializerWithCommandStack,
		  IHasIODestination,
		  IHasReadWriteControl
	{
		#region Serialize

		/// <summary>
		/// Serializes the value through the current command's pipeline.
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Serialize<TValue>(
			TValue value);

		/// <summary>
		/// Serializes the value as the given type through the current command's pipeline.
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Serialize(
			Type valueType,
			object valueObject);

		#endregion

		#region Deserialize

		/// <summary>
		/// Deserializes a value from the current command's pipeline.
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Deserialize<TValue>(
			out TValue value);

		/// <summary>
		/// Deserializes a value of the given type from the current command's pipeline.
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Deserialize(
			Type valueType,
			out object valueObject);

		#endregion

		#region Populate

		/// <summary>
		/// Populates an existing target from the current command's pipeline,
		/// mutating it in place. The target's reference identity is preserved
		/// for mutable types; immutable types are a documented no-op failure at
		/// root level (the containing visitor assigns the new instance into the
		/// holder instead).
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Populate<TValue>(
			TValue target);

		/// <summary>
		/// Populates an existing target of the given type from the current
		/// command's pipeline, mutating it in place.
		/// </summary>
		/// <returns><c>true</c> on success; <c>false</c> with a logged error otherwise.</returns>
		bool Populate(
			Type valueType,
			object target);

		#endregion
	}
}
