using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Ducking (sidechain) rule implementation. Ticked by the board each Update.
	/// The duck factor applies on top of the target bus's chain via the board's
	/// routed-volume pass.
	/// </summary>
	public class DuckRule : IDuckRule
	{
		/// <inheritdoc/>
		public IBus TriggerBus { get; }

		/// <inheritdoc/>
		public IBus TargetBus { get; }

		/// <inheritdoc/>
		public float Amount { get; set; }

		/// <inheritdoc/>
		public float Attack { get; set; }

		/// <inheritdoc/>
		public float Release { get; set; }

		/// <inheritdoc/>
		public float CurrentFactor { get; private set; } = 1f;

		/// <summary>Creates the rule.</summary>
		public DuckRule(IBus triggerBus, IBus targetBus, float amount, float attack, float release)
		{
			TriggerBus = triggerBus ?? throw new ArgumentNullException(nameof(triggerBus));
			TargetBus = targetBus ?? throw new ArgumentNullException(nameof(targetBus));
			Amount = Math.Clamp(amount, 0f, 1f);
			Attack = Math.Max(0.001f, attack);
			Release = Math.Max(0.001f, release);
		}

		/// <summary>Ticked by the owning board.</summary>
		internal void Tick(float deltaTime, bool triggerActive)
		{
			float target = triggerActive ? 1f - Amount : 1f;
			float rate = triggerActive ? 1f / Attack : 1f / Release;

			if (CurrentFactor < target)
				CurrentFactor = Math.Min(target, CurrentFactor + rate * deltaTime);
			else
				CurrentFactor = Math.Max(target, CurrentFactor - rate * deltaTime);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
