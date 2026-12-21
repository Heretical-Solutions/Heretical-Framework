using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Read-only view over the runtime asset manager: identity and
	/// bookkeeping queries. Loading goes through the writable interface.
	/// </summary>
	public interface IReadOnlyAssetRuntime
	{
		/// <summary>
		/// Tries to find a registered asset record by guid.
		/// </summary>
		bool TryGet(Guid guid, out IAssetRecord record);

		/// <summary>
		/// Tries to resolve a name to an asset record. Chainlink-aware:
		/// a manifest chainlink is resolved to its first available variant (lowest
		/// priority value wins); otherwise same-name entries resolve to the
		/// highest-priority mount.
		/// </summary>
		bool TryGet(string name, out IAssetRecord record);

		/// <summary>
		/// Returns the full merged variant list for a name: all
		/// manifest chainlink variants plus same-named entries, merged across all
		/// mounted archives, chainlink variants first (ascending priority), then
		/// same-name entries (descending mount priority). Empty when the name is
		/// not registered.
		/// </summary>
		IReadOnlyList<IAssetRecord> GetVariants(string name);

		/// <summary>All currently loaded (refcount &gt; 0) asset records.</summary>
		IEnumerable<IAssetRecord> Loaded { get; }
	}
}
