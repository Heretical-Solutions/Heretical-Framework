namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="FkTransferPass"/> (serializable DTO;
	/// architecture doc §7: every pass carries a config).
	/// </summary>
	/// <remarks>
	/// The toggles select which parts of the FK transfer run:
	/// rotation transfer and hips translation are the standard
	/// behavior; disabling rotation transfer leaves only hips translation
	/// (useful when another pass owns the rotations).
	/// </remarks>
	public sealed class FkTransferPassConfig
	{
		/// <summary>
		/// When <c>true</c> (default), the rest-delta rotation transfer
		/// (§6.1) runs for every mapped bone pair.
		/// </summary>
		public bool TransferRotations = true;

		/// <summary>
		/// When <c>true</c> (default), the hips translation scaling (§6.3)
		/// and the root motion modes run.
		/// </summary>
		public bool TransferHipsTranslation = true;
	}
}
