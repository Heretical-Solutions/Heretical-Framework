using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Timelines;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// Serializes animation clips and timelines to/from text wire formats
	/// (<see cref="EWireFormat"/>). Registered as a singleton by the
	/// Animation module binder.
	/// </summary>
	/// <remarks>
	/// Defined in the core assembly (not <c>Animation.Interfaces</c>)
	/// because the contract exposes <see cref="AnimationClipData"/>/
	/// <see cref="TimelineData"/> and the Interfaces assembly cannot
	/// reference the core assembly (<see cref="IAnimationClipLibrary"/>
	/// precedent).
	/// </remarks>
	public interface IAnimationSerializer
	{
		/// <summary>
		/// Serializes <paramref name="clip"/> to a text payload in
		/// <paramref name="format"/>.
		/// </summary>
		string Serialize(AnimationClipData clip, EWireFormat format);

		/// <summary>
		/// Attempts to deserialize an <see cref="AnimationClipData"/> from
		/// <paramref name="text"/>. Returns <c>false</c> (without
		/// throwing) on malformed payloads.
		/// </summary>
		bool TryDeserialize(
			string text,
			EWireFormat format,
			out AnimationClipData clip);

		/// <summary>
		/// Serializes <paramref name="timeline"/> to a text payload in
		/// <paramref name="format"/>.
		/// </summary>
		string Serialize(TimelineData timeline, EWireFormat format);

		/// <summary>
		/// Attempts to deserialize a <see cref="TimelineData"/> from
		/// <paramref name="text"/>. Returns <c>false</c> (without
		/// throwing) on malformed payloads.
		/// </summary>
		bool TryDeserialize(
			string text,
			EWireFormat format,
			out TimelineData timeline);
	}
}
