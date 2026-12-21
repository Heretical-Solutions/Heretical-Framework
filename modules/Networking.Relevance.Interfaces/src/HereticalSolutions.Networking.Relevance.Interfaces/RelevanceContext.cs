using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// The inputs one relevance evaluation sees: the player, the canonical
	/// entity, and the current replication tick. The context deliberately
	/// carries no position or spatial state — relevance inputs such as
	/// distance, occlusion, faction, or importance are the consumer policy's
	/// own concern, read from whatever game state the policy captures.
	/// </summary>
	public readonly struct RelevanceContext
	{
		/// <summary>The replication player id the evaluation concerns.</summary>
		public readonly int PlayerId;

		/// <summary>The canonical entity the evaluation concerns.</summary>
		public readonly UniverseEntityRef Canonical;

		/// <summary>The replication tick the evaluation runs on.</summary>
		public readonly int Tick;

		/// <summary>Creates a relevance context.</summary>
		/// <param name="playerId">The replication player id.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="tick">The replication tick.</param>
		public RelevanceContext(int playerId, UniverseEntityRef canonical, int tick)
		{
			PlayerId = playerId;
			Canonical = canonical;
			Tick = tick;
		}
	}
}