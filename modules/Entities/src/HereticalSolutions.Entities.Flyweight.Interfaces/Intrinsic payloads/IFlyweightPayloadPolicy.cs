namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Deep-freeze and canonicalization policy for a reference-typed intrinsic
	/// payload. Reference payloads are accepted only through such a policy:
	/// <see cref="Freeze"/> produces the immutable stored value at publication,
	/// so later mutation of the caller's instance cannot alter the record or
	/// invalidate its hash, and <see cref="GetCanonicalBytes"/> produces the
	/// deterministic byte encoding used for the record's content hash. Equal
	/// payload content must always produce equal canonical bytes; the bytes
	/// must not include padding, uninitialized memory, or non-content state.
	/// </summary>
	public interface IFlyweightPayloadPolicy
	{
		/// <summary>
		/// Produce the immutable stored value for a published payload. The
		/// result must have the same component type as the source and be
		/// deeply independent of it.
		/// </summary>
		object Freeze(object payload);

		/// <summary>
		/// The deterministic canonical byte encoding of a payload, used for the
		/// record content hash.
		/// </summary>
		byte[] GetCanonicalBytes(object payload);
	}
}