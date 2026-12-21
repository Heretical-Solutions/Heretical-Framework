using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Layers
{
	/// <summary>
	/// An ordered collection of named <see cref="BoneLayer"/>s:
	/// the unit hosts author, validate, and persist.
	/// </summary>
	/// <remarks>
	/// Layer names are expected unique within a set; lookup
	/// (<see cref="Find"/>) resolves duplicates in favor of the FIRST
	/// matching layer, and <see cref="Validate"/> reports them as issues.
	/// </remarks>
	public sealed class BoneLayerSet
	{
		/// <summary>The layers of this set, in authoring order.</summary>
		public BoneLayer[] Layers;

		/// <summary>
		/// Returns the first layer named <paramref name="name"/>, or
		/// <c>null</c> when no layer matches (or
		/// <paramref name="name"/> is <c>null</c>).
		/// </summary>
		public BoneLayer Find(string name)
		{
			if (name == null || Layers == null)
			{
				return null;
			}

			for (int i = 0; i < Layers.Length; i++)
			{
				BoneLayer layer = Layers[i];

				if (layer != null && layer.Name == name)
				{
					return layer;
				}
			}

			return null;
		}

		/// <summary>
		/// Validates every layer against <paramref name="skeleton"/>:
		/// collects an issue per unknown bone id referenced by a layer and
		/// per duplicate layer name (plus structural problems like
		/// <c>null</c> layers or missing names).
		/// </summary>
		/// <returns>
		/// <c>true</c> when no issues were found;
		/// <paramref name="issues"/> is then an empty array.
		/// </returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> is <c>null</c>.
		/// </exception>
		public bool Validate(SkeletonModel skeleton, out string[] issues)
		{
			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			var collected = new List<string>();

			var seenNames = new HashSet<string>();

			// Reused across layers per the BoneLayer.ResolveIndices cached
			// pattern (appended to, cleared before each layer).
			var unknownIds = new List<string>();

			if (Layers != null)
			{
				for (int i = 0; i < Layers.Length; i++)
				{
					BoneLayer layer = Layers[i];

					if (layer == null)
					{
						collected.Add($"Layer at index {i} is null.");

						continue;
					}

					string label = string.IsNullOrEmpty(layer.Name)
						? "#" + i
						: layer.Name;

					if (string.IsNullOrEmpty(layer.Name))
					{
						collected.Add($"Layer at index {i} has no name.");
					}
					else if (!seenNames.Add(layer.Name))
					{
						collected.Add(
							$"Duplicate layer name '{layer.Name}'.");
					}

					unknownIds.Clear();

					layer.ResolveIndices(skeleton, unknownIds);

					for (int u = 0; u < unknownIds.Count; u++)
					{
						collected.Add(
							$"Layer '{label}' references unknown bone id " +
							$"'{unknownIds[u]}'.");
					}
				}
			}

			issues = collected.ToArray();

			return collected.Count == 0;
		}
	}
}
