using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Locators
{
	/// <summary>
	/// World-space TRS over time for one locator (architecture doc §8).
	/// </summary>
	/// <remarks>
	/// Plain sampled arrays on a uniform frame grid (frame <c>i</c> sits at
	/// <c>i / FrameRate</c> seconds) — per-frame pass consumption needs no
	/// curve machinery; curves from the Animation family can be derived
	/// from the samples if a persistent representation is ever required.
	/// </remarks>
	public sealed class LocatorTrack
	{
		/// <summary>Id of the locator this track belongs to.</summary>
		public string LocatorId;

		/// <summary>World-space positions, one per frame.</summary>
		public Vector3[] Positions;

		/// <summary>World-space rotations, one per frame.</summary>
		public Quaternion[] Rotations;

		/// <summary>Frame rate the track was baked at (frames per second).</summary>
		public float FrameRate;
	}
}
