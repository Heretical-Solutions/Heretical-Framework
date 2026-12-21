using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Scan-on-demand source file tracker (spec §5). Walks tracker roots,
	/// compares the current filesystem state to the previous snapshot,
	/// classifies changes as Created/Updated/Moved/Renamed/Deleted, applies the
	/// lifecycle reactions (metadata minting, VFS coordinate derivation,
	/// orphan cleanup), detects duplicate VFS coordinates, and queues events.
	///
	/// <para>Deliberately scan-on-demand: there is NO live FileSystemWatcher. Call <see cref="Scan"/> explicitly, then
	/// <see cref="AssetChangeEventQueue.Drain"/> to deliver the batch.</para>
	///
	/// <para><b>Identity (spec §2):</b> a file's guid lives in its sibling
	/// <c>.assetmeta</c> and survives moves/renames only as long as the metadata
	/// file travels with it. From a snapshot diff alone a tracker cannot observe
	/// filesystem events, so classification works on evidence: when a tracked
	/// file disappears and an untracked file appears, a <c>.assetmeta</c> at the
	/// new location (guid identity) or identical content (hash identity, with
	/// the source file also gone) is the signal that the file moved rather than
	/// being deleted + independently created. When neither signal exists the
	/// pair falls back to Deleted + Created.</para>
	///
	/// <para><b>Rename vs. move:</b> once an (old path → new path) pairing is
	/// established by identity, the disambiguation the filesystem affords from
	/// a snapshot is the parent folder: same parent directory →
	/// <see cref="AssetChangeKind.Renamed"/>, different parent directory →
	/// <see cref="AssetChangeKind.Moved"/>.</para>
	/// </summary>
	public sealed class AssetTracker
	{
		/// <summary>Name of the marker file identifying a tracker root folder.</summary>
		public const string MarkerFileName = ".tracker-root";

		private readonly AssetMetadataStore metadataStore;

		private readonly TrackerRootConfigStore configStore;

		private readonly IGuidAllocator guidAllocator;

		private readonly string projectRootPath;

		private readonly Dictionary<string, TrackerRoot> roots
			= new Dictionary<string, TrackerRoot>(StringComparer.Ordinal);

		// Previous snapshot: absolute normalized file path → last known state.
		private readonly Dictionary<string, TrackedFileState> previous
			= new Dictionary<string, TrackedFileState>(StringComparer.Ordinal);

		// Reverse lookup: guid → absolute path (registration-time collision guard).
		private readonly Dictionary<Guid, string> guidToPath
			= new Dictionary<Guid, string>();

		// Change events queued from the last scan.
		private readonly AssetChangeEventQueue events = new AssetChangeEventQueue();

		// Scratch buffers reused across scans (no per-scan root-list churn).
		private readonly List<string> scanOrderScratch = new List<string>();

		private readonly List<string> scratchPaths = new List<string>();

		/// <summary>Creates the tracker.</summary>
		/// <param name="metadataStore">Metadata persistence (default:
		/// <see cref="AssetMetadataStore"/>).</param>
		/// <param name="configStore">Tracker-root config persistence (default:
		/// <see cref="TrackerRootConfigStore"/>).</param>
		/// <param name="guidAllocator">Fresh-guid source (default:
		/// <see cref="SystemGuidAllocator"/>; see <see cref="IGuidAllocator"/>
		/// for injecting a host-provided guid source such as UUID.Generation).</param>
		/// <param name="projectRootPath">Project root used to derive default
		/// VFS paths for newly created tracker roots. Null disables the
		/// derivation (roots default to <see cref="AssetMetadata.DefaultVfsPath"/>).</param>
		public AssetTracker(
			AssetMetadataStore metadataStore = null,
			TrackerRootConfigStore configStore = null,
			IGuidAllocator guidAllocator = null,
			string projectRootPath = null)
		{
			this.metadataStore = metadataStore ?? new AssetMetadataStore();
			this.configStore = configStore ?? new TrackerRootConfigStore();
			this.guidAllocator = guidAllocator ?? new SystemGuidAllocator();
			this.projectRootPath = projectRootPath;
		}

		/// <summary>All registered tracker roots (sorted by path).</summary>
		public IReadOnlyList<TrackerRoot> TrackerRoots
		{
			get
			{
				var result = new List<TrackerRoot>(roots.Count);

				CollectSortedRootPaths();

				for (int i = 0; i < scanOrderScratch.Count; i++)
					result.Add(roots[scanOrderScratch[i]]);

				return result;
			}
		}

		/// <summary>Change events queued from the last scan.</summary>
		public AssetChangeEventQueue Events
		{
			get { return events; }
		}

		/// <summary>The metadata store backing this tracker.</summary>
		public AssetMetadataStore MetadataStore
		{
			get { return metadataStore; }
		}

		/// <summary>The config store backing this tracker.</summary>
		public TrackerRootConfigStore ConfigStore
		{
			get { return configStore; }
		}

		/// <summary>
		/// Registers a tracker root folder. The folder must exist and contain a
		/// <c>.tracker-root</c> marker file. The config is loaded (or a default
		/// created), and the snapshot is seeded from existing
		/// <c>.assetmeta</c> files.
		/// </summary>
		public bool TryRegisterTrackerRoot(string folderPath, out TrackerRoot root)
		{
			root = null;

			string normalized = NormalizePath(folderPath);

			if (!Directory.Exists(normalized))
				return false;

			if (!File.Exists(Path.Combine(normalized, MarkerFileName)))
				return false;

			if (roots.TryGetValue(normalized, out root))
				return true;

			TrackerRootConfig config = configStore.LoadOrCreate(normalized, projectRootPath);

			TrackingRules rules = BuildRules(config);

			root = new TrackerRoot(normalized, config, rules);

			roots[normalized] = root;

			SeedSnapshot(root);

			return true;
		}

		/// <summary>
		/// Removes a tracker root and all snapshot state belonging to it.
		/// Metadata files on disk are NOT touched.
		/// </summary>
		public bool TryUnregisterTrackerRoot(string folderPath)
		{
			string normalized = NormalizePath(folderPath);

			TrackerRoot root;

			if (!roots.TryGetValue(normalized, out root))
				return false;

			scratchPaths.Clear();

			foreach (KeyValuePair<string, TrackedFileState> pair in previous)
			{
				if (pair.Value.Root == root)
					scratchPaths.Add(pair.Key);
			}

			for (int i = 0; i < scratchPaths.Count; i++)
			{
				Guid guid = previous[scratchPaths[i]].Metadata.Guid;

				previous.Remove(scratchPaths[i]);

				guidToPath.Remove(guid);
			}

			roots.Remove(normalized);

			root.ClearMetadata();

			return true;
		}

		/// <summary>
		/// Scans all tracker roots (in sorted-path order for determinism),
		/// classifies changes, applies lifecycle reactions, and queues events.
		/// Does not deliver them — the host drains the queue.
		/// </summary>
		public void Scan()
		{
			CollectSortedRootPaths();

			for (int i = 0; i < scanOrderScratch.Count; i++)
				ScanRoot(roots[scanOrderScratch[i]]);
		}

		/// <summary>
		/// Returns metadata for a file path when tracked, otherwise null.
		/// </summary>
		public AssetMetadata GetMetadata(string filePath)
		{
			string normalized = NormalizePath(filePath);

			TrackedFileState state;

			if (previous.TryGetValue(normalized, out state))
				return state.Metadata;

			AssetMetadata metadata;

			if (metadataStore.TryLoad(normalized, out metadata))
				return metadata;

			return null;
		}

		/// <summary>
		/// Overrides the include/exclude rules of a registered tracker root.
		/// The new rules apply from the next scan; excluded-but-tracked files
		/// are reclassified on that scan.
		/// </summary>
		public void SetRules(string folderPath, TrackingRules rules)
		{
			string normalized = NormalizePath(folderPath);

			TrackerRoot oldRoot;

			if (!roots.TryGetValue(normalized, out oldRoot))
				throw new TrackingException("Tracker root is not registered: '" + normalized + "'.");

			var replacement = new TrackerRoot(normalized, oldRoot.Config, rules ?? new TrackingRules());

			// Carry metadata across.
			for (int i = 0; i < oldRoot.Metadata.Count; i++)
				replacement.MutableMetadata.Add(oldRoot.Metadata[i]);

			roots[normalized] = replacement;

			// Re-point snapshot states at the replacement root state.
			foreach (KeyValuePair<string, TrackedFileState> pair in previous)
			{
				if (pair.Value.Root == oldRoot)
					pair.Value.Root = replacement;
			}
		}

		/// <summary>Normalizes a path: full, forward slashes, no trailing slash.</summary>
		public static string NormalizePath(string path)
		{
			return Path.GetFullPath(path).Replace('\\', '/').TrimEnd('/');
		}

		// ------------------------------------------------------------------
		// Seeding
		// ------------------------------------------------------------------

		private void SeedSnapshot(TrackerRoot root)
		{
			IReadOnlyList<KeyValuePair<string, AssetMetadata>> loaded = metadataStore.LoadAll(root.Path);

			for (int i = 0; i < loaded.Count; i++)
			{
				string filePath = loaded[i].Key;

				AssetMetadata metadata = loaded[i].Value;

				// Guid collision inside the snapshot: the later file is
				// re-minted (guids must be unique per tracked file).
				string existingPath;

				if (guidToPath.TryGetValue(metadata.Guid, out existingPath))
				{
					metadata = new AssetMetadata(
						guidAllocator.Allocate(),
						metadata.ContentHash,
						metadata.VfsPath,
						metadata.PathInsideVFS,
						metadata.IsVfsPathLocked);

					if (File.Exists(filePath))
						metadataStore.Save(filePath, metadata);
				}

				string hash = File.Exists(filePath)
					? AssetHasher.ComputeHash(filePath)
					: metadata.ContentHash;

				previous[filePath] = new TrackedFileState(metadata, hash, root);

				guidToPath[metadata.Guid] = filePath;

				root.MutableMetadata.Add(metadata);
			}
		}

		// ------------------------------------------------------------------
		// Scanning
		// ------------------------------------------------------------------

		private sealed class TrackedFileState
		{
			public AssetMetadata Metadata;

			public string Hash;

			public TrackerRoot Root;

			public TrackedFileState(AssetMetadata metadata, string hash, TrackerRoot root)
			{
				Metadata = metadata;
				Hash = hash;
				Root = root;
			}
		}

		private struct PendingMove
		{
			public string NewPath;

			public string OldPath;

			public AssetMetadata Metadata;

			public string NewHash;

			public bool Renamed;
		}

		private void ScanRoot(TrackerRoot root)
		{
			TrackingRules rules = root.Rules;

			// --- Collect current state (sorted for deterministic processing) ---

			List<string> currentFiles = CollectFiles(root.Path, root.Path, rules);

			var current = new Dictionary<string, string>(StringComparer.Ordinal);

			for (int i = 0; i < currentFiles.Count; i++)
			{
				string file = currentFiles[i];

				if (file.EndsWith(AssetMetadataStore.MetaExtension, StringComparison.Ordinal))
					continue;

				current[file] = AssetHasher.ComputeHash(file);
			}

			// --- Deleted ---

			var deleted = new List<string>();

			foreach (KeyValuePair<string, TrackedFileState> pair in previous)
			{
				if (pair.Value.Root == root && !current.ContainsKey(pair.Key))
					deleted.Add(pair.Key);
			}

			deleted.Sort(StringComparer.Ordinal);

			var deletedSet = new HashSet<string>(deleted, StringComparer.Ordinal);

			// --- Appeared: current paths with no previous state ---

			var appeared = new List<string>();

			foreach (KeyValuePair<string, string> pair in current)
			{
				if (!previous.ContainsKey(pair.Key))
					appeared.Add(pair.Key);
			}

			appeared.Sort(StringComparer.Ordinal);

			// --- Classify appeared as moves/renames or creations ---

			var moves = new List<PendingMove>();

			var created = new List<string>();

			for (int i = 0; i < appeared.Count; i++)
			{
				string newPath = appeared[i];

				string newHash = current[newPath];

				// Signal 1: metadata travelled with the file — the .assetmeta at
				// the new location names a guid we tracked at a now-deleted path.
				AssetMetadata movedMetadata;

				string oldPath;

				if (metadataStore.TryLoad(newPath, out movedMetadata)
					&& guidToPath.TryGetValue(movedMetadata.Guid, out oldPath)
					&& deletedSet.Contains(oldPath)
					&& previous[oldPath].Root == root)
				{
					deletedSet.Remove(oldPath);

					moves.Add(new PendingMove
					{
						NewPath = newPath,
						OldPath = oldPath,
						Metadata = movedMetadata,
						NewHash = newHash,
						Renamed = SameDirectory(oldPath, newPath),
					});

					continue;
				}

				// Signal 2: identical content — a deleted tracked file had the
				// same hash. The .assetmeta did NOT travel (otherwise signal 1
				// matched), so identity cannot be proven from metadata; but a
				// content-identical file disappearing and reappearing in the
				// same scan is treated as a relocation (guid preservation is
				// the spec-§2 contract), recovering the previous metadata.
				//
				// Ambiguity caveat: content alone cannot distinguish a
				// relocation from "delete A, independently create an identical
				// B". The metadata-travelled signal is always preferred; when
				// several deleted files share the hash the pairing is
				// path-order deterministic. The fallback (Deleted + Created)
				// applies when no deleted file matches.
				oldPath = FindDeletedWithHash(root, newHash, deletedSet);

				if (oldPath != null)
				{
					deletedSet.Remove(oldPath);

					moves.Add(new PendingMove
					{
						NewPath = newPath,
						OldPath = oldPath,
						Metadata = previous[oldPath].Metadata,
						NewHash = newHash,
						Renamed = SameDirectory(oldPath, newPath),
					});

					continue;
				}

				created.Add(newPath);
			}

			// --- Surviving paths: updated or unchanged ---

			var updated = new List<string>();

			foreach (KeyValuePair<string, string> pair in current)
			{
				TrackedFileState state;

				if (!previous.TryGetValue(pair.Key, out state) || state.Root != root)
					continue;

				if (!string.Equals(state.Hash, pair.Value, StringComparison.Ordinal))
					updated.Add(pair.Key);
			}

			updated.Sort(StringComparer.Ordinal);

			// --- Apply reactions (deterministic order) ---

			// Remaining deletedSet members are genuine deletions.
			scratchPaths.Clear();

			foreach (string path in deletedSet)
				scratchPaths.Add(path);

			scratchPaths.Sort(StringComparer.Ordinal);

			for (int i = 0; i < scratchPaths.Count; i++)
				ApplyDelete(scratchPaths[i]);

			for (int i = 0; i < moves.Count; i++)
				ApplyMove(root, moves[i]);

			for (int i = 0; i < updated.Count; i++)
				ApplyUpdate(root, updated[i], current[updated[i]]);

			for (int i = 0; i < created.Count; i++)
				ApplyCreate(root, created[i], current[created[i]]);

			DetectDuplicateVfsPaths();
		}

		private string FindDeletedWithHash(
			TrackerRoot root,
			string hash,
			HashSet<string> deletedSet)
		{
			string best = null;

			foreach (string path in deletedSet)
			{
				TrackedFileState state = previous[path];

				if (state.Root != root)
					continue;

				if (!string.Equals(state.Hash, hash, StringComparison.Ordinal))
					continue;

				if (best == null || string.CompareOrdinal(path, best) < 0)
					best = path;
			}

			return best;
		}

		private static bool SameDirectory(string a, string b)
		{
			int lastSlashA = a.LastIndexOf('/');

			int lastSlashB = b.LastIndexOf('/');

			if (lastSlashA != lastSlashB)
				return false;

			if (lastSlashA < 0)
				return true;

			return string.CompareOrdinal(a, 0, b, 0, lastSlashA) == 0;
		}

		// ------------------------------------------------------------------
		// Lifecycle reactions
		// ------------------------------------------------------------------

		private void ApplyDelete(string path)
		{
			TrackedFileState state = previous[path];

			previous.Remove(path);

			guidToPath.Remove(state.Metadata.Guid);

			state.Root.RemoveByGuid(state.Metadata.Guid);

			// Delete the metadata sibling when it still exists. When the file
			// and its .assetmeta were deleted together the file is already
			// gone; Delete is a no-op then.
			metadataStore.Delete(path);

			events.Enqueue(new AssetChangeEvent(
				AssetChangeKind.Deleted,
				path,
				null,
				state.Metadata));
		}

		private void ApplyMove(TrackerRoot root, PendingMove move)
		{
			AssetMetadata metadata = move.Metadata;

			// Re-derive the VFS coordinate unless author-locked.
			if (!metadata.IsVfsPathLocked)
			{
				metadata = metadata.WithVfsLocation(
					root.Config.VfsPath,
					DerivePathInsideVFS(root.Path, move.NewPath));
			}

			// Refresh the content hash (move + edit between scans is possible).
			if (!string.Equals(metadata.ContentHash, move.NewHash, StringComparison.Ordinal))
				metadata = metadata.WithContentHash(move.NewHash);

			metadataStore.Save(move.NewPath, metadata);

			// If the .assetmeta did not travel (hash-signal path) it is orphaned
			// at the old location — remove it.
			metadataStore.Delete(move.OldPath);

			previous.Remove(move.OldPath);

			previous[move.NewPath] = new TrackedFileState(metadata, move.NewHash, root);

			guidToPath[metadata.Guid] = move.NewPath;

			root.AddOrReplace(metadata);

			events.Enqueue(new AssetChangeEvent(
				move.Renamed ? AssetChangeKind.Renamed : AssetChangeKind.Moved,
				move.NewPath,
				move.OldPath,
				metadata));
		}

		private void ApplyUpdate(TrackerRoot root, string path, string newHash)
		{
			TrackedFileState state = previous[path];

			AssetMetadata metadata = state.Metadata.WithContentHash(newHash);

			state.Metadata = metadata;

			state.Hash = newHash;

			metadataStore.Save(path, metadata);

			root.AddOrReplace(metadata);

			events.Enqueue(new AssetChangeEvent(
				AssetChangeKind.Updated,
				path,
				null,
				metadata));
		}

		private void ApplyCreate(TrackerRoot root, string path, string hash)
		{
			// Pre-existing metadata at this path (created by a tool, or the file
			// was deleted without its .assetmeta): adopt it — a guid already
			// written to disk wins over minting a new one.
			AssetMetadata metadata;

			if (metadataStore.TryLoad(path, out metadata)
				&& !guidToPath.ContainsKey(metadata.Guid))
			{
				metadata = metadata.WithContentHash(hash);

				metadataStore.Save(path, metadata);
			}
			else if (!root.Config.AutoTrack)
			{
				return;
			}
			else
			{
				metadata = new AssetMetadata(
					guidAllocator.Allocate(),
					hash,
					root.Config.VfsPath,
					DerivePathInsideVFS(root.Path, path),
					false);

				metadataStore.Save(path, metadata);
			}

			previous[path] = new TrackedFileState(metadata, hash, root);

			guidToPath[metadata.Guid] = path;

			root.AddOrReplace(metadata);

			events.Enqueue(new AssetChangeEvent(
				AssetChangeKind.Created,
				path,
				null,
				metadata));
		}

		// ------------------------------------------------------------------
		// Duplicate detection
		// ------------------------------------------------------------------

		/// <summary>
		/// Detects duplicate archive coordinates across ALL registered roots.
		/// Keyed on the composite (vfsPath, pathInsideVFS); keying on
		/// pathInsideVFS alone would produce false positives across archives.
		/// </summary>
		private void DetectDuplicateVfsPaths()
		{
			var firstGuidByKey = new Dictionary<string, Guid>(StringComparer.Ordinal);

			var offenders = new Dictionary<string, List<Guid>>(StringComparer.Ordinal);

			foreach (KeyValuePair<Guid, string> pair in guidToPath)
			{
				TrackedFileState state = previous[pair.Value];

				string key = state.Metadata.VfsPath + "\u0001" + state.Metadata.PathInsideVFS;

				Guid firstGuid;

				if (!firstGuidByKey.TryGetValue(key, out firstGuid))
				{
					firstGuidByKey.Add(key, pair.Key);

					continue;
				}

				List<Guid> list;

				if (!offenders.TryGetValue(key, out list))
				{
					list = new List<Guid> { firstGuid };

					offenders.Add(key, list);
				}

				list.Add(pair.Key);
			}

			if (offenders.Count == 0)
				return;

			// Deterministic offender selection.
			scratchPaths.Clear();

			foreach (KeyValuePair<string, List<Guid>> pair in offenders)
				scratchPaths.Add(pair.Key);

			scratchPaths.Sort(StringComparer.Ordinal);

			string firstKey = scratchPaths[0];

			List<Guid> firstOffenders = offenders[firstKey];

			int separator = firstKey.IndexOf('\u0001');

			throw new DuplicateVfsPathException(
				firstKey.Substring(0, separator),
				firstKey.Substring(separator + 1),
				firstOffenders.ToArray());
		}

		// ------------------------------------------------------------------
		// Filesystem walk
		// ------------------------------------------------------------------

		private List<string> CollectFiles(string rootPath, string startDir, TrackingRules rules)
		{
			var result = new List<string>();

			CollectFilesRecursive(rootPath, startDir, rules, result);

			result.Sort(StringComparer.Ordinal);

			return result;
		}

		private static void CollectFilesRecursive(
			string rootPath,
			string currentDir,
			TrackingRules rules,
			List<string> result)
		{
			foreach (string file in Directory.EnumerateFiles(currentDir))
			{
				string relative = GetRootRelativePath(rootPath, file);

				if (!rules.ShouldTrack(relative))
					continue;

				result.Add(NormalizePath(file));
			}

			foreach (string dir in Directory.EnumerateDirectories(currentDir))
			{
				// Never descend into nested tracker roots.
				if (File.Exists(Path.Combine(dir, MarkerFileName)))
					continue;

				string relative = GetRootRelativePath(rootPath, dir);

				if (!rules.ShouldTrack(relative))
					continue;

				CollectFilesRecursive(rootPath, dir, rules, result);
			}
		}

		private static string GetRootRelativePath(string rootPath, string fullPath)
		{
			string normalized = NormalizePath(fullPath);

			if (normalized.Length > rootPath.Length
				&& normalized.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase)
				&& normalized[rootPath.Length] == '/')
			{
				return normalized.Substring(rootPath.Length + 1);
			}

			return normalized;
		}

		private static string DerivePathInsideVFS(string rootPath, string filePath)
		{
			return "/" + GetRootRelativePath(rootPath, filePath);
		}

		private static TrackingRules BuildRules(TrackerRootConfig config)
		{
			var rules = new TrackingRules();

			for (int i = 0; i < config.IgnorePatterns.Length; i++)
				rules.Exclude(config.IgnorePatterns[i]);

			for (int i = 0; i < config.IncludePatterns.Length; i++)
				rules.Include(config.IncludePatterns[i]);

			return rules;
		}

		private void CollectSortedRootPaths()
		{
			scanOrderScratch.Clear();

			foreach (KeyValuePair<string, TrackerRoot> pair in roots)
				scanOrderScratch.Add(pair.Key);

			scanOrderScratch.Sort(StringComparer.Ordinal);
		}
	}
}
