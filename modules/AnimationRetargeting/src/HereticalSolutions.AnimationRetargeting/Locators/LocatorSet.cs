namespace HereticalSolutions.AnimationRetargeting.Locators
{
	/// <summary>
	/// A named set of <see cref="LocatorDefinition"/>s with id lookup
	/// (architecture doc §8: the locator table a retarget session
	/// carries).
	/// </summary>
	/// <remarks>
	/// Plain DTO with linear lookups — locator sets are small (dozens at
	/// most) and edited live, so no dictionary cache is kept (a cache would
	/// silently stale on in-place edits). Duplicate ids resolve to the
	/// first definition.
	/// </remarks>
	public sealed class LocatorSet
	{
		/// <summary>Display name of the set.</summary>
		public string Name;

		/// <summary>The locator definitions of this set.</summary>
		public LocatorDefinition[] Definitions = new LocatorDefinition[0];

		/// <summary>
		/// The definition with the given id, or <c>null</c> when the set
		/// contains no such id (or the id is <c>null</c>).
		/// </summary>
		public LocatorDefinition Find(string id)
		{
			int index = IndexOf(id);

			return index >= 0 ? Definitions[index] : null;
		}

		/// <summary>
		/// Index of the definition with the given id, or <c>-1</c> when the
		/// set contains no such id (or the id is <c>null</c>).
		/// </summary>
		public int IndexOf(string id)
		{
			if (id == null)
			{
				return -1;
			}

			for (int i = 0; i < Definitions.Length; i++)
			{
				LocatorDefinition def = Definitions[i];

				if (def != null && def.Id == id)
				{
					return i;
				}
			}

			return -1;
		}
	}
}
