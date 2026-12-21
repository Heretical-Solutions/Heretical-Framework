using System;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// The runtime's view of a registered <see cref="IAssetMaterializer{TPayload,TProduct}"/>:
	/// a type-erased adapter that validates the payload type before invoking the
	/// typed materializer. Internal — materializers are registered
	/// through <see cref="IAssetMaterializerRegistry"/> and invoked by
	/// <see cref="AssetRuntime"/> only.
	/// </summary>
	internal interface IMaterializerAdapter
	{
		/// <summary>
		/// Materializes the payload. Throws <see cref="AssetTypeMismatchException"/>
		/// when the payload is not of the materializer's declared payload type.
		/// </summary>
		object Materialize(object payload, IMaterializeContext context);
	}

	/// <summary>
	/// Type-erased adapter over one typed <see cref="IAssetMaterializer{TPayload,TProduct}"/>.
	/// </summary>
	internal sealed class MaterializerAdapter<TPayload, TProduct> : IMaterializerAdapter
	{
		private readonly IAssetMaterializer<TPayload, TProduct> _materializer;

		public MaterializerAdapter(IAssetMaterializer<TPayload, TProduct> materializer)
		{
			_materializer = materializer;
		}

		public object Materialize(object payload, IMaterializeContext context)
		{
			if (!(payload is TPayload))
			{
				throw new AssetTypeMismatchException(
					context != null ? context.Guid : Guid.Empty,
					context != null ? context.Name : null,
					typeof(TPayload),
					payload != null ? payload.GetType() : null);
			}

			return _materializer.Materialize((TPayload)payload, context);
		}
	}
}
