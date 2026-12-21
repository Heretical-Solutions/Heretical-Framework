using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// A dependency edge in the manifest: <see cref="From"/> depends on every guid
	/// in <see cref="Dependencies"/>. Cycles are rejected at manifest-validation
	/// (bake) time, not at load time.
	/// </summary>
	public readonly struct DependencyEdge
	{
		/// <summary>Guid of the dependent asset.</summary>
		public readonly Guid From;

		/// <summary>Guids this asset depends on.</summary>
		public readonly Guid[] Dependencies;

		/// <summary>
		/// Creates the edge record.
		/// </summary>
		public DependencyEdge(Guid from, Guid[] dependencies)
		{
			From = from;
			Dependencies = dependencies;
		}
	}
}
