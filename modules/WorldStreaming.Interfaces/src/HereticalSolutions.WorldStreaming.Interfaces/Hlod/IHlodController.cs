using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Promotion/demotion controller over the HLOD tile pyramid (spec §4.4).
	/// A resolved parent suppresses its entire subtree; demotion loads
	/// children first, then unloads the parent proxy (overlap by one pass).
	/// </summary>
	/// <remarks>
	/// The pyramid itself is built at bake time and stored in the manifest;
	/// this controller only walks it. The transition STYLE (crossfade vs.
	/// hard swap) is an adapter-level concern — the controller sequences
	/// load/unload timing only.
	/// </remarks>
	public interface IHlodController
	{
		/// <summary>
		/// Computes the resolved target level of every relevant cell and
		/// appends them to <paramref name="targetLevels"/> as
		/// (cell id, level) pairs. A cell resolved at a parent level appears
		/// with the parent's id, not its own.
		/// </summary>
		/// <param name="candidates">
		/// Cells to resolve (the pass's desired LOD-0 candidate set).
		/// </param>
		/// <param name="viewPosition">View position (streaming space).</param>
		/// <param name="targetLevels">
		/// Destination buffer; appended to, not cleared.
		/// </param>
		void ComputeTargetLevels(
			IReadOnlyList<StreamingCellId> candidates,
			Vector3 viewPosition,
			List<KeyValuePair<StreamingCellId, int>> targetLevels);
	}
}
