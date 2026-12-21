using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable action definition: a named, categorized action with a
	/// declared value kind and its OR-combined activation sets.
	/// </summary>
	[Serializable]
	public sealed class InputActionDTO
	{
		/// <summary>Unique action id (e.g. "move", "jump", "fire").</summary>
		public string ActionId;

		/// <summary>Display name for UI.</summary>
		public string DisplayName;

		/// <summary>Organizational category (e.g. "Movement", "Combat", "UI").</summary>
		public string Category;

		/// <summary>
		/// The value kind this action produces. Declared, never sniffed:
		/// requirement values are coerced to this kind (see architecture §6.5).
		/// </summary>
		public EInputValueKind ExpectedValue;

		/// <summary>OR-combined activation sets.</summary>
		public List<ActivationSetDTO> Sets = new List<ActivationSetDTO>();

		/// <summary>Built-in presets cannot be deleted, only overridden by user profiles.</summary>
		public bool IsBuiltIn;

		public InputActionDTO()
		{
		}

		public InputActionDTO(
			string actionId,
			EInputValueKind expectedValue,
			string displayName = null)
		{
			ActionId = actionId;

			ExpectedValue = expectedValue;

			DisplayName = displayName ?? actionId;
		}
	}
}
