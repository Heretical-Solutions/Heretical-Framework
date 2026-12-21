namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// The six link kinds. Links are immutable records resolved by
	/// the runtime manager itself — one resolution path, no second registry.
	/// </summary>
	public enum AssetLinkKind : byte
	{
		/// <summary>Payload lives inside a mounted archive (ranged read by archive path).</summary>
		VFSLink = 0,

		/// <summary>Payload is an OS file relative to the configured content root.</summary>
		OSLink = 1,

		/// <summary>Payload is a direct in-memory instance hand-off.</summary>
		RTLink = 2,

		/// <summary>Alias to another asset, resolved through the runtime's name index.</summary>
		Symlink = 3,

		/// <summary>Alias to another asset, resolved through the runtime's guid index.</summary>
		Hardlink = 4,

		/// <summary>Priority-sorted variant list; resolution picks the first available variant.</summary>
		Chainlink = 5,
	}
}
