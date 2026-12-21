using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// One enforced relevance change: the tier of one (player, entity) pair
	/// moved from one value to another on the engine's evaluation tick. The
	/// engine raises this after driving the levers (interest, throttling,
	/// existence) for the pair, so a consumer can observe what the engine
	/// decided and enforced.
	/// </summary>
	public readonly struct RelevanceChange
	{
		/// <summary>The replication player id the change concerns.</summary>
		public readonly int PlayerId;

		/// <summary>The canonical entity the change concerns.</summary>
		public readonly UniverseEntityRef Canonical;

		/// <summary>The tier the pair held before the change.</summary>
		public readonly RelevanceTier PreviousTier;

		/// <summary>The tier the pair holds after the change.</summary>
		public readonly RelevanceTier CurrentTier;

		/// <summary>Whether the pair held a tier before the change (false on first enforcement).</summary>
		public readonly bool HadPreviousTier;

		/// <summary>Creates a relevance change.</summary>
		/// <param name="playerId">The replication player id.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="previousTier">The tier before the change.</param>
		/// <param name="currentTier">The tier after the change.</param>
		/// <param name="hadPreviousTier">Whether a tier was held before.</param>
		public RelevanceChange(int playerId, UniverseEntityRef canonical, RelevanceTier previousTier, RelevanceTier currentTier, bool hadPreviousTier)
		{
			PlayerId = playerId;
			Canonical = canonical;
			PreviousTier = previousTier;
			CurrentTier = currentTier;
			HadPreviousTier = hadPreviousTier;
		}
	}
}