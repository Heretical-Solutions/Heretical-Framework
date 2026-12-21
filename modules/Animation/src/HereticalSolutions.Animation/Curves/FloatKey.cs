namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// A single keyframe of a scalar animation curve. Absolute time in
	/// seconds. Tangents are stored as slopes (value per second); the
	/// evaluator multiplies them by the segment duration.
	/// </summary>
	public struct FloatKey : ITimedKey
	{
		/// <summary>Key time in seconds.</summary>
		public float Time;

		/// <summary>Value at <see cref="Time"/>.</summary>
		public float Value;

		/// <summary>Incoming tangent slope (value per second).</summary>
		public float InTangent;

		/// <summary>Outgoing tangent slope (value per second).</summary>
		public float OutTangent;

		/// <summary>How the tangents are derived.</summary>
		public ETangentMode Mode;

		/// <summary>
		/// Creates a key with the given time, value, tangents and mode.
		/// </summary>
		public FloatKey(
			float time,
			float value,
			float inTangent,
			float outTangent,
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
		public static FloatKey Auto(float time, float value)
		{
			return new FloatKey(time, value, 0f, 0f, ETangentMode.Auto);
		}
	}
}
