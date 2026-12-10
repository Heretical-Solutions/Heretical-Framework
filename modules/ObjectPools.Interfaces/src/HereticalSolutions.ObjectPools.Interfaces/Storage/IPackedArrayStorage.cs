namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Packed-array storage with indexed access to live (checked-out) elements.
	/// Only meaningful for packed-array-backed pools; exposed separately so the
	/// generic pool core is not coupled to array indexing.
	/// </summary>
	/// <typeparam name="T">The type of the stored element.</typeparam>
	public interface IPackedArrayStorage<T>
		: IPoolStorage<T>
	{
		/// <summary>
		/// The number of currently checked-out (live) elements, occupying indices
		/// <c>[0, LiveCount)</c>.
		/// </summary>
		int LiveCount { get; }

		/// <summary>
		/// Gets the live element at <paramref name="index"/>.
		/// </summary>
		/// <param name="index">Index in <c>[0, LiveCount)</c>.</param>
		/// <returns>The live element at the index.</returns>
		T ElementAt(
			int index);

		/// <summary>
		/// Gets the live element at <paramref name="index"/>.
		/// </summary>
		/// <param name="index">Index in <c>[0, LiveCount)</c>.</param>
		T this[
			int index] { get; }
	}
}
