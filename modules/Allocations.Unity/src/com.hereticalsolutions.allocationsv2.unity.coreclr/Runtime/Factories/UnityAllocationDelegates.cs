using UnityEngine;

namespace HereticalSolutions.Allocations.Unity
{
	/// <summary>
	/// A library of Unity-specific allocation delegate adapters, intended for
	/// method-group conversion.
	/// </summary>
	public static class UnityAllocationDelegates
	{
		/// <summary>
		/// Allocates by instantiating a prefab without a parent.
		/// </summary>
		public static GameObject InstantiatePrefabAllocationDelegate(
			GameObject prefab)
		{
			return Object.Instantiate(prefab) as GameObject;
		}

		/// <summary>
		/// Allocates by instantiating a prefab under the supplied parent.
		/// </summary>
		public static GameObject InstantiatePrefabAllocationDelegate(
			GameObject prefab,
			Transform parent)
		{
			return Object.Instantiate(
				prefab,
				parent) as GameObject;
		}

		/// <summary>
		/// Allocates by instantiating a component's prefab without a parent,
		/// returning the instantiated component directly (the dominant pool use
		/// case — no follow-up <c>GetComponent</c> needed).
		/// </summary>
		public static T InstantiateComponentAllocationDelegate<T>(
			T prefabComponent)
			where T : Component
		{
			return Object.Instantiate(
				prefabComponent);
		}

		/// <summary>
		/// Allocates by instantiating a component's prefab under the supplied
		/// parent, returning the instantiated component directly.
		/// </summary>
		public static T InstantiateComponentAllocationDelegate<T>(
			T prefabComponent,
			Transform parent)
			where T : Component
		{
			return Object.Instantiate(
				prefabComponent,
				parent);
		}
	}
}
