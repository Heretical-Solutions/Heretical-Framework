namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// The consumer-implemented relevance seam: given one (player, entity)
	/// evaluation context, produce the entity's relevance tier for that
	/// player. The enforcement engine calls this per tracked player-entity
	/// pair on its evaluation tick; it is the single relevance decision
	/// point, and the engine never computes relevance itself. A game supplies
	/// distance, occlusion, faction, importance, or any other signal through
	/// its own policy implementation.
	/// </summary>
	public interface IRelevancePolicy
	{
		/// <summary>Evaluates the relevance tier for one (player, entity) pair.</summary>
		/// <param name="context">The evaluation context.</param>
		/// <returns>The tier for the pair.</returns>
		RelevanceTier Evaluate(RelevanceContext context);
	}
}