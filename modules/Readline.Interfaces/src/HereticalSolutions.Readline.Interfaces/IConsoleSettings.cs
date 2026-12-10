using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Console settings. The core ships an in-memory implementation; the Unity layer
	/// provides a PlayerPrefs-backed variant. Views react to <see cref="OnChanged"/>.
	/// </summary>
	public interface IConsoleSettings
	{
		/// <summary>
		/// Text scale, clamped to [0.5, 3.0]. Setting raises <see cref="OnChanged"/>.
		/// </summary>
		float TextScale { get; set; }

		/// <summary>
		/// Maximum number of output messages retained.
		/// </summary>
		int MaxMessages { get; }

		/// <summary>
		/// Maximum number of history entries retained.
		/// </summary>
		int MaxHistory { get; }

		/// <summary>
		/// Raised when a mutable setting (e.g. <see cref="TextScale"/>) changes.
		/// </summary>
		event Action OnChanged;
	}
}
