namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// Configuration of a <see cref="ITimeUpdater"/>. Immutable policy flags;
	/// <see cref="Active"/> and <see cref="Scale"/> are mutable at runtime.
	/// </summary>
	public class TimeUpdaterDescriptor
	{
		/// <summary>
		/// Default per-sync emission cap for fixed-delta mode (ruling 2026-08-02:
		/// bounded by default, overridable per updater).
		/// </summary>
		public const int DEFAULT_MAX_EMISSIONS_PER_SYNC = 8;

		public string ID { get; private set; }

		public bool Togglable { get; private set; }

		public bool Active { get; set; }

		public bool Scalable { get; private set; }

		public float Scale { get; set; }

		public bool HasFixedDelta { get; private set; }

		public float FixedDelta { get; private set; }

		public bool CanHaveNegativeDelta { get; private set; }

		/// <summary>
		/// Maximum number of fixed-step emissions per synchronization. A value
		/// &lt;= 0 means no limit.
		/// </summary>
		public int MaxEmissionsPerSync { get; set; }

		public EFixedDeltaOverflowPolicy OverflowPolicy { get; set; }

		public TimeUpdaterDescriptor(
			string id,
			bool togglable = true,
			bool active = true,
			bool scalable = true,
			float scale = 1f,
			bool hasFixedDelta = false,
			float fixedDelta = 0.02f,
			bool canHaveNegativeDelta = false,
			int maxEmissionsPerSync = DEFAULT_MAX_EMISSIONS_PER_SYNC,
			EFixedDeltaOverflowPolicy overflowPolicy = EFixedDeltaOverflowPolicy.DiscardRemainder)
		{
			ID = id;

			Togglable = togglable;

			Active = active;

			Scalable = scalable;

			Scale = scale;

			HasFixedDelta = hasFixedDelta;

			FixedDelta = fixedDelta;

			CanHaveNegativeDelta = canHaveNegativeDelta;

			MaxEmissionsPerSync = maxEmissionsPerSync;

			OverflowPolicy = overflowPolicy;
		}
	}
}
