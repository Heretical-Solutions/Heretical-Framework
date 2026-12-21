using System.Numerics;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A single keyframe of a rotation animation curve. Absolute time in
	/// seconds. Carries no tangents: v1 quaternion evaluation is nlerp
	/// between sign-unrolled keys; <see cref="Mode"/> is retained for
	/// future squad support.
	/// </summary>
	public struct QuatKey : ITimedKey
	{
		/// <summary>Key time in seconds.</summary>
		public float Time;

		/// <summary>Rotation at <see cref="Time"/> (sign-unrolled).</summary>
		public Quaternion Value;

		/// <summary>
		/// Tangent mode retained for future squad support; ignored by the
		/// v1 nlerp evaluator.
		/// </summary>
		public ETangentMode Mode;

		/// <summary>Creates a key with the given time, value and mode.</summary>
		public QuatKey(float time, Quaternion value, ETangentMode mode)
		{
			Time = time;
			Value = value;
			Mode = mode;
		}

		/// <summary>
		/// Creates an <see cref="ETangentMode.Auto"/> key.
		/// </summary>
		public static QuatKey Auto(float time, Quaternion value)
		{
			return new QuatKey(time, value, ETangentMode.Auto);
		}
	}
}
