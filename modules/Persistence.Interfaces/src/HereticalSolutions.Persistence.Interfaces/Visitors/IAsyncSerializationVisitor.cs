using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous whole-object visitor. Mirrors
	/// <see cref="ISerializationVisitor"/>. Typically generated from the
	/// sync implementation via the variant codegen.
	/// </summary>
	public interface IAsyncSerializationVisitor
	{
		#region CanVisit

		/// <inheritdoc cref="ISerializationVisitor.CanVisit{TVisitable}(TVisitable)"/>
		bool CanVisit<TVisitable>(
			TVisitable visitable);

		/// <inheritdoc cref="ISerializationVisitor.CanVisit(Type, object)"/>
		bool CanVisit(
			Type visitableType,
			object visitableObject);

		#endregion

		#region VisitSave

		/// <summary>Asynchronously serializes the value.</summary>
		Task<bool> VisitSaveAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously serializes the value as the given type.</summary>
		Task<bool> VisitSaveAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext);

		#endregion

		#region VisitLoad

		/// <summary>Asynchronously deserializes a value.</summary>
		Task<(bool, TVisitable)> VisitLoadAsync<TVisitable>(
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously deserializes a value of the given type.</summary>
		Task<(bool, object)> VisitLoadAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext);

		#endregion

		#region VisitPopulate

		/// <summary>Asynchronously populates the target in place.</summary>
		Task<bool> VisitPopulateAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously populates the target of the given type in place.</summary>
		Task<bool> VisitPopulateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext);

		#endregion
	}
}
