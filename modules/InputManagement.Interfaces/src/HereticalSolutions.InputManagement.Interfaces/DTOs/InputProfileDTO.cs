using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable input profile: the complete, versioned save format of an
	/// action mapping. Pure data — runtime graphs are compiled from it and
	/// never serialized directly.
	/// </summary>
	[Serializable]
	public sealed class InputProfileDTO
	{
		/// <summary>Current save-format version.</summary>
		public const int CURRENT_VERSION = 1;

		/// <summary>Save-format version for migration.</summary>
		public int Version = CURRENT_VERSION;

		/// <summary>Unique profile id.</summary>
		public string ProfileId;

		/// <summary>Display name.</summary>
		public string ProfileName;

		/// <summary>Optional description.</summary>
		public string Description;

		/// <summary>Platform/device tag this profile targets (e.g. "desktop", "steam-deck").</summary>
		public string PlatformTag;

		/// <summary>True for built-in presets; user profiles are false.</summary>
		public bool IsPreset;

		/// <summary>All actions in this profile.</summary>
		public List<InputActionDTO> Actions = new List<InputActionDTO>();

		/// <summary>All context definitions in this profile.</summary>
		public List<InputContextDTO> Contexts = new List<InputContextDTO>();

		/// <summary>Last modification time (UTC).</summary>
		public DateTime LastModified = DateTime.UtcNow;

		/// <summary>Finds an action by id, or null.</summary>
		public InputActionDTO FindAction(string actionId)
		{
			for (int i = 0; i < Actions.Count; i++)
			{
				if (Actions[i].ActionId == actionId)
				{
					return Actions[i];
				}
			}

			return null;
		}
	}
}
