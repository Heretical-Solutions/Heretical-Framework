namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// The engine-side materialization seam: converts a deserialized
	/// payload into the host's live product (<c>MeshDto → UnityEngine.Mesh</c>,
	/// <c>MaterialDto → UnityEngine.Material</c>, …). Registered per type tag —
	/// the same tag that selected the <see cref="IPayloadDeserializer"/> — at the
	/// runtime composition root (see <c>AssetRuntime.RegisterMaterializer</c>).
	///
	/// <para>Materializers run on the ticking thread, synchronously, immediately
	/// after deserialization (payload deserializers declare thread affinity; the
	/// materialization itself does not — engine objects are always
	/// materialized on the main thread).</para>
	///
	/// <para>Implementations must not retain <c>payload</c> aliases
	/// they cannot keep alive: the runtime caches and hands out the returned
	/// product, so ownership of the product transfers to the runtime (and from
	/// there to whoever holds leases).</para>
	/// </summary>
	/// <typeparam name="TPayload">The deserialized payload type consumed.</typeparam>
	/// <typeparam name="TProduct">The live host product type produced.</typeparam>
	public interface IAssetMaterializer<TPayload, TProduct>
	{
		/// <summary>
		/// The type tag this materializer handles (must match the tag its
		/// deserializer was registered under).
		/// </summary>
		string TypeTag { get; }

		/// <summary>
		/// Produces the live product from the deserialized payload.
		/// </summary>
		TProduct Materialize(TPayload payload, IMaterializeContext context);
	}
}
