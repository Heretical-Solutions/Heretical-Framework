namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Data for an N-bone chain fill: a short source chain driving a longer
	/// target chain (e.g. source (neck, head) filling target
	/// (neck1, neck2, neck3, head)). Consumed by the chain-fill pass
	/// (<c>ChainFillPass</c>).
	/// </summary>
	/// <remarks>
	/// The source chain delta rotation is distributed across the
	/// intermediate target joints by slerp-splitting with
	/// <see cref="IntermediateWeights"/> (uniform when <c>null</c>), after
	/// which the semantic end bone is landed exactly on its retargeted
	/// world orientation via the <see cref="Solver"/> IK solve.
	/// </remarks>
	public sealed class ChainMapping
	{
		/// <summary>
		/// Ordered source chain bone ids, endpoint first, semantic bone last
		/// (e.g. (neck, head)).
		/// </summary>
		public string[] SourceChainBoneIds;

		/// <summary>
		/// Ordered target chain bone ids, endpoint first, semantic bone last
		/// (e.g. (neck1, neck2, neck3, head)).
		/// </summary>
		public string[] TargetChainBoneIds;

		/// <summary>
		/// Slerp-split weights for the intermediate target joints
		/// (Σw = 1); <c>null</c> = uniform distribution.
		/// </summary>
		public float[] IntermediateWeights;

		/// <summary>IK solver used for the chain-fill landing.</summary>
		public EChainSolver Solver = EChainSolver.Auto;
	}
}
