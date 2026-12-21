using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Read-only view over an archive manifest: entries, chainlinks, dependency
	/// edges. Concrete archives may additionally expose O(1) path/guid lookups.
	/// </summary>
	public interface IReadOnlyArchiveManifest
	{
		/// <summary>All entries in the manifest, in serialized (path-sorted) order.</summary>
		IReadOnlyList<ArchiveEntry> Entries { get; }

		/// <summary>All chainlink records (name → priority-ordered variants).</summary>
		IReadOnlyList<ChainlinkRecord> Chainlinks { get; }

		/// <summary>All dependency edges (guid → guid[]).</summary>
		IReadOnlyList<DependencyEdge> Dependencies { get; }
	}
}
