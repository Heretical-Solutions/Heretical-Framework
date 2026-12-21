namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Well-known submesh bucket keys. Text quads are keyed by their font instance
	/// (one submesh per font atlas); sprite quads share <see cref="SpriteAtlas"/>.
	/// Compared by reference within a single build.
	/// </summary>
	public static class MeshBucketKeys
	{
		public static readonly object SpriteAtlas = new object();

		/// <summary>Fallback key for text quads whose font reference is unavailable.</summary>
		public static readonly object BaseFont = new object();
	}
}
