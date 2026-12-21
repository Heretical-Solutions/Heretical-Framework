using System;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Real-Time Parameter Control — a curve-driven value that can be bound to
	/// audio properties. Unity-free: the curve is a plain mapping function
	/// (Unity's AnimationCurve binding belongs to the Unity adapter layer).
	/// </summary>
	public interface IRtpc : IDisposable
	{
		/// <summary>Stable id.</summary>
		Guid Id { get; }

		/// <summary>Parameter name (unique within the board).</summary>
		string Name { get; }

		/// <summary>Current raw value (clamped to [Min, Max]). Raises ValueChanged.</summary>
		float Value { get; set; }

		/// <summary>Raw value domain minimum.</summary>
		float Min { get; }

		/// <summary>Raw value domain maximum.</summary>
		float Max { get; }

		/// <summary>
		/// Optional mapping curve — receives normalized input (0..1), returns
		/// normalized output (0..1). Null = identity.
		/// </summary>
		Func<float, float> Curve { get; set; }

		/// <summary>Evaluates the mapped value for a raw input.</summary>
		float Evaluate(float raw);

		/// <summary>Current mapped value (Evaluate of current Value).</summary>
		float EvaluatedValue { get; }

		/// <summary>Raised when Value changes.</summary>
		event EventHandler<float> ValueChanged;
	}
}
