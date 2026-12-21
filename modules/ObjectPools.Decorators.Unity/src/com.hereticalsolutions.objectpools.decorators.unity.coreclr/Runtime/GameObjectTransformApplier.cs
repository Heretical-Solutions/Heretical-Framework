using UnityEngine;

namespace HereticalSolutions.ObjectPools.Decorators.Unity
{
	/// <summary>
	/// Shared transform-argument application logic for the Unity decorators, so the
	/// plain and lease variants behave identically (fixes the earlier inconsistency where
	/// the plain variant always re-parented and lacked null checks).
	/// </summary>
	internal static class GameObjectTransformApplier
	{
		/// <summary>
		/// Applies pop-time transform arguments and activates the GameObject.
		/// Re-parents only when a <see cref="ParentTransformArgument"/> is present.
		/// </summary>
		public static void OnPop(
			GameObject value,
			IPoolPopArgument[] args)
		{
			if (value == null)
				return;

			if (args != null)
			{
				if (args.TryGet<ParentTransformArgument>(out var parentArg))
				{
					value.transform.SetParent(
						parentArg.Parent,
						parentArg.WorldPositionStays);
				}

				if (args.TryGet<WorldPositionArgument>(out var worldPosArg))
					value.transform.position = worldPosArg.Position;

				if (args.TryGet<WorldRotationArgument>(out var worldRotArg))
					value.transform.rotation = worldRotArg.Rotation;

				if (args.TryGet<LocalPositionArgument>(out var localPosArg))
					value.transform.localPosition = localPosArg.Position;

				if (args.TryGet<LocalRotationArgument>(out var localRotArg))
					value.transform.localRotation = localRotArg.Rotation;
			}

			value.SetActive(true);
		}

		/// <summary>
		/// Deactivates the GameObject, re-parents it to the pool parent (or detaches),
		/// and resets its local transform.
		/// </summary>
		public static void OnPush(
			GameObject value,
			Transform poolParentTransform)
		{
			if (value == null)
				return;

			value.SetActive(false);

			if (poolParentTransform != null)
				value.transform.SetParent(poolParentTransform);
			else
				value.transform.SetParent(null);

			value.transform.localPosition = Vector3.zero;

			value.transform.localRotation = Quaternion.identity;
		}
	}
}
