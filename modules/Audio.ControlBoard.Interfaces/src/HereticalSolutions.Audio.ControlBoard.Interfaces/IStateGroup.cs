using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// State group — a discrete named value selector (e.g. "Surface" ∈ {Concrete, Grass, ...}).
	/// </summary>
	public interface IStateGroup : IDisposable
	{
		/// <summary>Group name.</summary>
		string Name { get; }

		/// <summary>Allowed values.</summary>
		IReadOnlyList<string> PossibleValues { get; }

		/// <summary>Current value. Raises ValueChanged.</summary>
		string CurrentValue { get; set; }

		/// <summary>Raised when the current value changes.</summary>
		event EventHandler<string> ValueChanged;
	}

	/// <summary>
	/// Switch — maps a state group's values to events. Setting SelectedValue to a
	/// mapped value triggers the corresponding event when played through the board.
	/// </summary>
	public interface ISwitch : IDisposable
	{
		/// <summary>Switch name.</summary>
		string Name { get; }

		/// <summary>Selected value (must be one of the state group's values).</summary>
		string SelectedValue { get; set; }

		/// <summary>Value → event map.</summary>
		IReadOnlyDictionary<string, IAudioEvent> MappedEvents { get; }

		/// <summary>Maps a value to an event.</summary>
		void Map(string value, IAudioEvent evt);

		/// <summary>Unmaps a value.</summary>
		void Unmap(string value);
	}
}
