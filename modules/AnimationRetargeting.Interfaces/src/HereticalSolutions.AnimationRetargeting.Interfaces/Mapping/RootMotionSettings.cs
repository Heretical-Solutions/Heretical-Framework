namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Root motion handling settings stored on a
	/// <see cref="BoneMappingProfile"/>. Consumed by the retargeting
	/// pipeline (<c>PoseRetargeter</c>).
	/// </summary>
	/// <remarks>
	/// <see cref="Mode"/> decides the fate of the ground-projected hips
	/// path; the per-axis scale weights split the hips translation scaling
	/// (horizontal locomotion typically scales with leg length, while
	/// vertical crouch/jump may scale differently).
	/// </remarks>
	public sealed class RootMotionSettings
	{
		/// <summary>Root motion handling mode.</summary>
		public ERootMotionMode Mode = ERootMotionMode.Keep;

		/// <summary>
		/// Scale weight applied to the horizontal (X/Z) components of the
		/// hips translation delta. Default 1.
		/// </summary>
		public float HorizontalScale = 1f;

		/// <summary>
		/// Scale weight applied to the vertical (Y) component of the hips
		/// translation delta. Default 1.
		/// </summary>
		public float VerticalScale = 1f;
	}
}
