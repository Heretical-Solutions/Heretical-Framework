using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// In-memory <see cref="IConsoleSettings"/>. Used by the core console and by tests.
	/// The Unity layer provides a PlayerPrefs-backed variant for persistence.
	/// </summary>
	public class ConsoleSettings
		: IConsoleSettings
	{
		public const float MinTextScale = 0.5f;

		public const float MaxTextScale = 3.0f;

		private float textScale = 1.0f;

		public ConsoleSettings(
			int maxMessages = 1000,
			int maxHistory = 1000)
		{
			MaxMessages = maxMessages;

			MaxHistory = maxHistory;
		}

		/// <inheritdoc/>
		public float TextScale
		{
			get => textScale;
			set
			{
				float clamped = Clamp(value, MinTextScale, MaxTextScale);

				if (clamped.Equals(textScale))
				{
					return;
				}

				textScale = clamped;

				OnChanged?.Invoke();
			}
		}

		/// <inheritdoc/>
		public int MaxMessages { get; }

		/// <inheritdoc/>
		public int MaxHistory { get; }

		/// <inheritdoc/>
		public event Action OnChanged;

		private static float Clamp(float value, float min, float max)
		{
			if (value < min)
			{
				return min;
			}

			if (value > max)
			{
				return max;
			}

			return value;
		}
	}
}
