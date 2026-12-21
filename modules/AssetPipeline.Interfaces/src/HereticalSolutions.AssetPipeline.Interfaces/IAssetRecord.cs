using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Read-only view over one registered asset record. Records are
	/// identity + bookkeeping views; payloads are obtained through
	/// <see cref="IAssetRef{T}"/> leases.
	/// </summary>
	public interface IAssetRecord
	{
		/// <summary>Stable asset guid (baked, never minted at mount).</summary>
		Guid Guid { get; }

		/// <summary>Asset name (used by name / chainlink resolution).</summary>
		string Name { get; }

		/// <summary>Type tag (opaque format tag chosen by the baker).</summary>
		string TypeTag { get; }

		/// <summary>The immutable link record describing the payload source.</summary>
		AssetLink Link { get; }

		/// <summary>
		/// Priority of the owning archive's mount (or the variant priority inside
		/// a manifest chainlink, whichever is more specific). Higher wins
		/// same-name resolution.
		/// </summary>
		int Priority { get; }

		/// <summary>Name of the archive (or host) that registered this record.</summary>
		string OwnerName { get; }

		/// <summary>True while at least one lease holds the payload loaded.</summary>
		bool IsLoaded { get; }

		/// <summary>Number of live <see cref="IAssetRef{T}"/> leases on this asset.</summary>
		int ActiveReferenceCount { get; }
	}
}
