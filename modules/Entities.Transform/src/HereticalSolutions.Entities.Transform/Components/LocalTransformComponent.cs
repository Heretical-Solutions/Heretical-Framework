namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Local (parent-space) transform component: the per-entity input the
	/// world-transform resolver composes down the hierarchy. Store it on
	/// entities whose world position should resolve (read it through a
	/// backend-specific local-transform provider or your own).
	/// </summary>
	public struct LocalTransformComponent
	{
		/// <summary>The entity's local transform.</summary>
		public LocalTransform Transform;
	}
}