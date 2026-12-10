using System.Numerics;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Live-pull contract for a view that can produce a frustum: provides the
	/// source view-projection matrix plus a version stamp that changes
	/// whenever the matrix (and therefore the frustum) may have changed.
	/// </summary>
	/// <remarks>
	/// Unlike <see cref="Frustum3"/>, which is a snapshot value type, an
	/// <see cref="IFrustumView"/> reflects the current state of its source
	/// (e.g. a camera). Consumers compare <see cref="Version"/> to a previous
	/// value to decide whether re-extraction is needed; equal versions imply
	/// identical matrices.
	/// </remarks>
	public interface IFrustumView
	{
		/// <summary>
		/// Current combined view-projection matrix of the view
		/// (world -> clip), following the row-vector convention of
		/// <see cref="Matrix4x4"/> (point row-vector multiplied from the
		/// left: <c>clip = point * matrix</c>).
		/// </summary>
		Matrix4x4 ViewProjectionMatrix { get; }

		/// <summary>
		/// Clip-space depth convention of
		/// <see cref="ViewProjectionMatrix"/>.
		/// </summary>
		EClipSpaceConvention Convention { get; }

		/// <summary>
		/// Monotonic stamp that changes whenever
		/// <see cref="ViewProjectionMatrix"/> may have changed. Two reads
		/// that return the same value guarantee the same matrix.
		/// </summary>
		long Version { get; }
	}
}
