using UnityEngine;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Stamps a navmesh area id onto this object (and optionally its children)
	/// for scene collection. Objects without a source default to
	/// <see cref="NavmeshAreas.Walkable"/>.
	/// </summary>
	public class NavmeshAreaSource : MonoBehaviour
	{
		[Tooltip("Area id for polygons generated from this object. 1 = walkable (default), 0 = not walkable, 2..16 = custom (water, road, lava...).")]
		[Range(0, 16)]
		[SerializeField]
		private int _area = NavmeshAreas.Walkable;

		[Tooltip("When true, children of this object inherit the area unless they carry their own NavmeshAreaSource.")]
		[SerializeField]
		private bool _includeChildren = true;

		public int Area => _area;

		public bool IncludeChildren => _includeChildren;
	}
}
