namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Ownership/authority over an entity.
	/// </summary>
	public enum EEntityOwnership
	{
		NONE = 0,
		LOCAL = 1,
		HOST = 2,
		CLIENT = 3,
		HOST_HEADLESS = 4
	}
}
