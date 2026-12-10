namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Carries an element's live-region index, so the packed-array lease can push
	/// an element back in O(1) instead of scanning for it. Declared inside the
	/// ObjectPools package so ObjectPools takes no dependency on Collections.
	/// </summary>
	public interface IIndexed
	{
		/// <summary>
		/// Gets or sets the index of the object.
		/// </summary>
		int Index { get; set; }
	}

	/// <summary>
	/// Carries intrusive previous/next links, so the linked-list lease can unlink
	/// an element in O(1) without a separate node allocation. Declared inside the
	/// ObjectPools package for the same reason as <see cref="IIndexed"/>. Stays
	/// public because the linked-list lease exposes these links in its public
	/// property signatures.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public interface ILinkedListLink<T>
	{
		/// <summary>The element value (satisfied by the base lease's value).</summary>
		T Value { get; set; }

		/// <summary>The previous link in the list.</summary>
		ILinkedListLink<T> Previous { get; set; }

		/// <summary>The next link in the list.</summary>
		ILinkedListLink<T> Next { get; set; }
	}
}
