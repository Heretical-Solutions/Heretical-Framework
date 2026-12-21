using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// The runtime asset manager: mount/unmount over
	/// <see cref="IAssetArchive"/> and refcounted loading leases. Mount never
	/// mints guids — exactly the baked guids are registered, so a guid cached
	/// before unmount is valid again after remount.
	/// </summary>
	public interface IAssetRuntime : IReadOnlyAssetRuntime, IAssetMaterializerRegistry
	{
		/// <summary>
		/// Mounts an archive: registers every manifest entry at its baked guid,
		/// its chainlinks, and its dependency edges. The manifest is validated
		/// before anything is registered (duplicate guids against the already
		/// mounted set, dangling dependency/chainlink targets, dependency
		/// cycles — bake-time gate re-asserted at mount). On rejection nothing is
		/// registered.
		/// </summary>
		/// <param name="archive">The archive to mount (ownership stays with the caller).</param>
		/// <param name="priority">
		/// Mount priority; higher wins same-name resolution. Chainlink variants
		/// declared in the manifest use their own baked priorities.
		/// </param>
		bool Mount(IAssetArchive archive, int priority = 0);

		/// <summary>
		/// Unmounts an archive. Refuses while any of its assets are still
		/// referenced (directly or transitively as a dependency of another loaded
		/// asset); the offenders are named in the returned result. Nothing is
		/// unregistered on refusal.
		/// </summary>
		UnmountResult Unmount(IAssetArchive archive);

		/// <summary>
		/// Acquires a typed lease on an asset, loading the payload through its
		/// link: ranged read from the owning archive → payload deserialization via
		/// the deserializer registered for the entry's type tag → cached payload.
		/// Dependencies declared in the manifest are acquired transitively.
		/// Returns null when no asset with <paramref name="guid"/> is registered;
		/// throws <see cref="AssetTypeMismatchException"/> when the loaded payload
		/// is not assignable to <typeparamref name="T"/>.
		/// </summary>
		IAssetRef<T> Acquire<T>(Guid guid);

		/// <summary>
		/// Acquires an untyped lease on an asset (see <see cref="Acquire{T}(Guid)"/>).
		/// </summary>
		IAssetRef<object> Acquire(Guid guid);

		/// <summary>
		/// Acquires a typed lease by name, resolving chainlink-aware
		/// (highest-priority variant; see <see cref="IReadOnlyAssetRuntime.TryGet(string, out IAssetRecord)"/>).
		/// Returns null when the name is not registered.
		/// </summary>
		IAssetRef<T> Acquire<T>(string name);

		/// <summary>
		/// Starts an asynchronous acquire: the payload bytes are read
		/// and deserialized on a worker thread where the type tag's deserializer
		/// declares thread affinity (<see cref="IPayloadDeserializer.CanDeserializeOffMainThread"/>);
		/// completion is marshalled through the runtime's posted-callback pump
		/// (<c>TickAsyncCompletions</c> on <c>AssetRuntime</c>), which the
		/// host ticks per frame. The returned handle owns the lease until
		/// <see cref="IAsyncAssetRef{T}.Result"/> transfers it; cancelling or
		/// disposing the handle releases the lease (cancel = release semantics).
		/// Returns null when no asset with <paramref name="guid"/> is registered.
		/// </summary>
		IAsyncAssetRef<T> AcquireAsync<T>(Guid guid);

		/// <summary>
		/// Starts an asynchronous acquire by name (chainlink-aware; see
		/// <see cref="AcquireAsync{T}(Guid)"/>). Returns null when the name is
		/// not registered.
		/// </summary>
		IAsyncAssetRef<T> AcquireAsync<T>(string name);

		/// <summary>
		/// Registers a deserializer for a type tag. Registration is a
		/// composition-root act; entries whose type tag has no registered
		/// deserializer fall back to <c>RawBytesDeserializer</c>.
		/// </summary>
		void RegisterDeserializer(string typeTag, IPayloadDeserializer deserializer);

		/// <summary>
		/// Removes the deserializer registered for a type tag. Returns false when
		/// none was registered.
		/// </summary>
		bool UnregisterDeserializer(string typeTag);
	}
}
