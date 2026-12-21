using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// State group implementation.
	/// </summary>
	public class StateGroup : IStateGroup
	{
		private readonly List<string> possibleValues;
		private string currentValue;

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IReadOnlyList<string> PossibleValues => possibleValues;

		/// <inheritdoc/>
		public string CurrentValue
		{
			get => currentValue;
			set
			{
				if (!possibleValues.Contains(value))
					throw new ArgumentException($"'{value}' is not a valid value for state group '{Name}'", nameof(value));
				if (currentValue == value) return;
				currentValue = value;
				ValueChanged?.Invoke(this, value);
			}
		}

		/// <inheritdoc/>
		public event EventHandler<string> ValueChanged;

		/// <summary>Creates the state group.</summary>
		public StateGroup(string name, IEnumerable<string> values)
		{
			Name = name;
			possibleValues = new List<string>(values ?? throw new ArgumentNullException(nameof(values)));
			if (possibleValues.Count == 0)
				throw new ArgumentException("State group requires at least one value", nameof(values));
			currentValue = possibleValues[0];
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}

	/// <summary>
	/// Switch implementation — maps state values to events.
	/// </summary>
	public class Switch : ISwitch
	{
		private readonly Dictionary<string, IAudioEvent> mappedEvents = new Dictionary<string, IAudioEvent>();
		private readonly IStateGroup stateGroup;
		private string selectedValue;

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public string SelectedValue
		{
			get => selectedValue;
			set
			{
				if (!stateGroup.PossibleValues.Contains(value))
					throw new ArgumentException($"'{value}' is not a valid value for switch '{Name}'", nameof(value));
				selectedValue = value;
				stateGroup.CurrentValue = value;
			}
		}

		/// <inheritdoc/>
		public IReadOnlyDictionary<string, IAudioEvent> MappedEvents => mappedEvents;

		/// <summary>Creates the switch.</summary>
		public Switch(string name, IStateGroup stateGroup)
		{
			Name = name;
			this.stateGroup = stateGroup ?? throw new ArgumentNullException(nameof(stateGroup));
			selectedValue = stateGroup.PossibleValues[0];
		}

		/// <inheritdoc/>
		public void Map(string value, IAudioEvent evt)
		{
			if (!stateGroup.PossibleValues.Contains(value))
				throw new ArgumentException($"'{value}' is not a valid value for switch '{Name}'", nameof(value));
			mappedEvents[value] = evt;
		}

		/// <inheritdoc/>
		public void Unmap(string value)
		{
			mappedEvents.Remove(value);
		}

		/// <inheritdoc/>
		public void Dispose() => mappedEvents.Clear();
	}
}
