namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Pooling/stasis semantics: a despawned-with-intent-to-respawn entity keeps
	/// its descriptor in stasis while its view returns to the pool; respawn
	/// reactivates both.
	/// </summary>
	public interface IReadOnlyReusableEntity
	{
		bool IsInStasis { get; }
	}

	public interface IReusableEntity : IReadOnlyReusableEntity
	{
		new bool IsInStasis { get; set; }
	}
}
