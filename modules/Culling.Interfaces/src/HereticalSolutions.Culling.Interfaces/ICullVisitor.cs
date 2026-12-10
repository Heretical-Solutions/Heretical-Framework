namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Allocation-free callback receiving the per-item result of a cull pass.
	/// Implementations should be structs passed by <c>ref</c> so the query
	/// path stays free of delegate and closure allocations.
	/// </summary>
	/// <typeparam name="TItem">Cullable item type.</typeparam>
	public interface ICullVisitor<TItem>
		where TItem : ICullable
	{
		/// <summary>
		/// Receives one item and its classification. Called once per visited
		/// candidate; the classification already reflects every filter of the
		/// <see cref="CullingView"/> (frustum, volumes, mask, distance bands,
		/// extra visibility filters).
		/// </summary>
		/// <returns>
		/// True to continue the cull, false to early-out (the cull stops
		/// visiting further candidates).
		/// </returns>
		bool Visit(TItem item, ECullClassification classification);
	}
}
