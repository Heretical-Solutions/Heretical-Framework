using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="ArrayVisitor"/> — handwritten.
	/// </summary>
	public partial class ArrayVisitor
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
			if (!(visitableObject is Array array))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT AN ARRAY: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var elementType = visitableType.GetElementType() ?? typeof(object);

			if (!await serializer.SerializeAsync<string>(
				typeResolver.Resolve(elementType),
				asyncContext))
			{
				return false;
			}

			if (!await serializer.SerializeAsync<int>(
				array.Length,
				asyncContext))
			{
				return false;
			}

			foreach (var element in array)
			{
				if (!await ObjectDiscriminatorAsync.WriteDiscriminatedAsync(
					serializer,
					elementType,
					element,
					typeResolver,
					logger,
					asyncContext))
				{
					return false;
				}
			}

			return true;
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
			var (elementTypeOk, elementTypeName) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!elementTypeOk)
			{
				return (false, default);
			}

			var elementType = typeResolver.Resolve(elementTypeName);

			if (elementType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE ARRAY ELEMENT TYPE: {elementTypeName}");

				return (false, default);
			}

			var (lengthOk, length) = await serializer.DeserializeAsync<int>(asyncContext);

			if (!lengthOk)
			{
				return (false, default);
			}

			var array = Array.CreateInstance(elementType, length);

			for (int i = 0; i < length; i++)
			{
				var (elementOk, element) = await ObjectDiscriminatorAsync.ReadDiscriminatedAsync(
					serializer,
					elementType,
					typeResolver,
					logger,
					asyncContext);

				if (!elementOk)
				{
					return (false, default);
				}

				array.SetValue(element, i);
			}

			return (true, array);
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
			// Arrays cannot be resized in place (Stage 4.2 ruling) — documented failure
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					$"POPULATE ON ROOT ARRAY {visitableType.Name} IS NOT SUPPORTED — " +
					$"arrays cannot be resized in place; deserialize and assign into the holder");

			return Task.FromResult(false);
		}

		#endregion

		#endregion
	}
}
