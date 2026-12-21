using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Locators
{
	/// <summary>
	/// A named transform defined relative to a bone or the world
	/// (architecture doc §8): correction targets on the target rig/scene
	/// ("belt", "stock", "grip", "barrel") and tracking sources on the
	/// source rig ("hand", "grenade").
	/// </summary>
	/// <remarks>
	/// <para>
	/// Bone-attached locators (<see cref="BoneId"/> set, not dynamic) are
	/// evaluated from the skeleton pose: the locator's world transform is
	/// the bone's world transform rigidly offset by
	/// <see cref="LocalOffset"/> / <see cref="LocalRotationOffset"/>
	/// (<c>world = boneWorld * offset</c>; bone scale is not applied to the
	/// offset — locator offsets are rigid).
	/// </para>
	/// <para>
	/// Static locators (<see cref="BoneId"/> <c>null</c>, not dynamic) are
	/// world-fixed: <see cref="LocalOffset"/> /
	/// <see cref="LocalRotationOffset"/> are interpreted as world-space TRS.
	/// </para>
	/// <para>
	/// Dynamic locators (<see cref="IsDynamic"/>) are driven externally per
	/// frame (e.g. a weapon transform the host animates outside the
	/// retargeted skeletons). Their world data is supplied by the host at
	/// runtime — see
	/// <c>PoseDrivenLocatorResolver.DynamicLocatorTrackProvider</c>.
	/// </para>
	/// </remarks>
	public sealed class LocatorDefinition
	{
		/// <summary>Stable identifier (keyed in <c>LocatorSet</c>).</summary>
		public string Id;

		/// <summary>
		/// Id of the host bone the locator rides; <c>null</c> = world-static
		/// (or world-driven when <see cref="IsDynamic"/> is set).
		/// </summary>
		public string BoneId;

		/// <summary>
		/// Bone-local position offset (bone-attached locators) or world
		/// position (static locators). Unused for dynamic locators.
		/// </summary>
		public Vector3 LocalOffset;

		/// <summary>
		/// Bone-local rotation offset (bone-attached locators) or world
		/// rotation (static locators). Unused for dynamic locators.
		/// </summary>
		public Quaternion LocalRotationOffset = Quaternion.Identity;

		/// <summary>
		/// <c>true</c> = driven externally per frame (e.g. a weapon
		/// transform); the pose-driven resolver cannot evaluate it from the
		/// skeleton and requires host-supplied world data. <c>false</c> =
		/// evaluated from the skeleton pose (bone-attached) or interpreted
		/// as world TRS (static).
		/// </summary>
		public bool IsDynamic;
	}
}
