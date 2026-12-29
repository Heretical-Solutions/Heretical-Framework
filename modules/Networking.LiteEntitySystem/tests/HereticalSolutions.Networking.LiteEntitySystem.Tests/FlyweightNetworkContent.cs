using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The static-catalog network-proof network schema: the class-id enum both
	/// sides register identically. The catalog anchor carries the catalog
	/// manifest; the three replica shapes carry the three replication approaches
	/// the bandwidth comparison measures (full-default payload, prototype key,
	/// flyweight catalog reference).
	/// </summary>
	public enum FlyweightProofEntities : ushort
	{
		CatalogAnchor,
		FlyweightReplica,
		FullDefaultReplica,
		PrototypeKeyReplica,
	}

	/// <summary>
	/// Builds the shared static-catalog proof schema for server and clients.
	/// </summary>
	public static class FlyweightTypes
	{
		/// <summary>Builds the proof schema.</summary>
		public static EntityTypesMap<FlyweightProofEntities> Build() =>
			new EntityTypesMap<FlyweightProofEntities>()
				.Register(FlyweightProofEntities.CatalogAnchor, e => new FlyweightCatalogAnchorEntity(e))
				.Register(FlyweightProofEntities.FlyweightReplica, e => new FlyweightReplicaEntity(e))
				.Register(FlyweightProofEntities.FullDefaultReplica, e => new FullDefaultReplicaEntity(e))
				.Register(FlyweightProofEntities.PrototypeKeyReplica, e => new PrototypeKeyReplicaEntity(e));
	}

	/// <summary>
	/// The replicated catalog anchor: carries the catalog manifest (schema
	/// version, catalog version, manifest hash) over the reliable replication
	/// stream so every client receives it before any binding reference
	/// resolves. The consumer's anchor type owns the replicated field shape; the
	/// manifest seam keeps the exchange independent of it.
	/// </summary>
	public sealed class FlyweightCatalogAnchorEntity : EntityLogic, IFlyweightCatalogAnchor
	{
		/// <summary>The replicated catalog schema version.</summary>
		public SyncVar<int> SchemaVersion = new SyncVar<int>();

		/// <summary>The replicated catalog version.</summary>
		public SyncVar<uint> CatalogVersion = new SyncVar<uint>();

		/// <summary>The replicated catalog manifest hash (unmanaged packing).</summary>
		public SyncVar<CatalogManifestHash> ManifestHash = new SyncVar<CatalogManifestHash>();

		/// <summary>Creates the catalog anchor.</summary>
		public FlyweightCatalogAnchorEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		public void WriteCatalogManifest(int schemaVersion, uint catalogVersion, CatalogManifestHash manifestHash)
		{
			SchemaVersion.Value = schemaVersion;
			CatalogVersion.Value = catalogVersion;
			ManifestHash.Value = manifestHash;
		}

		/// <inheritdoc/>
		public bool TryReadCatalogManifest(out int schemaVersion, out uint catalogVersion, out CatalogManifestHash manifestHash)
		{
			schemaVersion = SchemaVersion.Value;
			catalogVersion = CatalogVersion.Value;
			manifestHash = ManifestHash.Value;
			return true;
		}
	}

	/// <summary>
	/// The flyweight replica (catalog-reference arm): carries the compact catalog
	/// alias the binding replicates as, the binding's inline suppression mask,
	/// and the ordinary local state. It never carries the full record payload —
	/// the client resolves the alias against its catalog.
	/// </summary>
	public sealed class FlyweightReplicaEntity : EntityLogic
	{
		/// <summary>The replicated catalog alias the binding references.</summary>
		public SyncVar<int> CatalogAlias = new SyncVar<int>();

		/// <summary>The replicated inline suppression mask of the binding.</summary>
		public SyncVar<ulong> SuppressionMask = new SyncVar<ulong>();

		/// <summary>The replicated local world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated local world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>
		/// A field gated by the first sync group, proving the catalog reference
		/// rides the existing replication path while sync-group visibility still
		/// gates its own field.
		/// </summary>
		[SyncVarFlags(SyncFlags.SyncGroup1)]
		public SyncVar<float> GatedHealth = new SyncVar<float>();

		/// <summary>The number of catalog-alias updates delivered to this instance.</summary>
		public int AliasSyncCount;

		/// <summary>The last catalog alias observed by this instance.</summary>
		public int LastAlias = -1;

		/// <summary>Creates the flyweight replica.</summary>
		public FlyweightReplicaEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		protected override void RegisterRPC(ref RPCRegistrator r)
		{
			base.RegisterRPC(ref r);
			r.BindOnChange(this, ref CatalogAlias, OnAliasSynced);
		}

		private void OnAliasSynced(int value)
		{
			LastAlias = value;
			AliasSyncCount++;
		}
	}

	/// <summary>
	/// The full-default replica (naive baseline arm): carries the full record
	/// payload as synced fields plus the ordinary local state. The payload is
	/// resent per entity at construction and full-state synchronization — the
	/// cost the catalog-reference approach avoids.
	/// </summary>
	public sealed class FullDefaultReplicaEntity : EntityLogic
	{
		/// <summary>Payload field 0.</summary>
		public SyncVar<float> Payload0 = new SyncVar<float>();

		/// <summary>Payload field 1.</summary>
		public SyncVar<float> Payload1 = new SyncVar<float>();

		/// <summary>Payload field 2.</summary>
		public SyncVar<float> Payload2 = new SyncVar<float>();

		/// <summary>Payload field 3.</summary>
		public SyncVar<float> Payload3 = new SyncVar<float>();

		/// <summary>Payload field 4.</summary>
		public SyncVar<float> Payload4 = new SyncVar<float>();

		/// <summary>Payload field 5.</summary>
		public SyncVar<float> Payload5 = new SyncVar<float>();

		/// <summary>Payload field 6.</summary>
		public SyncVar<float> Payload6 = new SyncVar<float>();

		/// <summary>Payload field 7.</summary>
		public SyncVar<float> Payload7 = new SyncVar<float>();

		/// <summary>The replicated local world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated local world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>Creates the full-default replica.</summary>
		public FullDefaultReplicaEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}

	/// <summary>
	/// The prototype-key replica (current-baseline arm): carries the compact
	/// prototype key the existing adapter path replicates plus the ordinary
	/// local state — the real baseline the flyweight approach is measured
	/// against.
	/// </summary>
	public sealed class PrototypeKeyReplicaEntity : EntityLogic
	{
		/// <summary>The replicated prototype key.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		/// <summary>The replicated local world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated local world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>Creates the prototype-key replica.</summary>
		public PrototypeKeyReplicaEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}
}