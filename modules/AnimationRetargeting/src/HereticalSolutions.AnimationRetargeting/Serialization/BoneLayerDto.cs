using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Layers.BoneLayer"/>:
	/// a named, weighted subset of a skeleton's bones. Primitive fields
	/// only.
	/// </summary>
	[Serializable]
	public sealed class BoneLayerDto
	{
		/// <summary>Display / lookup name.</summary>
		public string Name;

		/// <summary>
		/// Ids of the bones the layer covers. May be <c>null</c> or empty
		/// (the layer then covers no bones).
		/// </summary>
		public string[] BoneIds;

		/// <summary>The layer's own blend weight in [0, 1]. Default 1.</summary>
		public float Weight;

		/// <summary>
		/// When <c>true</c>, every listed bone expands to its whole
		/// subtree.
		/// </summary>
		public bool IncludeDescendants;
	}
}
