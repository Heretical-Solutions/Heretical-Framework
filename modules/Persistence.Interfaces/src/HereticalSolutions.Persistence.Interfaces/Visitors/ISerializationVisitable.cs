namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A type that knows how to serialize/populate itself. Highest-priority
	/// dispatch in the root visitor (before type-registered visitors).
	/// </summary>
	public interface ISerializationVisitable
	{
		/// <summary>Serializes this instance through the visitor's pipeline.</summary>
		bool AcceptSave(
			ISerializationVisitor visitor,
			ISerializer serializer);

		/// <summary>Populates this instance in place through the visitor's pipeline.</summary>
		bool AcceptPopulate(
			ISerializationVisitor visitor,
			ISerializer serializer);
	}
}
