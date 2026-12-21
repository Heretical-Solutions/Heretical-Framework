using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// One variant of a chainlink: a guid at an explicit priority.
	/// </summary>
	public readonly struct ChainlinkVariant
	{
		/// <summary>Resolution priority; lower values win (priority-ordered list).</summary>
		public readonly int Priority;

		/// <summary>Guid of the variant asset (must exist as a manifest entry).</summary>
		public readonly Guid Guid;

		/// <summary>
		/// Creates the variant record.
		/// </summary>
		public ChainlinkVariant(int priority, Guid guid)
		{
			Priority = priority;
			Guid = guid;
		}
	}

	/// <summary>
	/// An authored variant list baked into the manifest: a name maps to a
	/// priority-ordered list of guids. Nothing is inferred from name collisions.
	/// </summary>
	public readonly struct ChainlinkRecord
	{
		/// <summary>Logical name of the chainlink.</summary>
		public readonly string Name;

		/// <summary>Variants sorted ascending by <see cref="ChainlinkVariant.Priority"/>.</summary>
		public readonly ChainlinkVariant[] Variants;

		/// <summary>
		/// Creates the chainlink record.
		/// </summary>
		public ChainlinkRecord(string name, ChainlinkVariant[] variants)
		{
			Name = name;
			Variants = variants;
		}
	}
}
