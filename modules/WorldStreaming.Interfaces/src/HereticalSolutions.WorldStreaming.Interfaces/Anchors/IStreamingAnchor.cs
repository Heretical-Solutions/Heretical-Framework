using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// A point of interest in world space (the GTA "pivot"): usually a
	/// camera, also players, NPCs, sub-objectives. Multiple anchors are
	/// supported; each anchor contributes its volume/radius queries to the
	/// desired set of a streaming pass.
	/// </summary>
	/// <remarks>
	/// <see cref="Position"/> is expressed in STREAMING space (already
	/// translated by <see cref="IWorldOffsetProvider.CurrentOffset"/>).
	/// </remarks>
	public interface IStreamingAnchor
	{
		/// <summary>Anchor identity within the host's anchor set.</summary>
		int Id { get; }

		/// <summary>Current position in streaming space.</summary>
		Vector3 Position { get; }

		/// <summary>
		/// Interest volume attached to the anchor. May be a composite
		/// (frustum ∪ near sphere, etc.). May be null — the radius query
		/// (<see cref="LoadRadius"/>) then remains the anchor's contribution.
		/// </summary>
		IStreamingVolume Volume { get; }

		/// <summary>Distance component of interest: cells whose bounds come this close are desired.</summary>
		float LoadRadius { get; }

		/// <summary>
		/// Unload hysteresis radius; &gt;= <see cref="LoadRadius"/>. Residents
		/// are eligible for unload only when beyond this radius from every
		/// anchor.
		/// </summary>
		float UnloadRadius { get; }
	}
}
