using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Locators.LocatorDefinition"/>:
	/// a named transform defined relative to a bone or the world.
	/// Primitive fields only; vectors/quaternions are flat float arrays
	/// (stride 3 for positions/offsets, stride 4 for rotations: x, y, z,
	/// w).
	/// </summary>
	[Serializable]
	public sealed class LocatorDefinitionDto
	{
		/// <summary>Stable identifier.</summary>
		public string Id;

		/// <summary>
		/// Id of the host bone the locator rides; <c>null</c> =
		/// world-static (or world-driven when <see cref="IsDynamic"/> is
		/// set).
		/// </summary>
		public string BoneId;

		/// <summary>
		/// Bone-local position offset or world position (stride 3: x, y,
		/// z).
		/// </summary>
		public float[] LocalOffset;

		/// <summary>
		/// Bone-local rotation offset or world rotation (stride 4: x, y,
		/// z, w).
		/// </summary>
		public float[] LocalRotationOffset;

		/// <summary>
		/// <c>true</c> = driven externally per frame; <c>false</c> =
		/// evaluated from the skeleton pose (bone-attached) or interpreted
		/// as world TRS (static).
		/// </summary>
		public bool IsDynamic;
	}
}
