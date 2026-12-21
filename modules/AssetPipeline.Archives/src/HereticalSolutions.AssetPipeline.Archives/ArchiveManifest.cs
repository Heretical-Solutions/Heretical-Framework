using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Concrete manifest with eager lookup indices. Indices are built once at
	/// construction (archive open / writer finalize) and are immutable afterwards.
	/// </summary>
	public sealed class ArchiveManifest : IReadOnlyArchiveManifest
	{
		private readonly ArchiveEntry[] _entries;
		private readonly ChainlinkRecord[] _chainlinks;
		private readonly DependencyEdge[] _dependencies;

		private readonly Dictionary<string, ArchiveEntry> _byPath
			= new Dictionary<string, ArchiveEntry>(StringComparer.Ordinal);

		private readonly Dictionary<Guid, ArchiveEntry> _byGuid
			= new Dictionary<Guid, ArchiveEntry>();

		private readonly Dictionary<Guid, Guid[]> _dependenciesByFrom
			= new Dictionary<Guid, Guid[]>();

		private readonly Dictionary<string, ChainlinkRecord> _chainlinksByName
			= new Dictionary<string, ChainlinkRecord>(StringComparer.Ordinal);

		/// <summary>
		/// Creates the manifest and builds the lookup indices.
		/// </summary>
		public ArchiveManifest(
			ArchiveEntry[] entries,
			ChainlinkRecord[] chainlinks,
			DependencyEdge[] dependencies)
		{
			_entries = entries;
			_chainlinks = chainlinks;
			_dependencies = dependencies;

			for (int i = 0; i < _entries.Length; i++)
			{
				ArchiveEntry entry = _entries[i];

				_byPath[entry.Path] = entry;
				_byGuid[entry.Guid] = entry;
			}

			for (int i = 0; i < _chainlinks.Length; i++)
			{
				_chainlinksByName[_chainlinks[i].Name] = _chainlinks[i];
			}

			for (int i = 0; i < _dependencies.Length; i++)
			{
				_dependenciesByFrom[_dependencies[i].From] = _dependencies[i].Dependencies;
			}
		}

		/// <inheritdoc/>
		public IReadOnlyList<ArchiveEntry> Entries
		{
			get { return _entries; }
		}

		/// <inheritdoc/>
		public IReadOnlyList<ChainlinkRecord> Chainlinks
		{
			get { return _chainlinks; }
		}

		/// <inheritdoc/>
		public IReadOnlyList<DependencyEdge> Dependencies
		{
			get { return _dependencies; }
		}

		/// <summary>O(1) entry lookup by VFS path (ordinal).</summary>
		public bool TryGetEntry(string path, out ArchiveEntry entry)
		{
			return _byPath.TryGetValue(path, out entry);
		}

		/// <summary>O(1) entry lookup by guid.</summary>
		public bool TryGetEntry(Guid guid, out ArchiveEntry entry)
		{
			return _byGuid.TryGetValue(guid, out entry);
		}

		/// <summary>O(1) chainlink lookup by name.</summary>
		public bool TryGetChainlink(string name, out ChainlinkRecord record)
		{
			return _chainlinksByName.TryGetValue(name, out record);
		}

		/// <summary>O(1) dependency-edge lookup by dependent guid.</summary>
		public bool TryGetDependencies(Guid from, out Guid[] dependencies)
		{
			return _dependenciesByFrom.TryGetValue(from, out dependencies);
		}
	}
}
