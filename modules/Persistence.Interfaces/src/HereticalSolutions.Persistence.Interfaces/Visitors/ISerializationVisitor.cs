using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous whole-object visitor: per-type custom serialization logic.
	/// Visitors own decomposition (object → DTO/primitives), reconstruction, and
	/// populate semantics. They re-enter the pipeline through the serializer
	/// passed to each Visit method.
	/// </summary>
	/// <remarks>
	/// <see cref="CanVisit"/> takes no serializer — the outcome depends only on
	/// the type/value being visited.
	/// </remarks>
	public interface ISerializationVisitor
	{
		#region CanVisit

		/// <summary>Whether this visitor handles the given value's type.</summary>
		bool CanVisit<TVisitable>(
			TVisitable visitable);

		/// <summary>Whether this visitor handles the given type.</summary>
		bool CanVisit(
			Type visitableType,
			object visitableObject);

		#endregion

		#region VisitSave

		/// <summary>Serializes the value through the serializer's current command.</summary>
		bool VisitSave<TVisitable>(
			ISerializer serializer,
			TVisitable visitable);

		/// <summary>Serializes the value as the given type.</summary>
		bool VisitSave(
			ISerializer serializer,
			Type visitableType,
			object visitableObject);

		#endregion

		#region VisitLoad

		/// <summary>Deserializes a value through the serializer's current command.</summary>
		bool VisitLoad<TVisitable>(
			ISerializer serializer,
			out TVisitable visitable);

		/// <summary>Deserializes a value of the given type.</summary>
		bool VisitLoad(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject);

		#endregion

		#region VisitPopulate

		/// <summary>
		/// Populates the target in place. The visitor defines the mutation
		/// semantics (e.g. collections Clear+re-add).
		/// </summary>
		bool VisitPopulate<TVisitable>(
			ISerializer serializer,
			TVisitable visitable);

		/// <summary>Populates the target of the given type in place.</summary>
		bool VisitPopulate(
			ISerializer serializer,
			Type visitableType,
			object visitableObject);

		#endregion
	}
}
