namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A time-sorted animation curve with structural key editing.
	/// </summary>
	/// <remarks>
	/// <b>Index invalidation:</b> key indices are invalidated by
	/// <see cref="AddKey"/>, <see cref="RemoveKey"/>,
	/// <see cref="MoveKeyTime"/> and <see cref="SetKey"/> with a different
	/// key time (the structural operations). Never reuse an index obtained
	/// before such an operation; re-acquire it from the return value or by
	/// searching.
	/// </remarks>
	/// <typeparam name="TKey">The key struct type (must expose Time).</typeparam>
	public interface ICurve<TKey> : ICurve
		where TKey : ITimedKey
	{
		/// <summary>
		/// Inserts <paramref name="key"/> keeping the list sorted by time
		/// (stable: an equal-time key lands after existing ones).
		/// </summary>
		/// <returns>The index the key was inserted at.</returns>
		int AddKey(TKey key);

		/// <summary>Removes the key at <paramref name="index"/>.</summary>
		void RemoveKey(int index);

		/// <summary>
		/// Moves the key at <paramref name="index"/> to
		/// <paramref name="newTime"/> and re-sorts the list.
		/// </summary>
		/// <returns>The key's new index after re-sorting.</returns>
		int MoveKeyTime(int index, float newTime);

		/// <summary>Returns the key at <paramref name="index"/>.</summary>
		TKey GetKey(int index);

		/// <summary>
		/// Whole-key replace at <paramref name="index"/>. Keeps the existing
		/// time unless <c>key.Time</c> differs — in that case the key is
		/// re-sorted and the call behaves as <see cref="MoveKeyTime"/>.
		/// </summary>
		void SetKey(int index, TKey key);
	}
}
