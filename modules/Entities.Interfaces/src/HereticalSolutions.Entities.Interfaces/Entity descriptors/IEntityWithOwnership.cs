namespace HereticalSolutions.Entities
{
	public interface IReadOnlyEntityWithOwnership
	{
		EEntityOwnership Ownership { get; }
	}

	public interface IEntityWithOwnership : IReadOnlyEntityWithOwnership
	{
		new EEntityOwnership Ownership { get; set; }
	}
}
