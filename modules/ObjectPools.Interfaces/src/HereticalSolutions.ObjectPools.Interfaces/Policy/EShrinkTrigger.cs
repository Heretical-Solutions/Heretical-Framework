namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// When a pool gives elements back (shrinks).
	/// </summary>
	public enum EShrinkTrigger
	{
		/// <summary>Never shrink.</summary>
		NEVER,

		/// <summary>Shrink when, after a push, pushed/total exceeds a ratio.</summary>
		ON_PUSH_RATIO,

		/// <summary>Shrink after the pool has been idle for a duration.</summary>
		ON_IDLE,

		/// <summary>Shrink only when explicitly requested.</summary>
		MANUAL_ONLY
	}
}
