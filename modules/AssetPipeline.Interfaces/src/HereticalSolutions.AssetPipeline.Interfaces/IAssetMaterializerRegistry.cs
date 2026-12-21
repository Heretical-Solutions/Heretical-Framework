namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Composition-root registry for <see cref="IAssetMaterializer{TPayload,TProduct}"/>
	/// instances — the host maps type tags to materializers.
	/// Implemented by <c>AssetRuntime</c>; registration is a composition-root act
	/// exactly like <see cref="IAssetRuntime.RegisterDeserializer"/> — wire
	/// materializers before mounting archives that carry the tags they handle.
	/// </summary>
	public interface IAssetMaterializerRegistry
	{
		/// <summary>
		/// Registers a materializer for a type tag. The entry's type tag selects
		/// both the payload deserializer and (when present) the materializer; a
		/// tag with a deserializer but no materializer keeps its deserialized
		/// payload as the product (DTO payloads for POCO hosts).
		/// </summary>
		void RegisterMaterializer<TPayload, TProduct>(
			IAssetMaterializer<TPayload, TProduct> materializer);

		/// <summary>
		/// Removes the materializer registered for a type tag. Returns false when
		/// none was registered. Already-cached products are unaffected — the
		/// registration only shapes subsequent loads.
		/// </summary>
		bool UnregisterMaterializer(string typeTag);

		/// <summary>
		/// True when a materializer is registered for the type tag.
		/// </summary>
		bool HasMaterializer(string typeTag);
	}
}
