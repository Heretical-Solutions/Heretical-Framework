namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Which spawn-pipeline stage failed. Validation covers malformed
	/// requests; the rest map 1:1 to the ordered pipeline stages.
	/// </summary>
	public enum ESpawnStage
	{
		NONE = 0,
		VALIDATION = 1,
		REF_ALLOCATION = 2,
		NATIVE_CREATION = 3,
		PROTOTYPE_APPLICATION = 4,
		OVERRIDE_APPLICATION = 5,
		TRANSFORM_SEEDING = 6,
		VIEW_BINDING = 7,
		POST_SPAWN = 8,
		REGISTRATION = 9
	}

	/// <summary>
	/// Structured spawn failure: which stage, why. No silent defaults, no broad catches.
	/// </summary>
	public readonly struct SpawnError
	{
		public readonly ESpawnStage FailedStage;

		public readonly string Reason;

		public SpawnError(ESpawnStage failedStage, string reason)
		{
			FailedStage = failedStage;
			Reason = reason;
		}

		public static readonly SpawnError None = new SpawnError(ESpawnStage.NONE, null);

		public override string ToString() => $"{FailedStage}: {Reason}";
	}
}
