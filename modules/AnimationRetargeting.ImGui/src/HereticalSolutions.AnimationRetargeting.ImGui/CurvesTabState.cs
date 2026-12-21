using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// Which baked-clip channel of the selected bone the Curves tab edits.
	/// </summary>
	/// <remarks>
	/// Maps onto the Animation family's channel properties
	/// (LocalPosition / LocalRotation / LocalScale) in the editor bridge;
	/// declared here so the engine-free layer never references the
	/// Animation assemblies.
	/// </remarks>
	public enum ECurveChannelKind
	{
		/// <summary>Local position channel (Vec3 keys).</summary>
		Position = 0,

		/// <summary>Local rotation channel (quaternion keys).</summary>
		Rotation = 1,

		/// <summary>Local scale channel (Vec3 keys).</summary>
		Scale = 2
	}

	/// <summary>
	/// The trajectory op the Curves tab's parameter fields currently
	/// describe (drives <see cref="CurvesTabState.PendingOpPreview"/>).
	/// </summary>
	public enum ECurveOpKind
	{
		/// <summary>No op parameterized yet.</summary>
		None = 0,

		/// <summary>World-space translate over a time range.</summary>
		Translate = 1,

		/// <summary>Swing-amplitude scale about the range-start pose.</summary>
		ScaleSwing = 2,

		/// <summary>Timing warp of a range into a new range.</summary>
		Warp = 3
	}

	/// <summary>
	/// One row of the Curves tab's key table: a mirrored curve key as
	/// plain data (time + up to four value components; rotation channels
	/// use all four, position/scale the first three).
	/// </summary>
	public sealed class CurveKeyRow
	{
		/// <summary>Key time in clip-local seconds.</summary>
		public float Time;

		/// <summary>Value component X (quaternion X on rotation channels).</summary>
		public float X;

		/// <summary>Value component Y (quaternion Y on rotation channels).</summary>
		public float Y;

		/// <summary>Value component Z (quaternion Z on rotation channels).</summary>
		public float Z;

		/// <summary>Value component W (quaternion W; 0 on vector channels).</summary>
		public float W;
	}

	/// <summary>
	/// The Curves tab's engine-free state (architecture doc §9.2 tab 5):
	/// the selected bone/channel, the mirrored key table of the session's
	/// working clip, the multi-selection, the op parameter fields, and
	/// the pending-op preview string. Mutated by the editor bridge in
	/// response to <see cref="IWorkbenchCommands"/> curve intents; the
	/// bookkeeping logic lives in <see cref="CurvesTabBookkeeping"/> so it
	/// stays headless-testable.
	/// </summary>
	public sealed class CurvesTabState
	{
		/// <summary>
		/// The bone whose channel is being edited (a bone id of the
		/// skeleton the working clip was baked against — the retarget
		/// TARGET skeleton); <c>null</c> when none is selected.
		/// </summary>
		public string SelectedBoneId;

		/// <summary>The channel kind being edited.</summary>
		public ECurveChannelKind Channel = ECurveChannelKind.Position;

		/// <summary>
		/// The mirrored key rows of the selected (bone, channel) curve,
		/// ordered by ascending time. Indices into this list are the key
		/// indices of the underlying curve.
		/// </summary>
		public readonly List<CurveKeyRow> Keys = new List<CurveKeyRow>();

		/// <summary>
		/// The multi-selection: indices into <see cref="Keys"/>, kept
		/// sorted ascending by <see cref="CurvesTabBookkeeping"/>.
		/// </summary>
		public readonly List<int> SelectedKeyIndices = new List<int>();

		// --- Op parameter fields (edited by the tab's drag inputs) --- //

		/// <summary>Translate op: world-space delta X.</summary>
		public float TranslateX;

		/// <summary>Translate op: world-space delta Y.</summary>
		public float TranslateY;

		/// <summary>Translate op: world-space delta Z.</summary>
		public float TranslateZ;

		/// <summary>Translate op: range start (clip seconds).</summary>
		public float TranslateT0;

		/// <summary>Translate op: range end (clip seconds).</summary>
		public float TranslateT1;

		/// <summary>Swing op: deviation scale (1 = unchanged).</summary>
		public float SwingScale = 1f;

		/// <summary>Swing op: range start (also the reference pose time).</summary>
		public float SwingT0;

		/// <summary>Swing op: range end.</summary>
		public float SwingT1;

		/// <summary>Warp op: source range start.</summary>
		public float WarpT0;

		/// <summary>Warp op: source range end.</summary>
		public float WarpT1;

		/// <summary>Warp op: target range start.</summary>
		public float WarpNewT0;

		/// <summary>Warp op: target range end.</summary>
		public float WarpNewT1;

		/// <summary>
		/// The op the parameter fields were last edited for (set by the
		/// draw layer; <see cref="CurvesTabBookkeeping.UpdateOpPreview"/>
		/// renders it into <see cref="PendingOpPreview"/>).
		/// </summary>
		public ECurveOpKind PendingOp = ECurveOpKind.None;

		/// <summary>
		/// One-line description of the pending op and its current
		/// parameters (assembled by
		/// <see cref="CurvesTabBookkeeping.UpdateOpPreview"/>).
		/// </summary>
		public string PendingOpPreview = string.Empty;

		// --- Mirrored working-clip info (written by the bridge) --- //

		/// <summary>
		/// <c>true</c> while the session holds a working clip (baked this
		/// session and adopted for editing).
		/// </summary>
		public bool HasWorkingClip;

		/// <summary>Display name of the working clip.</summary>
		public string WorkingClipName = "<none>";

		/// <summary>
		/// <c>true</c> when the working clip was edited after the bake
		/// that produced it (the baked asset on disk no longer matches —
		/// re-bake or write-back to persist).
		/// </summary>
		public bool WorkingClipDirty;

		/// <summary>
		/// <c>true</c> when the session retains a baked clip the working
		/// clip can be (re)adopted from (the "Edit last bake" action).
		/// </summary>
		public bool CanEditLastBake;

		/// <summary><c>true</c> when the session undo stack is non-empty.</summary>
		public bool CanUndo;

		/// <summary><c>true</c> when the session redo stack is non-empty.</summary>
		public bool CanRedo;

		/// <summary>Working clip duration in seconds (0 when none).</summary>
		public float ClipDuration;
	}
}
