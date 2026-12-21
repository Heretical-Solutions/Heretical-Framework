using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Live state of one registered tracker root. Exposed by
	/// <see cref="AssetTracker.TrackerRoots"/>; mutated only by the tracker
	/// itself during scans.
	/// </summary>
	public sealed class TrackerRoot
	{
		private readonly List<AssetMetadata> metadata = new List<AssetMetadata>();

		internal TrackerRoot(string path, TrackerRootConfig config, TrackingRules rules)
		{
			Path = path;
			Config = config;
			Rules = rules;
		}

		/// <summary>Normalized absolute path of the tracker root folder.</summary>
		public string Path { get; }

		/// <summary>Configuration loaded from the <c>.tracker-root</c> file.</summary>
		public TrackerRootConfig Config { get; }

		/// <summary>Active include/exclude rules for this root.</summary>
		public TrackingRules Rules { get; }

		/// <summary>Metadata of all files currently tracked under this root.</summary>
		public IReadOnlyList<AssetMetadata> Metadata
		{
			get { return metadata; }
		}

		internal List<AssetMetadata> MutableMetadata
		{
			get { return metadata; }
		}

		internal void AddOrReplace(AssetMetadata entry)
		{
			for (int i = 0; i < metadata.Count; i++)
			{
				if (metadata[i].Guid == entry.Guid)
				{
					metadata[i] = entry;

					return;
				}
			}

			metadata.Add(entry);
		}

		internal bool RemoveByGuid(Guid guid)
		{
			for (int i = 0; i < metadata.Count; i++)
			{
				if (metadata[i].Guid == guid)
				{
					metadata.RemoveAt(i);

					return true;
				}
			}

			return false;
		}

		internal void ClearMetadata()
		{
			metadata.Clear();
		}
	}
}
