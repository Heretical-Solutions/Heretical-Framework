using System;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// <see cref="IMaterializeContext"/> implementation handed to materializers by
	/// <see cref="AssetRuntime"/>: wraps the runtime the acquire ran on so a
	/// materializer can resolve its payload's dependencies through the manager
	/// (wrap or instantiate with sub-asset references resolved through the
	/// runtime) instead of deserializing them directly.
	/// </summary>
	public sealed class MaterializeContext : IMaterializeContext
	{
		/// <summary>Creates the context for one materialization.</summary>
		public MaterializeContext(IAssetRuntime runtime, Guid guid, string name)
		{
			Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
			Guid = guid;
			Name = name ?? string.Empty;
		}

		/// <inheritdoc/>
		public IAssetRuntime Runtime { get; }

		/// <inheritdoc/>
		public Guid Guid { get; }

		/// <inheritdoc/>
		public string Name { get; }
	}
}
