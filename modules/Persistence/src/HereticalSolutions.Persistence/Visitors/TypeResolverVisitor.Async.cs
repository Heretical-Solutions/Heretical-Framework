using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="TypeResolverVisitor"/> — handwritten.
	/// </summary>
	public partial class TypeResolverVisitor
		: IAsyncSerializationVisitor
	{
		#region IAsyncSerializationVisitor

		#region VisitSave

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitSaveAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			if (!(visitableObject is Type typeToSerialize))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"VISITABLE OBJECT IS NOT A TYPE: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var shortName = typeResolver.Resolve(typeToSerialize);

			if (string.IsNullOrEmpty(shortName))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE TYPE TO PORTABLE NAME: {typeToSerialize.Name}");

				return false;
			}

			return await serializer.SerializeAsync<string>(shortName, asyncContext);
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public async Task<(bool, TVisitable)> VisitLoadAsync<TVisitable>(
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext)
		{
			var (success, visitableObject) = await VisitLoadAsync(
				serializer,
				typeof(TVisitable),
				asyncContext);

			return (success, success ? (TVisitable)visitableObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> VisitLoadAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext)
		{
			var (success, shortName) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!success)
			{
				return (false, default);
			}

			var resolvedType = typeResolver.Resolve(shortName);

			if (resolvedType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE PORTABLE NAME TO TYPE: {shortName}");

				return (false, default);
			}

			return (true, resolvedType);
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitPopulateAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public Task<bool> VisitPopulateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			// Type is immutable — populate is a documented failure (Stage 12.2 P3)
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					"POPULATE ON Type IS NOT SUPPORTED — Type is immutable; deserialize and assign into the holder");

			return Task.FromResult(false);
		}

		#endregion

		#endregion
	}
}
