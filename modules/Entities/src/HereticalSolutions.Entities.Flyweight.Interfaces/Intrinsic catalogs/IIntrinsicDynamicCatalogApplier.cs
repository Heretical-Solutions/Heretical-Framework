namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Applies a runtime intrinsic-catalog update to a catalog state. The
	/// backend-neutral application seam: a server-side wire composition delivers
	/// decoded updates through it without depending on any particular catalog
	/// implementation, and the applying side verifies the update's manifest hash
	/// and materializes each new entry's record before adopting it.
	/// <para>
	/// Application is exact and honest: an update whose base version does not
	/// match the applier's current catalog version, whose manifest hash does not
	/// verify over the full catalog, or whose entries reference content the
	/// applier cannot carry, fails with a reason — nothing is substituted and
	/// nothing is silently dropped.
	/// </para>
	/// </summary>
	public interface IIntrinsicDynamicCatalogApplier
	{
		/// <summary>
		/// Applies a catalog update: a full-catalog update replaces the applied
		/// state when its version is not behind, a delta extends it only when
		/// its base version matches exactly.
		/// </summary>
		/// <param name="update">The update to apply.</param>
		/// <param name="failureReason">The honest rejection reason when application fails.</param>
		/// <returns>Whether the update was applied.</returns>
		bool TryApplyUpdate(IntrinsicCatalogUpdate update, out string failureReason);
	}
}