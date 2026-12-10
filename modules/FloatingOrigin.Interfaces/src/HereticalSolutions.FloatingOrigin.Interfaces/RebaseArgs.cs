using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// The delta payload shared by every phase of a rebase notification.
	/// </summary>
	/// <remarks>
	/// The offset moved from <see cref="PreviousOffset"/> to
	/// <see cref="NewOffset"/>; <see cref="Delta"/> is
	/// <c>NewOffset - PreviousOffset</c>. A stationary object whose
	/// presentation-space position is <c>p</c> must be moved to
	/// <c>p - Delta</c> so its global position is preserved.
	/// During <see cref="ERebasePhase.Prepare"/> the provider still reports
	/// <see cref="PreviousOffset"/>; from <see cref="ERebasePhase.Apply"/>
	/// on it reports <see cref="NewOffset"/>.
	/// </remarks>
	public readonly struct RebaseArgs
	{
		/// <summary>The offset before the rebase.</summary>
		public readonly Vector3 PreviousOffset;

		/// <summary>The offset after the rebase.</summary>
		public readonly Vector3 NewOffset;

		/// <summary>
		/// The offset change (<c>NewOffset - PreviousOffset</c>).
		/// Presentation positions shift by <c>-Delta</c>.
		/// </summary>
		public readonly Vector3 Delta;

		/// <summary>
		/// Number of the rebase within the provider's lifetime, starting at
		/// 1 for the first rebase.
		/// </summary>
		public readonly long Sequence;

		/// <summary>
		/// The phase this notification is for. Always equal to the phase of
		/// the callback it arrives through; carried for handlers that log or
		/// forward the notification.
		/// </summary>
		public readonly ERebasePhase Phase;

		public RebaseArgs(
			Vector3 previousOffset,
			Vector3 newOffset,
			long sequence,
			ERebasePhase phase)
		{
			PreviousOffset = previousOffset;
			NewOffset = newOffset;
			Delta = newOffset - previousOffset;
			Sequence = sequence;
			Phase = phase;
		}

		/// <summary>
		/// Returns a copy of this payload marked with a different phase.
		/// </summary>
		public RebaseArgs ForPhase(ERebasePhase phase)
		{
			return new RebaseArgs(PreviousOffset, NewOffset, Sequence, phase);
		}
	}
}
