using System;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// RTPC implementation — value + optional mapping curve (Unity-free Func delegate).
	/// </summary>
	public class Rtpc : IRtpc
	{
		private float value;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public float Min { get; }

		/// <inheritdoc/>
		public float Max { get; }

		/// <inheritdoc/>
		public float Value
		{
			get => value;
			set
			{
				float clamped = Math.Clamp(value, Min, Max);
				if (Math.Abs(clamped - this.value) < float.Epsilon) return;
				this.value = clamped;
				ValueChanged?.Invoke(this, clamped);
			}
		}

		/// <inheritdoc/>
		public Func<float, float> Curve { get; set; }

		/// <inheritdoc/>
		public float EvaluatedValue => Evaluate(value);

		/// <inheritdoc/>
		public event EventHandler<float> ValueChanged;

		/// <summary>Creates the RTPC.</summary>
		public Rtpc(string name, float min, float max)
		{
			if (max <= min)
				throw new ArgumentException("RTPC max must be greater than min", nameof(max));
			Name = name;
			Min = min;
			Max = max;
			this.value = min;
		}

		/// <inheritdoc/>
		public float Evaluate(float raw)
		{
			float normalized = (Math.Clamp(raw, Min, Max) - Min) / (Max - Min);
			float mapped = Curve?.Invoke(normalized) ?? normalized;
			return Min + Math.Clamp(mapped, 0f, 1f) * (Max - Min);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
