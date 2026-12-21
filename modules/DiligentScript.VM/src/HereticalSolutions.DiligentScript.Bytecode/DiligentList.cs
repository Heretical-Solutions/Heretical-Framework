using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Script list value: a heterogeneous ordered collection of
	/// <see cref="DiligentValue"/>. Reference type, shared by reference.
	/// </summary>
	public sealed class DiligentList
	{
		private readonly List<DiligentValue> items;

		public DiligentList()
		{
			items = new List<DiligentValue>();
		}

		public DiligentList(int capacity)
		{
			items = new List<DiligentValue>(capacity);
		}

		public int Count => items.Count;

		public DiligentValue this[int index]
		{
			get => items[index];
			set => items[index] = value;
		}

		public void Push(DiligentValue value) => items.Add(value);

		public DiligentValue Pop()
		{
			if (items.Count == 0)
				throw new InvalidOperationException("POP FROM EMPTY LIST");

			var value = items[items.Count - 1];

			items.RemoveAt(items.Count - 1);

			return value;
		}

		public void InsertAt(int index, DiligentValue value) => items.Insert(index, value);

		public void RemoveAt(int index) => items.RemoveAt(index);

		public void Clear() => items.Clear();

		public IReadOnlyList<DiligentValue> Items => items;

		public override string ToString() => $"list[{items.Count}]";
	}
}
