using System;
using System.Collections;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="CollectionVisitor"/> — handwritten.
	/// </summary>
	public partial class CollectionVisitor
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
			if (!(visitableObject is IList list))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT A LIST: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var elementType = GetElementType(visitableType);

			if (!await serializer.SerializeAsync<string>(
				typeResolver.Resolve(elementType),
				asyncContext))
			{
				return false;
			}

			if (!await serializer.SerializeAsync<int>(
				list.Count,
				asyncContext))
			{
				return false;
			}

			foreach (var element in list)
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
					.LogError($"COULD NOT RESOLVE COLLECTION ELEMENT TYPE: {elementTypeName}");

				return (false, default);
			}

			var (countOk, count) = await serializer.DeserializeAsync<int>(asyncContext);

			if (!countOk)
			{
				return (false, default);
			}

			var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(elementType);

			var list = (IList)Activator.CreateInstance(listType);

			for (int i = 0; i < count; i++)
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

				list.Add(element);
			}

			return (true, list);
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
		public async Task<bool> VisitPopulateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			// D3: load fresh, then Clear + re-add into the existing target
			var (success, freshObject) = await VisitLoadAsync(
				serializer,
				visitableType,
				asyncContext);

			if (!success)
			{
				return false;
			}

			if (!(visitableObject is IList targetList)
				|| !(freshObject is IList freshList))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A LIST: {visitableType.Name}");

				return false;
			}

			targetList.Clear();

			foreach (var element in freshList)
			{
				targetList.Add(element);
			}

			return true;
		}

		#endregion

		#endregion
	}
}
