namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Outcome of validating a <see cref="BoneMappingProfile"/> against a
	/// source/target skeleton pair.
	/// </summary>
	/// <remarks>
	/// Validation never throws on odd profile content; everything is
	/// reported through the string buckets.
	/// </remarks>
	public sealed class MappingValidationReport
	{
		/// <summary>
		/// Coverage as a percentage (0..100) of source bones with an
		/// existing target mapping. 100 for an empty source skeleton.
		/// </summary>
		public float Coverage;

		/// <summary>
		/// Warnings: ids of retarget-enabled deforming source bones
		/// (<see cref="Skeleton.BoneRole.Deforming"/> with
		/// <see cref="Skeleton.BoneDefinition.RetargetEnabled"/> set) that
		/// have no target mapping.
		/// </summary>
		public string[] UnmappedDeformingBones = new string[0];

		/// <summary>
		/// Human-readable notes about ambiguous matches and lost duplicate
		/// target collisions (carried over from the auto-mapping pass).
		/// </summary>
		public string[] AmbiguousMatches = new string[0];

		/// <summary>
		/// Errors: invalid entry references and hierarchy conflicts
		/// (a mapped source bone whose nearest mapped ancestor maps to a
		/// target that is not an ancestor of the bone's own target).
		/// </summary>
		public string[] CyclesOrHierarchyConflicts = new string[0];

		/// <summary>
		/// <c>true</c> when <see cref="CyclesOrHierarchyConflicts"/> is
		/// non-empty.
		/// </summary>
		public bool HasErrors
		{
			get => CyclesOrHierarchyConflicts != null
				&& CyclesOrHierarchyConflicts.Length > 0;
		}

		/// <summary>
		/// <c>true</c> when <see cref="UnmappedDeformingBones"/> or
		/// <see cref="AmbiguousMatches"/> is non-empty.
		/// </summary>
		public bool HasWarnings
		{
			get => (UnmappedDeformingBones != null
					&& UnmappedDeformingBones.Length > 0)
				|| (AmbiguousMatches != null
					&& AmbiguousMatches.Length > 0);
		}
	}
}
