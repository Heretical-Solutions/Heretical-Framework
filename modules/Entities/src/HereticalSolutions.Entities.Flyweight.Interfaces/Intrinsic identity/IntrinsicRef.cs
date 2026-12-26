using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Generation-safe local handle to exactly one intrinsic record revision in
	/// exactly one registry. The reference resolves only the record revision it
	/// was issued for: it names the issuing registry (epoch), the record slot,
	/// the slot's lifetime generation, and the record revision. A reference
	/// whose slot generation no longer matches, whose registry does not hold the
	/// record, or whose record was retired does not resolve; references never
	/// migrate to a different revision or definition.
	/// </summary>
	public readonly struct IntrinsicRef : IEquatable<IntrinsicRef>
	{
		/// <summary>
		/// The issuing registry's identity. Zero for the default value; every
		/// live registry issues a distinct nonzero epoch.
		/// </summary>
		public readonly uint RegistryEpoch;

		/// <summary>
		/// The record slot in the issuing registry. Negative for the default
		/// value.
		/// </summary>
		public readonly int Slot;

		/// <summary>
		/// The slot's lifetime generation at issue time. Advanced whenever the
		/// slot's record is retired, so a reference stays invalid after its
		/// record is retired even before the slot is reused.
		/// </summary>
		public readonly uint Generation;

		/// <summary>
		/// The exact record revision. Revisions start at 1; zero is invalid.
		/// </summary>
		public readonly uint Revision;

		public IntrinsicRef(uint registryEpoch, int slot, uint generation, uint revision)
		{
			RegistryEpoch = registryEpoch;
			Slot = slot;
			Generation = generation;
			Revision = revision;
		}

		/// <summary>
		/// True when the reference carries an issuing registry, a non-negative
		/// slot, and a revision. Does not check current validity against any
		/// registry — resolution is the registry's job.
		/// </summary>
		public bool IsValid => RegistryEpoch != 0 && Slot >= 0 && Revision != 0;

		public static readonly IntrinsicRef None = new IntrinsicRef(0, -1, 0, 0);

		public bool Equals(IntrinsicRef other)
		{
			return RegistryEpoch == other.RegistryEpoch
				&& Slot == other.Slot
				&& Generation == other.Generation
				&& Revision == other.Revision;
		}

		public override bool Equals(object obj)
		{
			return obj is IntrinsicRef other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = RegistryEpoch.GetHashCode();
				hash = (hash * 397) ^ Slot;
				hash = (hash * 397) ^ Generation.GetHashCode();
				hash = (hash * 397) ^ Revision.GetHashCode();
				return hash;
			}
		}

		public static bool operator ==(IntrinsicRef left, IntrinsicRef right) => left.Equals(right);

		public static bool operator !=(IntrinsicRef left, IntrinsicRef right) => !left.Equals(right);

		public override string ToString()
		{
			return IsValid
				? $"Intrinsic(slot:{Slot}@gen:{Generation} rev:{Revision} reg:{RegistryEpoch})"
				: "Intrinsic(None)";
		}
	}
}