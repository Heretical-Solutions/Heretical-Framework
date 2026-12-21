using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// Polymorphic DTO envelope for one pass config: a <see cref="Kind"/>
	/// tag plus one nullable payload slot per supported config type.
	/// Primitive fields only (inside the payloads).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Polymorphism is explicit, via the <see cref="Kind"/> switch — the
	/// wire formats (System.Text.Json, YamlDotNet) are used without
	/// polymorphic discriminators, so the payloads stay plain DTOs and
	/// the payloads of other kinds stay <c>null</c>. Recognized kinds
	/// (ordinal, case-sensitive):
	/// </para>
	/// <list type="bullet">
	/// <item><description><c>"FkTransfer"</c> → <see cref="FkTransfer"/></description></item>
	/// <item><description><c>"LayerMask"</c> → <see cref="LayerMask"/></description></item>
	/// <item><description><c>"LocatorCorrection"</c> → <see cref="LocatorCorrection"/></description></item>
	/// <item><description><c>"GripAlignment"</c> → <see cref="GripAlignment"/></description></item>
	/// <item><description><c>"FootPlant"</c> → <see cref="FootPlant"/></description></item>
	/// <item><description><c>"CurveBuild"</c> → <see cref="CurveBuild"/></description></item>
	/// <item><description><c>"TwistBoneFollow"</c> → <see cref="TwistBoneFollow"/></description></item>
	/// </list>
	/// <para>
	/// The chain-fill pass carries no config of its own: it consumes the
	/// profile's chain mappings
	/// (<see cref="HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingProfile.ChainMappings"/>),
	/// which persist inside <see cref="BoneMappingProfileDto"/> — hence no
	/// <c>"ChainFill"</c> kind exists here.
	/// </para>
	/// <para>
	/// An unknown <see cref="Kind"/> fails deserialization with a
	/// <see cref="FormatException"/> (surfaced as a <c>false</c> return
	/// from the <c>TryDeserialize</c>/<c>TryFrom*</c> members of
	/// <see cref="RetargetingSerializer"/>).
	/// </para>
	/// </remarks>
	[Serializable]
	public sealed class PassConfigDto
	{
		/// <summary>The config kind tag (ordinal, case-sensitive).</summary>
		public string Kind;

		/// <summary>Payload when <see cref="Kind"/> is <c>"FkTransfer"</c>.</summary>
		public FkTransferPassConfigDto FkTransfer;

		/// <summary>Payload when <see cref="Kind"/> is <c>"LayerMask"</c>.</summary>
		public LayerMaskConfigDto LayerMask;

		/// <summary>Payload when <see cref="Kind"/> is <c>"LocatorCorrection"</c>.</summary>
		public LocatorCorrectionConfigDto LocatorCorrection;

		/// <summary>Payload when <see cref="Kind"/> is <c>"GripAlignment"</c>.</summary>
		public GripAlignmentConfigDto GripAlignment;

		/// <summary>Payload when <see cref="Kind"/> is <c>"FootPlant"</c>.</summary>
		public FootPlantPassConfigDto FootPlant;

		/// <summary>Payload when <see cref="Kind"/> is <c>"CurveBuild"</c>.</summary>
		public CurveBuildPassConfigDto CurveBuild;

		/// <summary>Payload when <see cref="Kind"/> is <c>"TwistBoneFollow"</c>.</summary>
		public TwistBoneFollowPassConfigDto TwistBoneFollow;
	}
}
