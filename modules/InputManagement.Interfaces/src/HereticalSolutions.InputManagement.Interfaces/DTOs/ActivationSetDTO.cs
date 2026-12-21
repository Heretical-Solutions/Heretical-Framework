using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable activation set: requirements that must ALL be satisfied
	/// on the same tick for the set to trigger its action. Sets within one
	/// action combine with OR.
	/// </summary>
	[Serializable]
	public sealed class ActivationSetDTO
	{
		/// <summary>Optional display name for UI (e.g. "Keyboard", "Gamepad hold").</summary>
		public string DisplayName;

		/// <summary>AND-combined requirements.</summary>
		public List<RequirementDTO> Requirements = new List<RequirementDTO>();

		/// <summary>
		/// Index into <see cref="Requirements"/> selecting which requirement's
		/// value the action adopts when the set is satisfied. -1 = last
		/// requirement (the typical "modifier(s) + value key" convention).
		/// </summary>
		public int ValueSourceIndex = -1;

		/// <summary>Single-requirement set factory.</summary>
		public static ActivationSetDTO Of(
			params RequirementDTO[] requirements)
		{
			var set = new ActivationSetDTO();

			set.Requirements.AddRange(requirements);

			return set;
		}
	}
}
