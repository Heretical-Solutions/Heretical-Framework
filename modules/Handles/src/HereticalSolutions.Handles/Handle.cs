using System;

namespace HereticalSolutions.Handles
{
	/// <summary>
	/// Generation-stamped resource handle. Stale handles fail registry
	/// resolution instead of aliasing a recycled slot (ABA-safe): the
	/// generation counter changes whenever the slot is recycled, so a handle
	/// issued before the recycle can never resolve the new occupant.
	/// </summary>
	/// <typeparam name="T">The resource type the handle resolves to.</typeparam>
	public readonly struct Handle<T> : IHandle, IEquatable<Handle<T>>
	{
		/// <summary>Slot identity within the owning registry.</summary>
		public readonly uint Index;

		/// <summary>Staleness guard: incremented every time the slot is recycled. 0 = never issued.</summary>
		public readonly int Generation;

		/// <summary>
		/// Creates a handle for a registry slot.
		/// </summary>
		/// <param name="index">The slot identity.</param>
		/// <param name="generation">The slot's generation at issue time; 0 marks a never-issued handle.</param>
		public Handle(uint index, int generation)
		{
			Index = index;
			Generation = generation;
		}

		/// <summary>Whether this handle was issued by a registry (generation 0 = never issued).</summary>
		public bool IsValid => Generation != 0;

		/// <summary>The slot's staleness counter, exposed through the shared handle contract.</summary>
		int IHandle.Generation => Generation;

		/// <summary>The never-issued handle.</summary>
		public static readonly Handle<T> None = new Handle<T>(0, 0);

		/// <summary>Compares slot identity and generation.</summary>
		public bool Equals(Handle<T> other)
		{
			return Index == other.Index
				&& Generation == other.Generation;
		}

		/// <summary>Compares slot identity and generation against another object.</summary>
		public override bool Equals(object obj)
		{
			return obj is Handle<T> other && Equals(other);
		}

		/// <summary>Combines the slot identity and generation into a hash code.</summary>
		public override int GetHashCode()
		{
			unchecked
			{
				return ((int)Index * 397) ^ Generation;
			}
		}

		/// <summary>Equality by slot identity and generation.</summary>
		public static bool operator ==(Handle<T> left, Handle<T> right)
		{
			return left.Equals(right);
		}

		/// <summary>Inequality by slot identity and generation.</summary>
		public static bool operator !=(Handle<T> left, Handle<T> right)
		{
			return !left.Equals(right);
		}

		/// <summary>
		/// Formats an issued handle as <c>Handle(index:generation)</c>, or
		/// <c>Handle(None)</c> when never issued.
		/// </summary>
		public override string ToString()
		{
			return IsValid
				? $"Handle({Index}:{Generation})"
				: "Handle(None)";
		}
	}
}