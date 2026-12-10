namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Compares two values of type <typeparamref name="T"/> under a given
	/// operation. Register one per value type in
	/// <c>BlackboardComparerRegistry</c>; there is no central switch to
	/// edit when adding a type.
	/// </summary>
	public interface IBlackboardComparer<T>
	{
		bool Compare(T current, T expected, ComparisonOp op);
	}
}
