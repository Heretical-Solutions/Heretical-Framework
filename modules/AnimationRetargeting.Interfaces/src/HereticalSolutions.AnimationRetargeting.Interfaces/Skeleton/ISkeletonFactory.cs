using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Creates <see cref="SkeletonModel"/> instances from bone definitions.
	/// </summary>
	/// <remarks>
	/// This is the seam through which the framework's DI bootstrap hands
	/// skeleton construction to consumers without exposing the concrete
	/// factory type. Implementations are stateless.
	/// </remarks>
	public interface ISkeletonFactory
	{
		/// <summary>
		/// Validates and topologically sorts the bone list and builds the
		/// skeleton model (including the world rest caches).
		/// </summary>
		/// <param name="bones">
		/// Bone definitions in any order; <see cref="BoneDefinition.ParentIndex"/>
		/// values are expressed in this list's indexing (<c>-1</c> for the
		/// root). The definitions are deep-copied — the caller may mutate or
		/// reuse them afterwards without affecting the model.
		/// </param>
		/// <param name="rootBoneId">Id of the root bone.</param>
		/// <returns>The validated, topologically sorted skeleton model.</returns>
		SkeletonModel Create(IReadOnlyList<BoneDefinition> bones, string rootBoneId);
	}
}
