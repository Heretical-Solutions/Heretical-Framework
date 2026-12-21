using System.Numerics;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A single keyframe of a <see cref="Vector2"/> animation curve.
	/// Absolute time in seconds. Tangents are stored as slopes (value per
	/// second, per component); the evaluator multiplies them by the segment
	/// duration.
	/// </summary>
	public struct Vec2Key : ITimedKey
	{
		/// <summary>Key time in seconds.</summary>
		public float Time;

		/// <summary>Value at <see cref="Time"/>.</summary>
		public Vector2 Value;

		/// <summary>Incoming tangent slope (value per second).</summary>
		public Vector2 InTangent;

		/// <summary>Outgoing tangent slope (value per second).</summary>
		public Vector2 OutTangent;

		/// <summary>How the tangents are derived.</summary>
		public ETangentMode Mode;

		/// <summary>
		/// Creates a key with the given time, value, tangents and mode.
		/// </summary>
		public Vec2Key(
			float time,
			Vector2 value,
			Vector2 inTangent,
			Vector2 outTangent,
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
		public static Vec2Key Auto(float time, Vector2 value)
		{
			return new Vec2Key(time, value, Vector2.Zero, Vector2.Zero, ETangentMode.Auto);
		}
	}
}
