namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The outcome of one interaction evaluation tick.
	/// </summary>
	public readonly struct InteractionResult
	{
		/// <summary>
		/// Whether the requirement reports active this tick. Edge
		/// interactions report true only on the tick they fire; state
		/// interactions report true every tick their condition holds.
		/// </summary>
		public readonly bool Active;

		/// <summary>
		/// True on the specific tick the interaction completed/fired
		/// (subset of <see cref="Active"/> ticks). Drives
		/// <see cref="EActionPhase.Started"/>.
		/// </summary>
		public readonly bool Fired;

		/// <summary>
		/// Progress 0..1 for time-based interactions (Hold progress,
		/// Sequence step progress); 0 for instantaneous ones.
		/// </summary>
		public readonly float Progress;

		public InteractionResult(
			bool active,
			bool fired,
			float progress)
		{
			Active = active;

			Fired = fired;

			Progress = progress;
		}

		/// <summary>Inactive, no progress.</summary>
		public static InteractionResult Inactive => default;

		/// <summary>Active without a fire edge (state interactions mid-condition).</summary>
		public static InteractionResult ActiveState => new InteractionResult(true, false, 0f);

		/// <summary>Active with a fire edge (the tick an interaction completes).</summary>
		public static InteractionResult FiredNow => new InteractionResult(true, true, 1f);
	}
}
