using System.Collections.Generic;

using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Authored test-only <see cref="IPool{T}"/>: a stack-backed node pool that
	/// hands out recycled elements and creates a fresh one when empty, mirroring
	/// the default grow behaviour of the V1 configurable stack pool the source
	/// fixtures used. It lets the base fixtures construct collections directly
	/// through the accepted <see cref="IPool{T}"/> contract without any V1
	/// dependency. Pushed elements are recorded so node recycling is observable.
	/// </summary>
	internal sealed class FakeNodePool<T>
		: IPool<T>
		where T : new()
	{
		private readonly Stack<T> available = new Stack<T>();

		public int PushedCount { get; private set; }

		public int PoppedCount { get; private set; }

		public int AvailableCount => available.Count;

		public T Pop()
		{
			PoppedCount++;

			return available.Count > 0
				? available.Pop()
				: new T();
		}

		public T Pop(
			IPoolPopArgument[] args)
		{
			return Pop();
		}

		public bool TryPop(
			out T element)
		{
			if (available.Count == 0)
			{
				element = default;

				return false;
			}

			element = Pop();

			return true;
		}

		public void Push(
			T element)
		{
			PushedCount++;

			available.Push(element);
		}
	}
}
