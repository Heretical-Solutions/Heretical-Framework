namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Context handed to <see cref="IAssetMaterializer{TPayload,TProduct}"/>
	/// implementations: materializers wrap or instantiate with sub-asset references
	/// resolved through the runtime. Wraps the runtime
	/// the acquire ran on so a materializer can resolve its payload's
	/// dependencies through the manager (chainlink-aware name resolution,
	/// refcounted leases) instead of deserializing them directly.
	/// </summary>
	public interface IMaterializeContext
	{
		/// <summary>
		/// The runtime that owns the payload being materialized. Materializers
		/// acquire their dependencies through it (chainlink-aware name
		/// resolution, refcounted leases) — never deserialize directly.
		/// </summary>
		IAssetRuntime Runtime { get; }

		/// <summary>Guid of the asset whose payload is being materialized.</summary>
		System.Guid Guid { get; }

		/// <summary>Name of the asset whose payload is being materialized.</summary>
		string Name { get; }
	}
}
