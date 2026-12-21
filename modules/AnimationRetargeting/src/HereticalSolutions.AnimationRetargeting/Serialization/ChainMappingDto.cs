using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.ChainMapping"/>:
	/// an N-bone chain fill. Primitive fields only; <see cref="Solver"/>
	/// is a string (ordinal, case-sensitive: <c>"Auto"</c>,
	/// <c>"TwoBone"</c>, <c>"Fabrik"</c>, <c>"Dls"</c>, <c>"Ccd"</c> or
	/// <c>"GradientDescent"</c>).
	/// </summary>
	[Serializable]
	public sealed class ChainMappingDto
	{
		/// <summary>
		/// Ordered source chain bone ids, endpoint first, semantic bone
		/// last.
		/// </summary>
		public string[] SourceChainBoneIds;

		/// <summary>
		/// Ordered target chain bone ids, endpoint first, semantic bone
		/// last.
		/// </summary>
		public string[] TargetChainBoneIds;

		/// <summary>
		/// Slerp-split weights for the intermediate target joints;
		/// <c>null</c> = uniform distribution.
		/// </summary>
		public float[] IntermediateWeights;

		/// <summary>
		/// IK solver used for the chain-fill landing (ordinal,
		/// case-sensitive).
		/// </summary>
		public string Solver;
	}
}
