namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// Configuration for <see cref="AssetRuntime"/>.
	/// </summary>
	public sealed class AssetRuntimeSettings
	{
		/// <summary>
		/// Content root that <see cref="OSLink"/> payloads are resolved against
		/// (file reads are resolved relative to this configured root). May be
		/// null — OS links then fail to load explicitly.
		/// </summary>
		public string ContentRoot { get; set; }

		/// <summary>
		/// Maximum alias-resolution depth (Symlink/Hardlink chains) before a load
		/// fails explicitly. Guards against pathological alias cycles that slipped
		/// past manifest validation. Default 32.
		/// </summary>
		public int MaxAliasDepth { get; set; }

		/// <summary>
		/// Worker scheduler for <see cref="AssetRuntime.AcquireAsync{T}(System.Guid)"/>
		/// Null (the default) uses <see cref="TaskWorkScheduler"/>
		/// (Task.Run-backed). Hosts with a ticket-backed or otherwise managed
		/// worker pool inject their <see cref="IWorkScheduler"/> implementation here.
		/// </summary>
		public IWorkScheduler WorkScheduler { get; set; }

		/// <summary>
		/// Creates the settings with defaults.
		/// </summary>
		public AssetRuntimeSettings()
		{
			ContentRoot = null;
			MaxAliasDepth = 32;
			WorkScheduler = null;
		}
	}
}
