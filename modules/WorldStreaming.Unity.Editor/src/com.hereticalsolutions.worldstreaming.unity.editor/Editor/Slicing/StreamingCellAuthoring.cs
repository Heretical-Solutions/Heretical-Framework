using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Manual authoring override for a streamed object (spec §6): pins the
	/// object to explicit cell keys regardless of its renderer bounds, and
	/// applies baked cell flags (Pinned/Interior/NoEvict, spec §4.6) to the
	/// cells it lands in.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every override key names exactly one slice cell (a renderer pinned to
	/// several cells lists them all — multi-cell membership, spec §2.1).
	/// Overrides REPLACE bounds-derived membership; they do not merge with it.
	/// </para>
	/// <para>
	/// The slicer also writes its automatic assignments back into
	/// <see cref="AssignmentKeys"/> (when the slice is run with write-back
	/// enabled), so the mapping can be inspected and diffed without
	/// re-slicing. Entries created by write-back are added with
	/// <see cref="HasOverride"/> unset — an absent component or an empty
	/// override list means "no manual override" in every case.
	/// </para>
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/WorldStreaming/Streaming Cell Authoring")]
	public sealed class StreamingCellAuthoring : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Manual cell membership. When non-empty, these keys REPLACE the automatic world-bounds membership.")]
		private string[] overrideCellKeys = new string[0];

		[SerializeField]
		[Tooltip("Flags applied to the cells this object lands in (bake time).")]
		private StreamingCellFlags cellFlags = StreamingCellFlags.None;

		[SerializeField]
		[Tooltip("Last slice-run write-back: every cell key this object was assigned to (informational; not an override).")]
		private string[] assignmentKeys = new string[0];

		/// <summary>True when a manual override list is present.</summary>
		public bool HasOverride =>
			overrideCellKeys != null && overrideCellKeys.Length > 0;

		/// <summary>The manual override cell keys (never null).</summary>
		public string[] OverrideCellKeys => overrideCellKeys;

		/// <summary>Baked cell flags applied to the landed cells.</summary>
		public StreamingCellFlags CellFlags => cellFlags;

		/// <summary>
		/// The last slice write-back assignment (never null). Informational
		/// only — set by the slicer, consumed by the auditor and the
		/// inspector.
		/// </summary>
		public string[] AssignmentKeys => assignmentKeys;

		/// <summary>Replaces the manual override cell keys.</summary>
		public void SetOverrideCellKeys(string[] keys)
		{
			overrideCellKeys = keys ?? new string[0];
		}

		/// <summary>Replaces the baked cell flags.</summary>
		public void SetCellFlags(StreamingCellFlags flags)
		{
			cellFlags = flags;
		}

		/// <summary>Replaces the write-back assignment keys.</summary>
		public void SetAssignmentKeys(string[] keys)
		{
			assignmentKeys = keys ?? new string[0];
		}

		/// <summary>Clears the write-back assignment keys.</summary>
		public void ClearAssignmentKeys()
		{
			assignmentKeys = new string[0];
		}
	}
}
