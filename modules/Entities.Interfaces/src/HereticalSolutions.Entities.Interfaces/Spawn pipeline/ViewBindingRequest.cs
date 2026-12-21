using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Optional transform seed applied at the TRANSFORM_SEEDING stage.
	/// System.Numerics (framework convention); the Unity boundary converts.
	/// </summary>
	public readonly struct TransformSeed
	{
		public readonly System.Numerics.Vector3 Position;

		public readonly System.Numerics.Quaternion Rotation;

		public TransformSeed(
			System.Numerics.Vector3 position,
			System.Numerics.Quaternion rotation)
		{
			Position = position;
			Rotation = rotation;
		}
	}

	/// <summary>
	/// Optional view-binding instruction for the VIEW_BINDING stage:
	/// pop a pooled prefab by key, or adopt an already-existing scene view object.
	/// </summary>
	public readonly struct ViewBindingRequest
	{
		/// <summary>Prefab/pool key. Null when adopting an existing view.</summary>
		public readonly string PoolKey;

		/// <summary>Existing scene view to adopt (adopt, don't instantiate).</summary>
		public readonly object ExistingView;

		/// <summary>Optional parent for the bound view (backend-specific object).</summary>
		public readonly object Parent;

		public ViewBindingRequest(string poolKey, object parent = null)
		{
			PoolKey = poolKey;
			ExistingView = null;
			Parent = parent;
		}

		public ViewBindingRequest(object existingView, object parent = null)
		{
			PoolKey = null;
			ExistingView = existingView;
			Parent = parent;
		}

		public bool IsAdoption => ExistingView != null;
	}
}
