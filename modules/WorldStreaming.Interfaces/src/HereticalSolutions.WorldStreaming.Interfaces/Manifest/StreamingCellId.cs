using System;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Identity of a streaming cell. Lightweight value type: an ordinal used
	/// for all comparisons and stable tie-breaking, plus an optional
	/// human-readable name for diagnostics and baking.
	/// </summary>
	/// <remarks>
	/// The orchestrator never parses ids. Determinism (identical anchor
	/// histories producing identical residency sequences) is anchored on
	/// <see cref="Ordinal"/> comparisons; equal ids compare equal.
	/// The zero ordinal with no name is <see cref="Null"/> — an absent id,
	/// used e.g. for the parent link of pyramid-root cells.
	/// </remarks>
	public readonly struct StreamingCellId
		: IEquatable<StreamingCellId>, IComparable<StreamingCellId>
	{
		/// <summary>Process-unique ordinal. Stable for the lifetime of the id.</summary>
		public readonly int Ordinal;

		/// <summary>Optional human-readable name (cell key, baked name). May be null.</summary>
		public readonly string Name;

		public StreamingCellId(int ordinal, string name = null)
		{
			Ordinal = ordinal;
			Name = name;
		}

		/// <summary>The absent cell id (ordinal 0, no name).</summary>
		public static StreamingCellId Null => new StreamingCellId(0, null);

		/// <summary>True when this id is <see cref="Null"/>.</summary>
		public bool IsNull => Ordinal == 0 && Name == null;

		public bool Equals(StreamingCellId other)
		{
			// Identity is the ordinal; the name is decoration on interned ids.
			return Ordinal == other.Ordinal;
		}

		public override bool Equals(object obj)
		{
			return obj is StreamingCellId other && Equals(other);
		}

		public int CompareTo(StreamingCellId other)
		{
			return Ordinal.CompareTo(other.Ordinal);
		}

		public override int GetHashCode()
		{
			return Ordinal;
		}

		public override string ToString()
		{
			return Name != null
				? $"Cell({Ordinal}:{Name})"
				: $"Cell({Ordinal})";
		}

		public static bool operator ==(StreamingCellId left, StreamingCellId right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(StreamingCellId left, StreamingCellId right)
		{
			return !left.Equals(right);
		}
	}
}
