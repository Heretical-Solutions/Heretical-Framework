namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// The change-recording mechanism a tracker observes under. The policy is
	/// selected once, at tracker construction, per workload: each policy fits
	/// a different write path, and a tracker rejects the recording mechanisms
	/// of other policies so the declared selection is enforced, not advisory.
	/// <list type="table">
	/// <listheader><term>Policy</term><description>Fit</description></listheader>
	/// <item><term>ExplicitRecording</term><description>
	/// Small replicated or projected components written at scattered sites:
	/// the application records each change at the write site through the
	/// tracker's record methods. The tracker validates the declared state
	/// (liveness, component presence) before recording, so a record never
	/// claims a change that did not happen.</description></item>
	/// <item><term>SystemDeclaredWrites</term><description>
	/// High-frequency controlled systems: the system obtains tracked
	/// descriptors from the tracker and writes components through them; every
	/// successful write is recorded automatically. Reads pass through
	/// unchanged.</description></item>
	/// <item><term>SnapshotComparison</term><description>
	/// Low-frequency reconciliation or debugging: two world snapshots are
	/// diffed and the differences are recorded. Value comparison uses the
	/// supplied comparer or boxed default equality; reference-type components
	/// isolated differently between captures can produce false change records
	/// without a value-aware comparer.</description></item>
	/// </list>
	/// Structural synchronization (spawn/despawn observation from the manager
	/// registry) and the drain/structural-version machinery are available
	/// under every policy.
	/// </summary>
	public enum EEntityChangeTrackingPolicy
	{
		/// <summary>Application records changes explicitly at write sites.</summary>
		ExplicitRecording = 0,

		/// <summary>Systems write through tracker-issued tracked descriptors.</summary>
		SystemDeclaredWrites = 1,

		/// <summary>Changes are derived by diffing two world snapshots.</summary>
		SnapshotComparison = 2,
	}
}