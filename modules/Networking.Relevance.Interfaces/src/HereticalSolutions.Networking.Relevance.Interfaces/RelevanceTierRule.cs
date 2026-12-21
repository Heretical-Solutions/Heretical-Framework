using System;

namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// One tier's lever mapping: what the enforcement engine does for an
	/// entity whose relevance tier for a player equals this rule's tier. A
	/// rule declares whether the entity is visible to the player (per-player
	/// interest), how many replication ticks must pass between two replicated
	/// field updates, and whether the entity replicates at all (its network
	/// existence).
	/// </summary>
	public readonly struct RelevanceTierRule
	{
		/// <summary>The tier value this rule governs.</summary>
		public readonly int Tier;

		/// <summary>Whether the entity is visible to the player at this tier.</summary>
		public readonly bool Visible;

		/// <summary>
		/// The minimum number of replication ticks between two replicated
		/// field updates at this tier; 1 updates every tick.
		/// </summary>
		public readonly int UpdateIntervalTicks;

		/// <summary>
		/// Whether the entity replicates at all at this tier; false removes
		/// the entity's network existence.
		/// </summary>
		public readonly bool Exists;

		/// <summary>Creates a tier rule.</summary>
		/// <param name="tier">The tier value this rule governs.</param>
		/// <param name="visible">Whether the entity is visible at this tier.</param>
		/// <param name="updateIntervalTicks">The minimum ticks between field updates.</param>
		/// <param name="exists">Whether the entity replicates at this tier.</param>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The update interval is below 1 tick.
		/// </exception>
		public RelevanceTierRule(int tier, bool visible, int updateIntervalTicks, bool exists)
		{
			if (updateIntervalTicks < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(updateIntervalTicks), "Update interval must be at least 1 tick.");
			}

			Tier = tier;
			Visible = visible;
			UpdateIntervalTicks = updateIntervalTicks;
			Exists = exists;
		}
	}
}