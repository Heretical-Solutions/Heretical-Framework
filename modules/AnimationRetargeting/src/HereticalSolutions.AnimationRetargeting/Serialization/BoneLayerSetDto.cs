using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Layers.BoneLayerSet"/>:
	/// an ordered collection of named bone layers. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class BoneLayerSetDto
	{
		/// <summary>The layers of this set, in authoring order.</summary>
		public BoneLayerDto[] Layers;
	}
}
