namespace HereticalSolutions.Animation.Unity.EditorTools
{
	/// <summary>
	/// How <see cref="AnimationClipAssetWriter"/> exports rotation
	/// channels.
	/// </summary>
	public enum RotationExportMode
	{
		/// <summary>
		/// Euler angles (degrees), unrolled across ±360° jumps, written
		/// to the <c>localEulerAnglesRaw</c> bindings (the curve binding
		/// name Unity's own editor tooling emits for euler-rotation
		/// curves; it maps onto the serialized
		/// <c>m_LocalEulerAnglesHint</c> property). Default.
		/// </summary>
		EulerUnrolled,

		/// <summary>
		/// Quaternion components written to the
		/// <c>m_LocalRotation.x/y/z/w</c> bindings.
		/// </summary>
		Quaternion
	}
}
