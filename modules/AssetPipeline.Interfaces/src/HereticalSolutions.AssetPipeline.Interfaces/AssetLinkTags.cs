namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Well-known link-kind tag strings stored in <see cref="ArchiveEntry.LinkKind"/>.
	/// The tags are the stable baked representation; <see cref="AssetLinkKind"/> is
	/// the runtime representation. Null/empty tags map to
	/// <see cref="AssetLinkKind.VFSLink"/> (a plain archive payload).
	/// </summary>
	public static class AssetLinkTags
	{
		/// <summary>Tag for <see cref="AssetLinkKind.VFSLink"/>.</summary>
		public const string VFSLink = "VFSLink";

		/// <summary>Tag for <see cref="AssetLinkKind.OSLink"/>.</summary>
		public const string OSLink = "OSLink";

		/// <summary>Tag for <see cref="AssetLinkKind.RTLink"/>.</summary>
		public const string RTLink = "RTLink";

		/// <summary>Tag for <see cref="AssetLinkKind.Symlink"/>.</summary>
		public const string Symlink = "Symlink";

		/// <summary>Tag for <see cref="AssetLinkKind.Hardlink"/>.</summary>
		public const string Hardlink = "Hardlink";

		/// <summary>Tag for <see cref="AssetLinkKind.Chainlink"/>.</summary>
		public const string Chainlink = "Chainlink";

		/// <summary>
		/// Converts a link kind to its baked tag string.
		/// </summary>
		public static string ToTag(AssetLinkKind kind)
		{
			switch (kind)
			{
				case AssetLinkKind.VFSLink: return VFSLink;
				case AssetLinkKind.OSLink: return OSLink;
				case AssetLinkKind.RTLink: return RTLink;
				case AssetLinkKind.Symlink: return Symlink;
				case AssetLinkKind.Hardlink: return Hardlink;
				case AssetLinkKind.Chainlink: return Chainlink;
				default:
					throw new System.ArgumentOutOfRangeException(
						nameof(kind),
						kind,
						"Unknown link kind.");
			}
		}

		/// <summary>
		/// Parses a baked tag string. Null/empty tags parse as
		/// <see cref="AssetLinkKind.VFSLink"/> (plain archive payload). Returns
		/// false for unrecognized tags — callers must fail explicitly rather than
		/// guess a resolution path.
		/// </summary>
		public static bool TryParse(string tag, out AssetLinkKind kind)
		{
			if (string.IsNullOrEmpty(tag) || tag == VFSLink)
			{
				kind = AssetLinkKind.VFSLink;
				return true;
			}

			switch (tag)
			{
				case OSLink: kind = AssetLinkKind.OSLink; return true;
				case RTLink: kind = AssetLinkKind.RTLink; return true;
				case Symlink: kind = AssetLinkKind.Symlink; return true;
				case Hardlink: kind = AssetLinkKind.Hardlink; return true;
				case Chainlink: kind = AssetLinkKind.Chainlink; return true;
				default:
					kind = AssetLinkKind.VFSLink;
					return false;
			}
		}
	}
}
