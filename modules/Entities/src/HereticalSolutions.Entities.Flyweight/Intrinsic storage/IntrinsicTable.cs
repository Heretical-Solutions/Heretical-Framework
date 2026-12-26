using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Non-generic handle over a component's typed row storage, so publication
	/// can store caller values without reflection while typed reads reach the
	/// typed rows directly.
	/// </summary>
	internal abstract class IntrinsicTable
	{
		public abstract int Count { get; }

		public abstract Array Rows { get; }

		public abstract int AddBoxed(object value);
	}

	/// <summary>
	/// Growable typed row table for one component type. Rows are stored typed
	/// (never boxed): reads return a read-only view straight into the row
	/// storage, without boxing. Growth reallocates the row array; references
	/// taken into the old array are invalid after growth — reads are valid
	/// until the next structural change.
	/// </summary>
	internal sealed class IntrinsicTable<T> : IntrinsicTable
	{
		private const int InitialCapacity = 4;

		private T[] rows;

		private int count;

		public IntrinsicTable()
		{
			rows = new T[InitialCapacity];
		}

		public override int Count => count;

		public override Array Rows => rows;

		public int Add(in T value)
		{
			if (count == rows.Length)
				Array.Resize(ref rows, rows.Length * 2);

			rows[count] = value;
			return count++;
		}

		public override int AddBoxed(object value)
		{
			return Add((T)value);
		}

		public ref readonly T GetRow(int index)
		{
			return ref rows[index];
		}
	}
}