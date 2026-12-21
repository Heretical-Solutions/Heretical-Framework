using System;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Source of fresh guids for newly tracked files (spec §2: "guid allocation
	/// uses UUID.Generation where fresh guids are needed (tracking)").
	///
	/// The default <see cref="SystemGuidAllocator"/> is backed by
	/// <see cref="Guid.NewGuid"/>. Hosts that allocate guids through
	/// HereticalSolutions.UUID.Generation — or any other guid source — inject
	/// their own implementation via the <see cref="AssetTracker"/> constructor;
	/// this package never depends on a guid source directly.
	/// </summary>
	public interface IGuidAllocator
	{
		/// <summary>Allocates a fresh, previously unused guid.</summary>
		Guid Allocate();
	}

	/// <summary>
	/// Default <see cref="IGuidAllocator"/> backed by
	/// <see cref="Guid.NewGuid"/>.
	/// </summary>
	public sealed class SystemGuidAllocator : IGuidAllocator
	{
		/// <inheritdoc/>
		public Guid Allocate()
		{
			return Guid.NewGuid();
		}
	}
}
