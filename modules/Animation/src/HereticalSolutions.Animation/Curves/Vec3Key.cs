using System.Numerics;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A single keyframe of a <see cref="Vector3"/> animation curve.
	/// Absolute time in seconds. Tangents are stored as slopes (value per
	/// second, per component); the evaluator multiplies them by the segment
	/// duration.
	/// </summary>
	public struct Vec3Key : ITimedKey
	{
		/// <summary>Key time in seconds.</summary>
		public float Time;

		/// <summary>Value at <see cref="Time"/>.</summary>
		public Vector3 Value;

		/// <summary>Incoming tangent slope (value per second).</summary>
		public Vector3 InTangent;

		/// <summary>Outgoing tangent slope (value per second).</summary>
		public Vector3 OutTangent;

		/// <summary>How the tangents are derived.</summary>
		public ETangentMode Mode;

		/// <summary>
		/// Creates a key with the given time, value, tangents and mode.
		/// </summary>
		public Vec3Key(
			float time,
			Vector3 value,
			Vector3 inTangent,
			Vector3 outTangent,
			ETangentMode mode)
		{
			Time = time;
			Value = value;
			InTangent = inTangent;
			OutTangent = outTangent;
			Mode = mode;
		}

		/// <summary>
		/// Creates an <see cref="ETangentMode.Auto"/> key with zero tangents
		/// (resolved by the owning curve).
		/// </summary>
		public static Vec3Key Auto(float time, Vector3 value)
		{
			return new Vec3Key(time, value, Vector3.Zero, Vector3.Zero, ETangentMode.Auto);
		}
	}
}
