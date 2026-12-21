using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO container for an ordered set of pass configs (a pipeline's
	/// persisted configuration). Primitive fields only (inside the
	/// entries).
	/// </summary>
	[Serializable]
	public sealed class PassConfigSetDto
	{
		/// <summary>Display name of the set.</summary>
		public string Name;

		/// <summary>The pass configs, in authoring order.</summary>
		public PassConfigDto[] Configs;
	}
}
