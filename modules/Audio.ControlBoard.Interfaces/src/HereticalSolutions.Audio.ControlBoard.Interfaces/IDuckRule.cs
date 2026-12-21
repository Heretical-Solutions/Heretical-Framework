using System;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Ducking (sidechain) rule: while a trigger bus has playing voices,
	/// the target bus's volume is reduced by <see cref="Amount"/>.
	/// </summary>
	public interface IDuckRule : IDisposable
	{
		/// <summary>Trigger bus (signal source).</summary>
		IBus TriggerBus { get; }

		/// <summary>Target bus (gets ducked).</summary>
		IBus TargetBus { get; }

		/// <summary>Volume reduction when active (0..1, subtractive on effective chain).</summary>
		float Amount { get; set; }

		/// <summary>Seconds to reach full duck.</summary>
		float Attack { get; set; }

		/// <summary>Seconds to restore after the trigger goes silent.</summary>
		float Release { get; set; }

		/// <summary>Current duck factor (1 = no duck, 0 = fully ducked).</summary>
		float CurrentFactor { get; }
	}
}
