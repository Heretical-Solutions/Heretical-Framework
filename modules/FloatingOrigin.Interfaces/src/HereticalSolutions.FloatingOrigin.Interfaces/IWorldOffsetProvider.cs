using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Holds the current global offset of the presentation space and resolves
	/// between the two spaces of the two-space rule:
	/// <c>presentation = global - CurrentOffset</c>.
	/// </summary>
	/// <remarks>
	/// <b>Global space</b> is stable and high-range (identity, manifests,
	/// gameplay, saves). <b>Presentation space</b> is engine-local — what
	/// transforms and renderers use. Only presentation-space objects ever
	/// move when a rebase fires; consumers resolve through this provider
	/// instead of caching presentation positions long-term.
	/// </remarks>
	public interface IWorldOffsetProvider
	{
		/// <summary>
		/// The current offset of the presentation origin in global space.
		/// </summary>
		Vector3 CurrentOffset { get; }

		/// <summary>
		/// Expresses a global-space position in presentation space
		/// (<c>global - CurrentOffset</c>).
		/// </summary>
		Vector3 ToPresentation(GlobalPosition global);

		/// <summary>
		/// Expresses a presentation-space position in global space
		/// (<c>presentation + CurrentOffset</c>).
		/// </summary>
		GlobalPosition ToGlobal(Vector3 presentation);
	}
}
