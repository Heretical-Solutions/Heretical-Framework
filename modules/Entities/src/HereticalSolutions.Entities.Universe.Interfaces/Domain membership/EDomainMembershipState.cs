namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// Lifecycle state of one canonical entity's membership in one domain:
	/// CREATING (the membership is being established), ACTIVE (the membership
	/// resolves and accepts operations), DETACHING (the membership is marked
	/// for removal and no longer resolves), or DESTROYED (the membership is
	/// retired with the canonical entity).
	/// </summary>
	public enum EDomainMembershipState
	{
		CREATING = 0,
		ACTIVE = 1,
		DETACHING = 2,
		DESTROYED = 3
	}
}