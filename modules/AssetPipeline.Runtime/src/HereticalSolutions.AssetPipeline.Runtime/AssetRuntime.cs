using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// The runtime asset manager. Mounts archives (manifest-driven
	/// registration — no guid minting), resolves the six link kinds itself (one
	/// resolution path, no second registry), loads payloads through the archive
	/// (ranged read → <see cref="IPayloadDeserializer"/> → cached payload), and
	/// refcounts via <see cref="IAssetRef{T}"/> leases with transitive
	/// acquire/release over the manifest dependency DAG.
	///
	/// Threading: bookkeeping (mount/unmount/acquire/release) is driven by the
	/// ticking thread; async workers read raw payload bytes
	/// and — affinity permitting — deserialize off-thread, and marshal all
	/// bookkeeping mutations through the posted-completion pump
	/// (<see cref="TickAsyncCompletions"/>), which the host ticks. Async handles
	/// (<see cref="AsyncAssetRef{T}"/>) are individually thread-safe.
	/// </summary>
	public sealed class AssetRuntime : IAssetRuntime
	{
		/// <summary>
		/// Mutable per-asset bookkeeping; exposed read-only as
		/// <see cref="IAssetRecord"/>. Internal (not private) so the integrity
		/// checker can audit the bookkeeping tables directly.
		/// </summary>
		internal sealed class AssetState : IAssetRecord
		{
			public Guid Guid;
			public string Name;
			public string TypeTag;
			public AssetLink Link;
			public int Priority;

			/// <summary>Owning archive; null for host-registered in-memory instances.</summary>
			public IAssetArchive Owner;

			public object Payload;
			public int RefCount;

			/// <summary>
			/// Raw payload bytes read ahead by an async worker,
			/// consumed by the next load of this state. Never survives its
			/// completion: the completion re-validates the registration before
			/// consuming, so stale bytes are always dropped with the state.
			/// </summary>
			public byte[] PreStagedBytes;

			Guid IAssetRecord.Guid
			{
				get { return Guid; }
			}

			string IAssetRecord.Name
			{
				get { return Name; }
			}

			string IAssetRecord.TypeTag
			{
				get { return TypeTag; }
			}

			AssetLink IAssetRecord.Link
			{
				get { return Link; }
			}

			int IAssetRecord.Priority
			{
				get { return Priority; }
			}

			string IAssetRecord.OwnerName
			{
				get
				{
					if (Owner != null)
						return Owner.Info.Name ?? string.Empty;

					return "<host>";
				}
			}

			bool IAssetRecord.IsLoaded
			{
				get { return Payload != null; }
			}

			int IAssetRecord.ActiveReferenceCount
			{
				get { return RefCount; }
			}
		}

		/// <summary>One same-name resolution candidate (a mounted entry).</summary>
		internal struct NameCandidate
		{
			public int Priority;
			public AssetState State;
		}

		/// <summary>One mounted chainlink record (mount order preserved for deterministic merges).</summary>
		internal struct MountedChainlink
		{
			public string Name;
			public ChainlinkVariant[] Variants;
		}

		private readonly AssetRuntimeSettings _settings;

		private readonly Dictionary<Guid, AssetState> _byGuid
			= new Dictionary<Guid, AssetState>();

		private readonly Dictionary<string, List<NameCandidate>> _byName
			= new Dictionary<string, List<NameCandidate>>(StringComparer.Ordinal);

		private readonly List<MountedChainlink> _mountedChainlinks
			= new List<MountedChainlink>();

		private readonly Dictionary<IAssetArchive, int> _mountPriorities
			= new Dictionary<IAssetArchive, int>();

		/// <summary>Dependency edges over the mounted set: guid → dependency guids.</summary>
		private readonly Dictionary<Guid, Guid[]> _dependencyEdges
			= new Dictionary<Guid, Guid[]>();

		private readonly Dictionary<string, IPayloadDeserializer> _deserializers
			= new Dictionary<string, IPayloadDeserializer>(StringComparer.Ordinal);

		/// <summary>
		/// Type tag → materializer adapter. Registered at the
		/// composition root; a tag without a materializer keeps its deserialized
		/// payload as the cached product (DTO payloads for POCO hosts).
		/// </summary>
		private readonly Dictionary<string, IMaterializerAdapter> _materializers
			= new Dictionary<string, IMaterializerAdapter>(StringComparer.Ordinal);

		/// <summary>
		/// Worker scheduler for async loads; defaults to
		/// <see cref="TaskWorkScheduler"/> when the settings leave it null.
		/// </summary>
		private readonly IWorkScheduler _workScheduler;

		/// <summary>Posted completion callbacks; drained by <see cref="TickAsyncCompletions"/>.</summary>
		private readonly Queue<Action> _asyncCompletions = new Queue<Action>();

		// Reused alias-resolution scratch (acquire path — no per-acquire allocation
		// after warmup).
		private readonly Stack<Guid> _aliasStack = new Stack<Guid>();
		private readonly HashSet<Guid> _aliasSeen = new HashSet<Guid>();

		/// <summary>
		/// Creates a runtime with default settings.
		/// </summary>
		public AssetRuntime()
			: this(new AssetRuntimeSettings())
		{
		}

		/// <summary>
		/// Creates a runtime with explicit settings.
		/// </summary>
		public AssetRuntime(AssetRuntimeSettings settings)
		{
			_settings = settings ?? new AssetRuntimeSettings();
			_workScheduler = _settings.WorkScheduler ?? TaskWorkScheduler.Instance;
		}

		// ----------------------------------------------------------------
		// IReadOnlyAssetRuntime
		// ----------------------------------------------------------------

		/// <inheritdoc/>
		public bool TryGet(Guid guid, out IAssetRecord record)
		{
			AssetState state;

			if (_byGuid.TryGetValue(guid, out state))
			{
				record = state;
				return true;
			}

			record = null;
			return false;
		}

		/// <inheritdoc/>
		public bool TryGet(string name, out IAssetRecord record)
		{
			if (name == null)
			{
				record = null;
				return false;
			}

			// Manifest chainlink first: first available variant (ascending priority).
			AssetState variant;

			if (TryResolveChainlink(name, out variant))
			{
				record = variant;
				return true;
			}

			// Same-name entries: highest mount priority wins; earlier mount wins ties.
			List<NameCandidate> candidates;

			if (_byName.TryGetValue(name, out candidates) && candidates.Count > 0)
			{
				record = candidates[0].State;
				return true;
			}

			record = null;
			return false;
		}

		/// <inheritdoc/>
		public IReadOnlyList<IAssetRecord> GetVariants(string name)
		{
			List<IAssetRecord> result = new List<IAssetRecord>();

			if (name == null)
				return result;

			// Chainlink variants first (ascending priority, mount order within one
			// priority level), each guid reported once.
			HashSet<Guid> seen = new HashSet<Guid>();

			List<ChainlinkVariant> merged = CollectChainlinkVariants(name);

			for (int i = 0; i < merged.Count; i++)
			{
				Guid guid = merged[i].Guid;

				if (!seen.Add(guid))
					continue;

				AssetState state;

				if (_byGuid.TryGetValue(guid, out state))
					result.Add(state);
			}

			// Then same-named entries (descending mount priority).
			List<NameCandidate> candidates;

			if (_byName.TryGetValue(name, out candidates))
			{
				for (int i = 0; i < candidates.Count; i++)
				{
					AssetState state = candidates[i].State;

					if (seen.Add(state.Guid))
						result.Add(state);
				}
			}

			return result;
		}

		/// <inheritdoc/>
		public IEnumerable<IAssetRecord> Loaded
		{
			get
			{
				foreach (KeyValuePair<Guid, AssetState> pair in _byGuid)
				{
					if (pair.Value.RefCount > 0)
						yield return pair.Value;
				}
			}
		}

		// ----------------------------------------------------------------
		// Mount / unmount
		// ----------------------------------------------------------------

		/// <inheritdoc/>
		public bool Mount(IAssetArchive archive, int priority = 0)
		{
			if (archive == null)
				return false;

			if (_mountPriorities.ContainsKey(archive))
				return false; // already mounted

			IReadOnlyArchiveManifest manifest = archive.Manifest;

			if (manifest == null)
				return false;

			// ---- validation gate (bake-time checks re-asserted at mount) ----

			List<string> errors = ValidateManifest(manifest);

			if (errors.Count > 0)
			{
				throw new AssetMountException(
					archive.Info.Name ?? "<unnamed>",
					errors.ToArray());
			}

			// ---- registration (exactly the baked guids — no minting) ----

			_mountPriorities.Add(archive, priority);

			IReadOnlyList<ArchiveEntry> entries = manifest.Entries;

			for (int i = 0; i < entries.Count; i++)
			{
				ArchiveEntry entry = entries[i];

				AssetState state = new AssetState
				{
					Guid = entry.Guid,
					Name = entry.Name ?? string.Empty,
					TypeTag = entry.TypeTag ?? string.Empty,
					Link = BuildLink(entry),
					Priority = priority,
					Owner = archive,
					Payload = null,
					RefCount = 0,
				};

				_byGuid.Add(entry.Guid, state);

				AddNameCandidate(entry.Name ?? string.Empty, state, priority);
			}

			IReadOnlyList<ChainlinkRecord> chainlinks = manifest.Chainlinks;

			for (int i = 0; i < chainlinks.Count; i++)
			{
				_mountedChainlinks.Add(new MountedChainlink
				{
					Name = chainlinks[i].Name,
					Variants = chainlinks[i].Variants,
				});
			}

			IReadOnlyList<DependencyEdge> dependencies = manifest.Dependencies;

			for (int i = 0; i < dependencies.Count; i++)
			{
				DependencyEdge edge = dependencies[i];

				// Validated above: targets exist, no cycles. A From guid from an
				// archive mounted later wins its own edge entry; edges from a
				// previously mounted archive for the same guid are impossible
				// (guids are globally unique).
				_dependencyEdges[edge.From] = edge.Dependencies ?? new Guid[0];
			}

			return true;
		}

		/// <inheritdoc/>
		public UnmountResult Unmount(IAssetArchive archive)
		{
			if (archive == null)
				throw new ArgumentNullException(nameof(archive));

			if (!_mountPriorities.ContainsKey(archive))
				return UnmountResult.Succeeded();

			// ---- refuse with named offenders ----

			OffendingAsset[] offenders = CollectOffenders(archive);

			if (offenders.Length > 0)
				return UnmountResult.Refused(offenders);

			// ---- unregistration ----

			_mountPriorities.Remove(archive);

			// Entries owned by this archive.
			List<Guid> ownedGuids = null;

			foreach (KeyValuePair<Guid, AssetState> pair in _byGuid)
			{
				if (ReferenceEquals(pair.Value.Owner, archive))
				{
					if (ownedGuids == null)
						ownedGuids = new List<Guid>();

					ownedGuids.Add(pair.Key);
				}
			}

			if (ownedGuids != null)
			{
				for (int i = 0; i < ownedGuids.Count; i++)
				{
					Guid guid = ownedGuids[i];

					AssetState state = _byGuid[guid];

					RemoveNameCandidate(state.Name, state);

					_byGuid.Remove(guid);
				}
			}

			// Chainlinks contributed by this archive (rebuild the mounted list —
			// cheap; mount/unmount are cold paths).
			RebuildChainlinksWithout(archive);

			// Dependency edges owned by this archive. Each edge entry is keyed by
			// its From guid; an edge belongs to the archive that owns From.
			RebuildDependencyEdges();

			return UnmountResult.Succeeded();
		}

		// ----------------------------------------------------------------
		// Acquire
		// ----------------------------------------------------------------

		/// <inheritdoc/>
		public IAssetRef<T> Acquire<T>(Guid guid)
		{
			object payload = AcquireInternal(guid);

			if (payload == null && !_byGuid.ContainsKey(guid))
				return null;

			return LeaseTyped<T>(guid, payload);
		}

		/// <inheritdoc/>
		public IAssetRef<object> Acquire(Guid guid)
		{
			object payload = AcquireInternal(guid);

			if (payload == null && !_byGuid.ContainsKey(guid))
				return null;

			return new AssetRef<object>(this, guid);
		}

		/// <inheritdoc/>
		public IAssetRef<T> Acquire<T>(string name)
		{
			if (name == null)
				return null;

			IAssetRecord record;

			if (!TryGet(name, out record))
				return null;

			return Acquire<T>(record.Guid);
		}

		// ----------------------------------------------------------------
		// Async acquire
		// ----------------------------------------------------------------

		/// <inheritdoc/>
		public IAsyncAssetRef<T> AcquireAsync<T>(Guid guid)
		{
			AssetState state;

			if (!_byGuid.TryGetValue(guid, out state))
				return null; // not registered — mirrors the sync path

			AsyncAssetRef<T> handle = new AsyncAssetRef<T>(this, guid);

			AssetState target = ResolveAliases(state);

			IPayloadDeserializer deserializer;

			bool offThread = false;

			if (target.Link.Kind == AssetLinkKind.VFSLink
				|| target.Link.Kind == AssetLinkKind.OSLink)
			{
				deserializer = ResolveDeserializer(target.TypeTag);
				offThread = deserializer.CanDeserializeOffMainThread;
			}
			else
			{
				// RTLink: no stream work at all — complete on the pump directly.
				deserializer = null;
			}

			AsyncRequest<T> request = new AsyncRequest<T>(
				handle,
				state,
				target,
				deserializer,
				offThread);

			if (offThread)
			{
				// Payload bytes read + deserialized off the ticking thread
				// (read-only inputs: link record, owning archive, settings).
				_workScheduler.Enqueue(() => RunAsyncWorker(request));
			}
			else
			{
				// Main-affinity work (or an immediate-completion RTLink): runs
				// on the next pump tick.
				PostAsyncCompletion(() => RunAsyncMainThreadWork(request));
			}

			return handle;
		}

		/// <inheritdoc/>
		public IAsyncAssetRef<T> AcquireAsync<T>(string name)
		{
			if (name == null)
				return null;

			IAssetRecord record;

			if (!TryGet(name, out record))
				return null;

			return AcquireAsync<T>(record.Guid);
		}

		/// <summary>
		/// Drains the posted async-completion callbacks (completion
		/// marshalling via a posted-callback pump that the host ticks). Call
		/// once per frame from the host's main thread. Returns the number of
		/// callbacks processed.
		/// </summary>
		public int TickAsyncCompletions()
		{
			int processed = 0;

			while (true)
			{
				Action completion;

				lock (_asyncCompletions)
				{
					if (_asyncCompletions.Count == 0)
						return processed;

					completion = _asyncCompletions.Dequeue();
				}

				processed++;

				try
				{
					completion();
				}
				catch
				{
					// Completion bodies never throw by construction (all paths
					// funnel into FaultAsyncHandle). A foreign scheduler-induced
					// throw must not break the pump.
				}
			}
		}

		/// <summary>Posts a completion callback for the next pump tick.</summary>
		internal void PostAsyncCompletion(Action completion)
		{
			lock (_asyncCompletions)
			{
				_asyncCompletions.Enqueue(completion);
			}
		}

		/// <summary>
		/// Worker-side body: reads the payload bytes through the target's link
		/// (ranged archive read / OS content-root read), pre-stages them for the
		/// completion, deserializes off-thread when the deserializer declared
		/// affinity, and posts the completion. Any failure faults the handle —
		/// the worker never touches runtime bookkeeping.
		/// </summary>
		private void RunAsyncWorker<T>(AsyncRequest<T> request)
		{
			AsyncAssetRef<T> handle = request.Handle;

			handle.SetProgress(0.25f); // dispatched / bytes being read

			Exception failure = null;

			object payload = null;

			byte[] bytes = null;

			try
			{
				bytes = PreStagePayloadBytes(request.Target);
			}
			catch (Exception exception)
			{
				failure = exception;
			}

			if (failure == null)
			{
				handle.SetProgress(0.5f); // bytes staged; deserializing

				try
				{
					// Deserialize from the local copy — the staged field may be
					// concurrently cleared by an unload on the ticking thread.
					payload = request.Deserializer.Deserialize(
						new MemoryStream(bytes, false),
						request.Target.TypeTag);
				}
				catch (Exception exception)
				{
					failure = exception;
				}
			}

			if (failure != null)
			{
				// Never let a worker throw into the scheduler.
				PostAsyncCompletion(() => FaultAsyncHandle(handle, failure));
				return;
			}

			handle.SetProgress(0.75f); // deserialized; awaiting completion

			PostAsyncCompletion(() => CompleteAsyncAcquire(request, payload));
		}

		/// <summary>
		/// Ticking-thread body for main-affinity work: reads + deserializes on
		/// the pump thread (RTLink targets short-circuit to their instance),
		/// then completes the acquire inline.
		/// </summary>
		private void RunAsyncMainThreadWork<T>(AsyncRequest<T> request)
		{
			AsyncAssetRef<T> handle = request.Handle;

			AssetState target = request.Target;

			handle.SetProgress(0.5f);

			object payload = null;

			Exception failure = null;

			if (target.Link.Kind == AssetLinkKind.RTLink)
			{
				payload = ((RTLink)target.Link).Instance;

				if (payload == null)
				{
					failure = new AssetLoadException(
						target.Guid,
						target.Name,
						"RTLink has no bound instance.");
				}
			}
			else
			{
				try
				{
					byte[] bytes = PreStagePayloadBytes(target);

					payload = request.Deserializer.Deserialize(
						new MemoryStream(bytes, false),
						target.TypeTag);
				}
				catch (Exception exception)
				{
					failure = exception;
				}
			}

			if (failure != null)
			{
				FaultAsyncHandle(handle, failure);
				return;
			}

			CompleteAsyncAcquire(request, payload);
		}

		/// <summary>
		/// Completion (pump thread): validates the read target is still the
		/// live registration and still resolvable, takes the lease via the
		/// regular acquire path (consuming the pre-staged bytes), and completes
		/// the handle. On any drift or failure the handle faults with every
		/// lease rolled back.
		/// </summary>
		private void CompleteAsyncAcquire<T>(AsyncRequest<T> request, object payload)
		{
			AsyncAssetRef<T> handle = request.Handle;

			AssetState state;

			if (!_byGuid.TryGetValue(request.Requested.Guid, out state)
				|| !ReferenceEquals(state, request.Requested))
			{
				FaultAsyncHandle(
					handle,
					new AssetLoadException(
						request.Requested.Guid,
						request.Requested.Name,
						"Asset was unregistered before the async acquire completed."));
				return;
			}

			AssetState target;

			try
			{
				target = ResolveAliases(state);
			}
			catch (Exception exception)
			{
				FaultAsyncHandle(handle, exception);
				return;
			}

			if (!ReferenceEquals(target, request.Target))
			{
				FaultAsyncHandle(
					handle,
					new AssetLoadException(
						state.Guid,
						state.Name,
						"Link resolution changed while the async acquire was in flight."));
				return;
			}

			Exception failure = null;

			object acquired;

			try
			{
				acquired = AcquireInternal(state.Guid, payload);
			}
			catch (Exception exception)
			{
				acquired = null;
				failure = exception;
			}

			if (failure != null)
			{
				FaultAsyncHandle(handle, failure);
				return;
			}

			if (acquired != null && !(acquired is T))
			{
				ReleaseInternal(state.Guid);

				FaultAsyncHandle(
					handle,
					new AssetTypeMismatchException(
						state.Guid,
						state.Name,
						typeof(T),
						acquired.GetType()));
				return;
			}

			// Terminal-state race: a cancel/dispose may have won meanwhile.
			// The lease just taken is released so cancel = release semantics hold.
			if (!handle.TryComplete())
				ReleaseInternal(state.Guid);
		}

		/// <summary>Faults the handle (pump thread), clearing any staged bytes.</summary>
		private void FaultAsyncHandle<T>(AsyncAssetRef<T> handle, Exception error)
		{
			handle.TryFault(error);
		}

		/// <summary>
		/// Reads the raw payload bytes for a target through its link
		/// (checksum-verified ranged read) and stages them for the next load of
		/// that target. Returns the staged bytes — callers must deserialize from
		/// the returned copy because the staged field may be concurrently
		/// cleared by an unload on the ticking thread. Already-staged bytes are
		/// kept (concurrent requests for one target share one staging slot).
		/// </summary>
		private byte[] PreStagePayloadBytes(AssetState target)
		{
			byte[] existing = target.PreStagedBytes;

			if (existing != null)
				return existing;

			byte[] bytes;

			AssetLink link = target.Link;

			if (link.Kind == AssetLinkKind.VFSLink)
			{
				VFSLink vfsLink = (VFSLink)link;

				IAssetArchive owner = target.Owner;

				if (owner == null)
				{
					throw new AssetLoadException(
						target.Guid,
						target.Name,
						"VFSLink entry has no owning archive.");
				}

				Stream stream;

				if (!owner.TryOpenRead(target.Guid, out stream)
					&& !owner.TryOpenRead(vfsLink.Path, out stream))
				{
					throw new AssetLoadException(
						target.Guid,
						target.Name,
						"Owning archive '" + (owner.Info.Name ?? "<unnamed>")
							+ "' has no readable payload for this entry.");
				}

				using (stream)
				{
					bytes = ReadAllBytes(stream);
				}
			}
			else if (link.Kind == AssetLinkKind.OSLink)
			{
				OSLink osLink = (OSLink)link;

				string contentRoot = _settings.ContentRoot;

				if (string.IsNullOrEmpty(contentRoot))
				{
					throw new AssetLoadException(
						target.Guid,
						target.Name,
						"OSLink entry but no content root is configured (AssetRuntimeSettings.ContentRoot).");
				}

				string fullPath = Path.Combine(contentRoot, osLink.RelativePath ?? string.Empty);

				if (!File.Exists(fullPath))
				{
					throw new AssetLoadException(
						target.Guid,
						target.Name,
						"OSLink payload file does not exist: '" + fullPath + "'.");
				}

				using (FileStream stream = new FileStream(
					fullPath,
					FileMode.Open,
					FileAccess.Read,
					FileShare.Read))
				{
					bytes = ReadAllBytes(stream);
				}
			}
			else
			{
				throw new AssetLoadException(
					target.Guid,
					target.Name,
					"Link kind '" + link.Kind + "' has no staged payload bytes.");
			}

			target.PreStagedBytes = bytes;

			return bytes;
		}

		private static byte[] ReadAllBytes(Stream stream)
		{
			if (stream is MemoryStream memoryStream)
				return memoryStream.ToArray();

			using (MemoryStream copy = new MemoryStream((int)Math.Min(stream.Length, int.MaxValue)))
			{
				stream.CopyTo(copy);
				return copy.ToArray();
			}
		}

		/// <summary>
		/// One in-flight async acquire: the requesting record, the resolved load
		/// target captured at request time, and the affinity decision.
		/// </summary>
		private sealed class AsyncRequest<T>
		{
			public readonly AsyncAssetRef<T> Handle;
			public readonly AssetState Requested;
			public readonly AssetState Target;
			public readonly IPayloadDeserializer Deserializer;
			public readonly bool OffThread;

			public AsyncRequest(
				AsyncAssetRef<T> handle,
				AssetState requested,
				AssetState target,
				IPayloadDeserializer deserializer,
				bool offThread)
			{
				Handle = handle;
				Requested = requested;
				Target = target;
				Deserializer = deserializer;
				OffThread = offThread;
			}
		}

		// ----------------------------------------------------------------
		// Integrity audit views
		// ----------------------------------------------------------------

		/// <summary>Live snapshot view over the guid index (integrity checker).</summary>
		internal IEnumerable<KeyValuePair<Guid, AssetState>> AuditStates
		{
			get { return _byGuid; }
		}

		/// <summary>Live snapshot view over the name index (integrity checker).</summary>
		internal IEnumerable<KeyValuePair<string, List<NameCandidate>>> AuditNameIndex
		{
			get { return _byName; }
		}

		/// <summary>Live snapshot view over the mounted archives (integrity checker).</summary>
		internal IEnumerable<KeyValuePair<IAssetArchive, int>> AuditMounts
		{
			get { return _mountPriorities; }
		}

		/// <summary>Live snapshot view over the dependency edges (integrity checker).</summary>
		internal IEnumerable<KeyValuePair<Guid, Guid[]>> AuditDependencyEdges
		{
			get { return _dependencyEdges; }
		}

		// ----------------------------------------------------------------
		// Deserializer seam
		// ----------------------------------------------------------------

		// Also the materializer seam — it shares the type-tag key.

		/// <inheritdoc/>
		public void RegisterDeserializer(string typeTag, IPayloadDeserializer deserializer)
		{
			if (string.IsNullOrEmpty(typeTag))
				throw new ArgumentException("Type tag must not be null or empty.", nameof(typeTag));

			if (deserializer == null)
				throw new ArgumentNullException(nameof(deserializer));

			_deserializers[typeTag] = deserializer;
		}

		/// <inheritdoc/>
		public bool UnregisterDeserializer(string typeTag)
		{
			if (typeTag == null)
				return false;

			return _deserializers.Remove(typeTag);
		}

		// ----------------------------------------------------------------
		// Materializer seam
		// ----------------------------------------------------------------

		/// <inheritdoc/>
		public void RegisterMaterializer<TPayload, TProduct>(
			IAssetMaterializer<TPayload, TProduct> materializer)
		{
			if (materializer == null)
				throw new ArgumentNullException(nameof(materializer));

			if (string.IsNullOrEmpty(materializer.TypeTag))
			{
				throw new ArgumentException(
					"The materializer's type tag must not be null or empty.",
					nameof(materializer));
			}

			_materializers[materializer.TypeTag] = new MaterializerAdapter<TPayload, TProduct>(materializer);
		}

		/// <inheritdoc/>
		public bool UnregisterMaterializer(string typeTag)
		{
			if (typeTag == null)
				return false;

			return _materializers.Remove(typeTag);
		}

		/// <inheritdoc/>
		public bool HasMaterializer(string typeTag)
		{
			if (typeTag == null)
				return false;

			return _materializers.ContainsKey(typeTag);
		}

		// ----------------------------------------------------------------
		// Host-registered in-memory instances (RTLink)
		// ----------------------------------------------------------------

		/// <summary>
		/// Registers an already live in-memory payload as an RTLink asset (spec
		/// §4.2: direct in-memory instance hand-off). The runtime never disposes
		/// the instance; release-to-zero only drops the runtime's reference.
		/// </summary>
		/// <returns>False when the guid is already registered.</returns>
		public bool RegisterInstance(Guid guid, string name, string typeTag, object instance, int priority = 0)
		{
			if (_byGuid.ContainsKey(guid))
				return false;

			AssetState state = new AssetState
			{
				Guid = guid,
				Name = name ?? string.Empty,
				TypeTag = typeTag ?? string.Empty,
				Link = new RTLink(instance),
				Priority = priority,
				Owner = null,
				Payload = null,
				RefCount = 0,
			};

			_byGuid.Add(guid, state);

			AddNameCandidate(state.Name, state, priority);

			return true;
		}

		/// <summary>
		/// Removes a host-registered instance. Refuses while the instance is still
		/// referenced.
		/// </summary>
		public bool UnregisterInstance(Guid guid)
		{
			AssetState state;

			if (!_byGuid.TryGetValue(guid, out state))
				return false;

			if (state.Owner != null)
				return false; // archive-owned; unmount the archive instead

			if (state.RefCount > 0)
				return false;

			RemoveNameCandidate(state.Name, state);

			_byGuid.Remove(guid);

			return true;
		}

		// ----------------------------------------------------------------
		// Link resolution + loading (internal)
		// ----------------------------------------------------------------

		/// <summary>
		/// Core acquire: resolves links, loads + caches the payload, acquires
		/// dependencies transitively, increments the refcount, and returns the
		/// payload. Returns null only when the guid is not registered. Throws
		/// <see cref="AssetLoadException"/> on load failure (rolling back every
		/// lease taken during this acquire).
		/// </summary>
		private object AcquireInternal(Guid guid)
		{
			return AcquireInternal(guid, null);
		}

		/// <summary>
		/// <see cref="AcquireInternal(Guid)"/> overload that accepts a
		/// pre-deserialized payload (produced off-main-thread by an
		/// async worker; consumed instead of re-reading the archive).
		/// </summary>
		private object AcquireInternal(Guid guid, object preDeserializedPayload)
		{
			AssetState state;

			if (!_byGuid.TryGetValue(guid, out state))
				return null;

			// Iterative transitive acquire with visited-set semantics.
			// No recursion — a corrupted cyclic graph cannot overflow the stack;
			// the visited set bounds the walk on diamonds and cycles alike.
			HashSet<Guid> visited = new HashSet<Guid>();
			List<AssetState> acquired = new List<AssetState>();
			Stack<Guid> pending = new Stack<Guid>();

			visited.Add(guid);
			pending.Push(guid);

			try
			{
				while (pending.Count > 0)
				{
					Guid current = pending.Pop();

					AssetState currentState;

					if (!_byGuid.TryGetValue(current, out currentState))
					{
						throw new AssetLoadException(
							guid,
							state.Name,
							"Dependency " + current.ToString("N") + " is not registered (mounted).");
					}

					LoadIfNeeded(currentState, preDeserializedPayload);

					currentState.RefCount++;

					acquired.Add(currentState);

					Guid[] edges;

					if (_dependencyEdges.TryGetValue(current, out edges))
					{
						for (int i = 0; i < edges.Length; i++)
						{
							if (visited.Add(edges[i]))
								pending.Push(edges[i]);
						}
					}
				}
			}
			catch
			{
				// Roll back every lease taken by this acquire, deepest first.
				for (int i = acquired.Count - 1; i >= 0; i--)
				{
					AssetState rollback = acquired[i];

					rollback.RefCount--;

					if (rollback.RefCount == 0)
						Unload(rollback);
				}

				throw;
			}

			return state.Payload;
		}

		/// <summary>
		/// Core release (called by refs and by async-handle cancel/dispose):
		/// decrements the refcount; on zero unloads the payload and releases
		/// dependencies transitively with visited-set semantics, mirroring
		/// <see cref="AcquireInternal(Guid)"/>.
		/// </summary>
		internal void ReleaseInternal(Guid guid)
		{
			AssetState root;

			if (!_byGuid.TryGetValue(guid, out root))
				return; // unmounted while held — the ref is inert

			if (root.RefCount <= 0)
				return; // defensive: a disposed ref never reaches here twice

			// Collect the subtree (visited set) then release it. Visited-set
			// collection mirrors acquire's walk exactly, so increments and
			// decrements balance on diamonds.
			HashSet<Guid> visited = new HashSet<Guid>();
			List<AssetState> subtree = new List<AssetState>();
			Stack<Guid> pending = new Stack<Guid>();

			visited.Add(guid);
			pending.Push(guid);

			while (pending.Count > 0)
			{
				Guid current = pending.Pop();

				AssetState currentState;

				if (!_byGuid.TryGetValue(current, out currentState))
					continue; // defensive: edges outlive mounts only after validation

				subtree.Add(currentState);

				Guid[] edges;

				if (_dependencyEdges.TryGetValue(current, out edges))
				{
					for (int i = 0; i < edges.Length; i++)
					{
						if (visited.Add(edges[i]))
							pending.Push(edges[i]);
					}
				}
			}

			// Decrement deepest first (reverse of acquire order).
			for (int i = subtree.Count - 1; i >= 0; i--)
			{
				AssetState currentState = subtree[i];

				if (currentState.RefCount <= 0)
					continue; // defensive: shared dependency already released

				currentState.RefCount--;

				if (currentState.RefCount == 0)
					Unload(currentState);
			}
		}

		/// <summary>
		/// Ensures the state's payload is loaded and cached. Follows links
		/// (aliases) with a bounded depth guard. When the request carries a
		/// pre-deserialized payload for the resolved target (async path), it
		/// is adopted instead of re-reading the archive.
		/// </summary>
		private void LoadIfNeeded(AssetState state, object preDeserializedPayload = null)
		{
			if (state.Payload != null)
				return;

			AssetState target = ResolveAliases(state);

			if (target.Payload == null)
			{
				byte[] preStagedBytes = target.PreStagedBytes;

				target.PreStagedBytes = null;

				if (preDeserializedPayload != null && ReferenceEquals(target, state))
				{
					target.Payload = MaybeMaterialize(state, preDeserializedPayload);
				}
				else if (preStagedBytes != null)
				{
					object payload = ResolveDeserializer(target.TypeTag)
						.Deserialize(new MemoryStream(preStagedBytes, false), target.TypeTag);

					target.Payload = MaybeMaterialize(target, payload);
				}
				else
				{
					LoadPayload(target);
				}
			}

			// Alias chains share the resolved target's cached payload.
			state.Payload = target.Payload;
		}

		/// <summary>
		/// Loads and caches a non-alias state's payload through its link.
		/// </summary>
		private void LoadPayload(AssetState target)
		{
			AssetLink link = target.Link;

			object payload;

			switch (link.Kind)
			{
				case AssetLinkKind.VFSLink:
					payload = LoadFromArchive(target, (VFSLink)link);
					break;

				case AssetLinkKind.OSLink:
					payload = LoadFromContentRoot(target, (OSLink)link);
					break;

				case AssetLinkKind.RTLink:
					payload = ((RTLink)link).Instance;

					if (payload == null)
					{
						throw new AssetLoadException(
							target.Guid,
							target.Name,
							"RTLink has no bound instance.");
					}

					// RTLink instances are already live host products — the
					// deserializer/materializer pipeline produced them (or the
					// caller handed them over) before registration.
					break;

				default:
					// Chainlink links never resolve to here (TryGet resolves them
					// to a variant guid); Symlink/Hardlink were followed above.
					throw new AssetLoadException(
						target.Guid,
						target.Name,
						"Link kind '" + link.Kind + "' does not resolve to a loadable payload.");
			}

			target.Payload = MaybeMaterialize(target, payload);
		}

		/// <summary>
		/// Follows Symlink/Hardlink aliases to the final loadable state. Bounded
		/// by <see cref="AssetRuntimeSettings.MaxAliasDepth"/>; the visited set
		/// terminates alias cycles even sooner. Throws on dangling links.
		/// </summary>
		private AssetState ResolveAliases(AssetState state)
		{
			_aliasStack.Clear();
			_aliasSeen.Clear();

			AssetState current = state;

			while (current.Link.Kind == AssetLinkKind.Symlink
				|| current.Link.Kind == AssetLinkKind.Hardlink)
			{
				if (!_aliasSeen.Add(current.Guid))
				{
					throw new AssetLoadException(
						state.Guid,
						state.Name,
						"Alias cycle detected while resolving '" + current.Name + "'.");
				}

				if (_aliasSeen.Count > _settings.MaxAliasDepth)
				{
					throw new AssetLoadException(
						state.Guid,
						state.Name,
						"Alias chain exceeds the maximum depth of " + _settings.MaxAliasDepth + ".");
				}

				Guid next;

				if (current.Link.Kind == AssetLinkKind.Symlink)
				{
					IAssetRecord resolved;

					if (!TryGet(((Symlink)current.Link).TargetName, out resolved))
					{
						throw new AssetLoadException(
							state.Guid,
							state.Name,
							"Symlink target '" + ((Symlink)current.Link).TargetName + "' is not registered.");
					}

					next = resolved.Guid;
				}
				else
				{
					next = ((Hardlink)current.Link).TargetGuid;
				}

				AssetState nextState;

				if (!_byGuid.TryGetValue(next, out nextState))
				{
					throw new AssetLoadException(
						state.Guid,
						state.Name,
						"Link target " + next.ToString("N") + " is not registered (mounted).");
				}

				current = nextState;
			}

			return current;
		}

		/// <summary>Ranged read from the owning archive, then deserialization.</summary>
		private object LoadFromArchive(AssetState state, VFSLink link)
		{
			IAssetArchive owner = state.Owner;

			if (owner == null)
			{
				throw new AssetLoadException(
					state.Guid,
					state.Name,
					"VFSLink entry has no owning archive.");
			}

			Stream stream;

			// Guid-keyed read first (the primary identity); fall back to the
			// baked VFS path (link payload coordinate).
			if (!owner.TryOpenRead(state.Guid, out stream)
				&& !owner.TryOpenRead(link.Path, out stream))
			{
				throw new AssetLoadException(
					state.Guid,
					state.Name,
					"Owning archive '" + (owner.Info.Name ?? "<unnamed>")
						+ "' has no readable payload for this entry.");
			}

			object payload;

			using (stream)
			{
				try
				{
					payload = ResolveDeserializer(state.TypeTag).Deserialize(stream, state.TypeTag);
				}
				catch (AssetRuntimeException)
				{
					throw;
				}
				catch (Exception exception)
				{
					throw new AssetLoadException(
						state.Guid,
						state.Name,
						"Deserialization failed (type tag '" + (state.TypeTag ?? string.Empty) + "').",
						exception);
				}
			}

			return payload;
		}

		/// <summary>OS file read relative to the configured content root.</summary>
		private object LoadFromContentRoot(AssetState state, OSLink link)
		{
			string contentRoot = _settings.ContentRoot;

			if (string.IsNullOrEmpty(contentRoot))
			{
				throw new AssetLoadException(
					state.Guid,
					state.Name,
					"OSLink entry but no content root is configured (AssetRuntimeSettings.ContentRoot).");
			}

			string fullPath = Path.Combine(contentRoot, link.RelativePath ?? string.Empty);

			if (!File.Exists(fullPath))
			{
				throw new AssetLoadException(
					state.Guid,
					state.Name,
					"OSLink payload file does not exist: '" + fullPath + "'.");
			}

			using (FileStream stream = new FileStream(
				fullPath,
				FileMode.Open,
				FileAccess.Read,
				FileShare.Read))
			{
				return ResolveDeserializer(state.TypeTag).Deserialize(stream, state.TypeTag);
			}
		}

		/// <summary>
		/// Applies the materializer registered for the state's type tag (spec
		/// §4.4), if any. Runs on the ticking thread immediately after
		/// deserialization — materializers are the engine-side seam and never
		/// declare thread affinity.
		/// </summary>
		private object MaybeMaterialize(AssetState state, object payload)
		{
			IMaterializerAdapter adapter;

			if (state.TypeTag == null
				|| !_materializers.TryGetValue(state.TypeTag, out adapter))
			{
				return payload;
			}

			try
			{
				return adapter.Materialize(payload, new MaterializeContext(this, state.Guid, state.Name));
			}
			catch (AssetRuntimeException)
			{
				throw;
			}
			catch (Exception exception)
			{
				throw new AssetLoadException(
					state.Guid,
					state.Name,
					"Materialization failed (type tag '" + (state.TypeTag ?? string.Empty) + "').",
					exception);
			}
		}

		private IPayloadDeserializer ResolveDeserializer(string typeTag)
		{
			IPayloadDeserializer deserializer;

			if (typeTag != null && _deserializers.TryGetValue(typeTag, out deserializer))
				return deserializer;

			return RawBytesDeserializer.Instance;
		}

		private void Unload(AssetState state)
		{
			// Payload ownership: archive/OS-loaded payloads are dropped for the
			// GC; RTLink instances are caller-owned and are never disposed here.
			state.Payload = null;
			state.PreStagedBytes = null; // never leave staged bytes behind an unload
		}

		// ----------------------------------------------------------------
		// Name index + chainlink merge
		// ----------------------------------------------------------------

		/// <summary>
		/// Inserts a same-name candidate keeping the bucket sorted by descending
		/// priority; earlier-inserted candidates win ties.
		/// </summary>
		private void AddNameCandidate(string name, AssetState state, int priority)
		{
			List<NameCandidate> bucket;

			if (!_byName.TryGetValue(name, out bucket))
			{
				bucket = new List<NameCandidate>();
				_byName.Add(name, bucket);
			}

			NameCandidate candidate = new NameCandidate { Priority = priority, State = state };

			int insertAt = bucket.Count;

			for (int i = 0; i < bucket.Count; i++)
			{
				if (bucket[i].Priority < priority)
				{
					insertAt = i;
					break;
				}
			}

			bucket.Insert(insertAt, candidate);
		}

		private void RemoveNameCandidate(string name, AssetState state)
		{
			List<NameCandidate> bucket;

			if (!_byName.TryGetValue(name, out bucket))
				return;

			for (int i = 0; i < bucket.Count; i++)
			{
				if (ReferenceEquals(bucket[i].State, state))
				{
					bucket.RemoveAt(i);
					break;
				}
			}

			if (bucket.Count == 0)
				_byName.Remove(name);
		}

		/// <summary>
		/// Resolves a manifest chainlink by name to its first available variant
		/// (ascending priority across all mounted chainlinks of that name).
		/// </summary>
		private bool TryResolveChainlink(string name, out AssetState state)
		{
			List<ChainlinkVariant> merged = CollectChainlinkVariants(name);

			for (int i = 0; i < merged.Count; i++)
			{
				if (_byGuid.TryGetValue(merged[i].Guid, out state))
					return true;
			}

			state = null;
			return false;
		}

		/// <summary>
		/// Merges the variants of every mounted chainlink named
		/// <paramref name="name"/>, sorted ascending by priority (lower wins);
		/// earlier-mounted chainlinks win priority ties. Mount-resolution path —
		/// not per-acquire; a small allocation here is acceptable.
		/// </summary>
		private List<ChainlinkVariant> CollectChainlinkVariants(string name)
		{
			List<ChainlinkVariant> merged = new List<ChainlinkVariant>();

			for (int i = 0; i < _mountedChainlinks.Count; i++)
			{
				MountedChainlink mounted = _mountedChainlinks[i];

				if (!string.Equals(mounted.Name, name, StringComparison.Ordinal))
					continue;

				ChainlinkVariant[] variants = mounted.Variants;

				for (int v = 0; v < variants.Length; v++)
				{
					ChainlinkVariant variant = variants[v];

					int insertAt = merged.Count;

					for (int m = 0; m < merged.Count; m++)
					{
						if (merged[m].Priority > variant.Priority)
						{
							insertAt = m;
							break;
						}
					}

					merged.Insert(insertAt, variant);
				}
			}

			return merged;
		}

		// ----------------------------------------------------------------
		// Link construction from manifest entries
		// ----------------------------------------------------------------

		/// <summary>
		/// Builds the immutable link record for a manifest entry. Conventions for
		/// the baked payload coordinates:
		/// VFSLink/OSLink → <see cref="ArchiveEntry.Path"/>; Symlink →
		/// <see cref="ArchiveEntry.Name"/> (target name); Hardlink → "guid:"-prefixed
		/// path ("guid:N" format); Chainlink → <see cref="ArchiveEntry.Name"/> plus
		/// the manifest chainlink table (which mount registers separately).
		/// Unknown tags throw — a malformed manifest must fail loudly at mount,
		/// never silently resolve wrong.
		/// </summary>
		private static AssetLink BuildLink(ArchiveEntry entry)
		{
			AssetLinkKind kind;

			if (!AssetLinkTags.TryParse(entry.LinkKind, out kind))
			{
				throw new AssetMountException(
					"<entry " + (entry.Path ?? string.Empty) + ">",
					new[] { "Entry '" + entry.Path + "' has an unknown link-kind tag '"
						+ (entry.LinkKind ?? "<null>") + "'." });
			}

			switch (kind)
			{
				case AssetLinkKind.VFSLink:
					return new VFSLink(entry.Path ?? string.Empty);

				case AssetLinkKind.OSLink:
					return new OSLink(entry.Path ?? string.Empty);

				case AssetLinkKind.RTLink:
					// Archive-baked RTLink entries carry no instance; hosts should
					// use RegisterInstance. The link exists so the kind round-trips.
					return new RTLink(null);

				case AssetLinkKind.Symlink:
					return new Symlink(entry.Name ?? string.Empty);

				case AssetLinkKind.Hardlink:
					return new Hardlink(ParseHardlinkGuid(entry));

				case AssetLinkKind.Chainlink:
					return new Chainlink(entry.Name ?? string.Empty, new ChainlinkVariant[0]);

				default:
					throw new AssetMountException(
						"<entry " + (entry.Path ?? string.Empty) + ">",
						new[] { "Entry '" + entry.Path + "' has an unsupported link kind." });
			}
		}

		private static Guid ParseHardlinkGuid(ArchiveEntry entry)
		{
			string path = entry.Path ?? string.Empty;

			const string prefix = "guid:";

			if (path.StartsWith(prefix, StringComparison.Ordinal))
				path = path.Substring(prefix.Length);

			Guid guid;

			if (!Guid.TryParse(path, out guid))
			{
				throw new AssetMountException(
					"<entry " + (entry.Path ?? string.Empty) + ">",
					new[] { "Hardlink entry '" + entry.Path
						+ "' must carry the target guid as its path ('guid:<guid>' or '<guid>')." });
			}

			return guid;
		}

		// ----------------------------------------------------------------
		// Mount-time validation
		// ----------------------------------------------------------------

		/// <summary>
		/// Re-asserts the bake-time manifest gates against the prospective
		/// mounted set: duplicate paths/guids (within the manifest and against
		/// already-mounted assets), dangling chainlink/dependency targets, and
		/// dependency cycles (iterative three-color walk — no recursion).
		/// </summary>
		private List<string> ValidateManifest(IReadOnlyArchiveManifest manifest)
		{
			List<string> errors = new List<string>();

			IReadOnlyList<ArchiveEntry> entries = manifest.Entries;
			IReadOnlyList<ChainlinkRecord> chainlinks = manifest.Chainlinks;
			IReadOnlyList<DependencyEdge> dependencies = manifest.Dependencies;

			// Prospective guid/path set: already mounted + this manifest.
			HashSet<Guid> guids = new HashSet<Guid>();
			HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);

			for (int i = 0; i < entries.Count; i++)
			{
				ArchiveEntry entry = entries[i];

				if (!guids.Add(entry.Guid))
				{
					errors.Add("Duplicate guid " + entry.Guid.ToString("N")
						+ " inside the manifest ('" + (entry.Path ?? string.Empty) + "').");
				}
				else if (_byGuid.ContainsKey(entry.Guid))
				{
					errors.Add("Guid " + entry.Guid.ToString("N") + " ('"
						+ (entry.Path ?? string.Empty)
						+ "') is already registered by another mount.");
				}

				if (string.IsNullOrEmpty(entry.Path))
					errors.Add("Entry #" + i + " has an empty path.");
				else if (!paths.Add(entry.Path))
					errors.Add("Duplicate path '" + entry.Path + "' inside the manifest.");

				if (entry.RawLength < 0)
					errors.Add("Entry '" + entry.Path + "' has a negative raw length.");

				if (entry.StoredLength < 0)
					errors.Add("Entry '" + entry.Path + "' has a negative stored length.");
			}

			// Chainlinks: duplicate names within one manifest, duplicate
			// priorities, dangling targets. (Same-named chainlinks across
			// archives are legal — they merge.)
			HashSet<string> chainlinkNames = new HashSet<string>(StringComparer.Ordinal);

			for (int i = 0; i < chainlinks.Count; i++)
			{
				ChainlinkRecord chainlink = chainlinks[i];

				if (!chainlinkNames.Add(chainlink.Name))
					errors.Add("Duplicate chainlink name '" + chainlink.Name + "' inside the manifest.");

				HashSet<int> seenPriorities = new HashSet<int>();

				for (int v = 0; v < chainlink.Variants.Length; v++)
				{
					ChainlinkVariant variant = chainlink.Variants[v];

					if (!seenPriorities.Add(variant.Priority))
					{
						errors.Add("Chainlink '" + chainlink.Name + "' has duplicate priority "
							+ variant.Priority + ".");
					}

					if (!guids.Contains(variant.Guid) && !_byGuid.ContainsKey(variant.Guid))
					{
						errors.Add("Chainlink '" + chainlink.Name + "' targets missing guid "
							+ variant.Guid.ToString("N") + ".");
					}
				}
			}

			// Dependency edges: dangling targets, then cycle detection over the
			// prospective graph (mounted edges + this manifest's edges).
			Dictionary<Guid, Guid[]> prospective = new Dictionary<Guid, Guid[]>(_dependencyEdges);

			for (int i = 0; i < dependencies.Count; i++)
			{
				DependencyEdge edge = dependencies[i];

				if (!guids.Contains(edge.From) && !_byGuid.ContainsKey(edge.From))
				{
					errors.Add("Dependency edge originates from missing guid "
						+ edge.From.ToString("N") + ".");
				}

				Guid[] targets = edge.Dependencies;

				if (targets != null)
				{
					for (int d = 0; d < targets.Length; d++)
					{
						if (!guids.Contains(targets[d]) && !_byGuid.ContainsKey(targets[d]))
						{
							errors.Add("Dependency edge from " + edge.From.ToString("N")
								+ " targets missing guid " + targets[d].ToString("N") + ".");
						}
					}
				}

				prospective[edge.From] = targets ?? new Guid[0];
			}

			DetectCycle(prospective, errors);

			return errors;
		}

		/// <summary>
		/// Iterative DFS three-color cycle detection. No recursion — deep graphs
		/// cannot blow the stack. One report is enough to fail the mount.
		/// </summary>
		private static void DetectCycle(Dictionary<Guid, Guid[]> edgeMap, List<string> errors)
		{
			Dictionary<Guid, int> color = new Dictionary<Guid, int>(edgeMap.Count);

			Stack<Guid> nodeStack = new Stack<Guid>();
			Stack<int> childIndexStack = new Stack<int>();

			foreach (KeyValuePair<Guid, Guid[]> pair in edgeMap)
			{
				Guid root = pair.Key;

				if (color.ContainsKey(root))
					continue;

				color.Add(root, 1); // gray
				nodeStack.Push(root);
				childIndexStack.Push(0);

				while (nodeStack.Count > 0)
				{
					Guid node = nodeStack.Peek();
					int childIndex = childIndexStack.Pop();

					Guid[] children;

					if (!edgeMap.TryGetValue(node, out children) || childIndex >= children.Length)
					{
						color[node] = 2; // black
						nodeStack.Pop();
						continue;
					}

					childIndexStack.Push(childIndex + 1);

					Guid child = children[childIndex];

					int childColor;

					if (!color.TryGetValue(child, out childColor))
					{
						color.Add(child, 1);
						nodeStack.Push(child);
						childIndexStack.Push(0);
					}
					else if (childColor == 1)
					{
						errors.Add("Dependency cycle detected: " + node.ToString("N")
							+ " → " + child.ToString("N") + " closes a cycle.");

						return;
					}
				}
			}
		}

		// ----------------------------------------------------------------
		// Unmount helpers
		// ----------------------------------------------------------------

		/// <summary>
		/// Collects every asset of <paramref name="archive"/> that is still
		/// referenced — directly, or transitively because it is a dependency of a
		/// loaded asset from another mount. Internal so the integrity checker
		/// can audit offender coverage (unmount names offenders — no
		/// silent blockers).
		/// </summary>
		internal OffendingAsset[] CollectOffenders(IAssetArchive archive)
		{
			// Guids owned by the archive (fast membership test for the
			// transitive scan).
			HashSet<Guid> owned = new HashSet<Guid>();

			foreach (KeyValuePair<Guid, AssetState> pair in _byGuid)
			{
				if (ReferenceEquals(pair.Value.Owner, archive))
					owned.Add(pair.Key);
			}

			if (owned.Count == 0)
				return new OffendingAsset[0];

			// Any owned asset that appears in the dependency subtree of a loaded
			// asset blocks the unmount — even if its own RefCount is zero (the
			// subtree would be invalidated on the next acquire).
			HashSet<Guid> blocked = new HashSet<Guid>();

			foreach (KeyValuePair<Guid, AssetState> pair in _byGuid)
			{
				if (pair.Value.RefCount <= 0)
					continue;

				Stack<Guid> pending = new Stack<Guid>();
				HashSet<Guid> visited = new HashSet<Guid>();

				pending.Push(pair.Key);
				visited.Add(pair.Key);

				while (pending.Count > 0)
				{
					Guid current = pending.Pop();

					if (owned.Contains(current))
						blocked.Add(current);

					Guid[] edges;

					if (_dependencyEdges.TryGetValue(current, out edges))
					{
						for (int i = 0; i < edges.Length; i++)
						{
							if (visited.Add(edges[i]))
								pending.Push(edges[i]);
						}
					}
				}
			}

			if (blocked.Count == 0)
				return new OffendingAsset[0];

			List<OffendingAsset> offenders = new List<OffendingAsset>(blocked.Count);

			foreach (Guid guid in blocked)
			{
				AssetState state;

				if (_byGuid.TryGetValue(guid, out state))
				{
					offenders.Add(new OffendingAsset(state.Guid, state.Name, state.RefCount));
				}
				else
				{
					// Dependency target not currently registered — still blocks
					// (the loaded asset expects it on next acquire).
					offenders.Add(new OffendingAsset(guid, "<unloaded dependency>", 0));
				}
			}

			// Deterministic order (by guid).
			offenders.Sort(CompareOffenders);

			return offenders.ToArray();
		}

		private static int CompareOffenders(OffendingAsset a, OffendingAsset b)
		{
			return a.Guid.CompareTo(b.Guid);
		}

		private void RebuildChainlinksWithout(IAssetArchive archive)
		{
			// The mounted-chainlink list does not track its contributing archive;
			// rebuild it from the manifests of the remaining mounts.
			_mountedChainlinks.Clear();

			foreach (KeyValuePair<IAssetArchive, int> pair in _mountPriorities)
			{
				IReadOnlyList<ChainlinkRecord> chainlinks = pair.Key.Manifest.Chainlinks;

				for (int i = 0; i < chainlinks.Count; i++)
				{
					_mountedChainlinks.Add(new MountedChainlink
					{
						Name = chainlinks[i].Name,
						Variants = chainlinks[i].Variants,
					});
				}
			}
		}

		private void RebuildDependencyEdges()
		{
			// Edges belong to the archive owning their From guid; rebuild from the
			// remaining mounts (guids are globally unique, so no collisions).
			_dependencyEdges.Clear();

			foreach (KeyValuePair<IAssetArchive, int> pair in _mountPriorities)
			{
				IReadOnlyList<DependencyEdge> dependencies = pair.Key.Manifest.Dependencies;

				for (int i = 0; i < dependencies.Count; i++)
				{
					DependencyEdge edge = dependencies[i];

					_dependencyEdges[edge.From] = edge.Dependencies ?? new Guid[0];
				}
			}
		}

		// ----------------------------------------------------------------
		// Refs
		// ----------------------------------------------------------------

		private IAssetRef<T> LeaseTyped<T>(Guid guid, object payload)
		{
			if (payload != null && !(payload is T))
			{
				AssetState state = _byGuid[guid];

				// Roll the lease back before surfacing the mismatch.
				ReleaseInternal(guid);

				throw new AssetTypeMismatchException(
					guid,
					state.Name,
					typeof(T),
					payload.GetType());
			}

			return new AssetRef<T>(this, guid);
		}

		/// <summary>
		/// Internal so <see cref="AsyncAssetRef{T}.Result"/> can construct the
		/// transferred lease.
		/// </summary>
		internal sealed class AssetRef<T> : IAssetRef<T>
		{
			private AssetRuntime _runtime;
			private readonly Guid _guid;

			public AssetRef(AssetRuntime runtime, Guid guid)
			{
				_runtime = runtime;
				_guid = guid;
			}

			public Guid Guid
			{
				get { return _guid; }
			}

			public bool IsValid
			{
				get { return _runtime != null; }
			}

			public T Value
			{
				get
				{
					AssetRuntime runtime = _runtime;

					if (runtime == null)
					{
						throw new ObjectDisposedException(
							"AssetRef",
							"This asset ref has been released.");
					}

					return (T)runtime._byGuid[_guid].Payload;
				}
			}

			public void Dispose()
			{
				AssetRuntime runtime = _runtime;

				if (runtime == null)
					return; // idempotent

				_runtime = null;

				runtime.ReleaseInternal(_guid);
			}
		}
	}
}
