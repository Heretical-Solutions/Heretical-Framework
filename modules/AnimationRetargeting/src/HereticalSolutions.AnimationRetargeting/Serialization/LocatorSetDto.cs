using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Locators.LocatorSet"/>:
	/// a named set of locator definitions with id lookup. Primitive
	/// fields only.
	/// </summary>
	[Serializable]
	public sealed class LocatorSetDto
	{
		/// <summary>Display name of the set.</summary>
		public string Name;

		/// <summary>The locator definitions of this set.</summary>
		public LocatorDefinitionDto[] Definitions;
	}
}
