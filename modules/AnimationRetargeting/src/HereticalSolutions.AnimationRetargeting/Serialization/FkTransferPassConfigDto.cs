using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.FkTransferPassConfig"/>:
	/// the toggles of the base FK transfer pass. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class FkTransferPassConfigDto
	{
		/// <summary>Whether the rest-delta rotation transfer runs.</summary>
		public bool TransferRotations;

		/// <summary>
		/// Whether the hips translation scaling and the root motion modes
		/// run.
		/// </summary>
		public bool TransferHipsTranslation;
	}
}
