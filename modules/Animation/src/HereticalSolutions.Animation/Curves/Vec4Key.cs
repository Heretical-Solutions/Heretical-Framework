using System.Numerics;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A single keyframe of a <see cref="Vector4"/> animation curve.
	/// Absolute time in seconds. Tangents are stored as slopes (value per
	/// second, per component); the evaluator multiplies them by the segment
	/// duration.
	/// </summary>
	public struct Vec4Key : ITimedKey
	{
		/// <summary>Key time in seconds.</summary>
		public float Time;

		/// <summary>Value at <see cref="Time"/>.</summary>
		public Vector4 Value;

		/// <summary>Incoming tangent slope (value per second).</summary>
		public Vector4 InTangent;

		/// <summary>Outgoing tangent slope (value per second).</summary>
		public Vector4 OutTangent;

		/// <summary>How the tangents are derived.</summary>
		public ETangentMode Mode;

		/// <summary>
		/// Creates a key with the given time, value, tangents and mode.
		/// </summary>
		public Vec4Key(
			float time,
			Vector4 value,
			Vector4 inTangent,
			Vector4 outTangent,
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
		public static Vec4Key Auto(float time, Vector4 value)
		{
			return new Vec4Key(time, value, Vector4.Zero, Vector4.Zero, ETangentMode.Auto);
		}
	}
}
