using System;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Immutable snapshot metadata for one tracked source file (spec §2 identity
	/// model). Serialized to the sibling <c>.assetmeta</c> file by
	/// <see cref="AssetMetadataStore"/>.
	///
	/// <para><see cref="Guid"/> is the asset's source identity: assigned once
	/// when the file is first tracked and preserved across moves/renames for as
	/// long as the <c>.assetmeta</c> travels with the file.</para>
	///
	/// <para><see cref="VfsPath"/> + <see cref="PathInsideVFS"/> is the archive
	/// coordinate the file bakes to. When <see cref="IsVfsPathLocked"/> is false
	/// the tracker re-derives both from the file's location after a move or
	/// rename; when true they are author-pinned and never rewritten by the
	/// tracker.</para>
	/// </summary>
	public sealed class AssetMetadata : IEquatable<AssetMetadata>
	{
		/// <summary>
		/// Archive identifier used when no explicit VFS path is configured.
		/// </summary>
		public const string DefaultVfsPath = "default";

		/// <summary>Creates immutable metadata.</summary>
		public AssetMetadata(
			Guid guid,
			string contentHash,
			string vfsPath,
			string pathInsideVFS,
			bool isVfsPathLocked)
		{
			Guid = guid;
			ContentHash = contentHash ?? string.Empty;
			VfsPath = vfsPath ?? DefaultVfsPath;
			PathInsideVFS = pathInsideVFS ?? string.Empty;
			IsVfsPathLocked = isVfsPathLocked;
		}

		/// <summary>Stable asset identity (spec §2).</summary>
		public Guid Guid { get; }

		/// <summary>SHA-256 content hash, lowercase hex.</summary>
		public string ContentHash { get; }

		/// <summary>Archive identifier this file bakes into.</summary>
		public string VfsPath { get; }

		/// <summary>Path of the baked payload inside the archive.</summary>
		public string PathInsideVFS { get; }

		/// <summary>
		/// When true, moves/renames do not update the VFS coordinate.
		/// </summary>
		public bool IsVfsPathLocked { get; }

		/// <summary>Returns a copy with a different content hash.</summary>
		public AssetMetadata WithContentHash(string contentHash)
		{
			return new AssetMetadata(Guid, contentHash, VfsPath, PathInsideVFS, IsVfsPathLocked);
		}

		/// <summary>Returns a copy with a different VFS coordinate.</summary>
		public AssetMetadata WithVfsLocation(string vfsPath, string pathInsideVFS)
		{
			return new AssetMetadata(Guid, ContentHash, vfsPath, pathInsideVFS, IsVfsPathLocked);
		}

		/// <summary>Returns a copy with a different locked flag.</summary>
		public AssetMetadata WithVfsPathLocked(bool isVfsPathLocked)
		{
			return new AssetMetadata(Guid, ContentHash, VfsPath, PathInsideVFS, isVfsPathLocked);
		}

		/// <inheritdoc/>
		public bool Equals(AssetMetadata other)
		{
			if (other == null)
				return false;

			return Guid == other.Guid
				&& string.Equals(ContentHash, other.ContentHash, StringComparison.Ordinal)
				&& string.Equals(VfsPath, other.VfsPath, StringComparison.Ordinal)
				&& string.Equals(PathInsideVFS, other.PathInsideVFS, StringComparison.Ordinal)
				&& IsVfsPathLocked == other.IsVfsPathLocked;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return Equals(obj as AssetMetadata);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Guid.GetHashCode();

				hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(ContentHash);
				hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(VfsPath);
				hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(PathInsideVFS);
				hash = (hash * 397) ^ IsVfsPathLocked.GetHashCode();

				return hash;
			}
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return "AssetMetadata(" + Guid.ToString("N") + ", " + VfsPath + ":" + PathInsideVFS + ")";
		}
	}
}
