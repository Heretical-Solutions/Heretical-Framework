using UnityEngine;

namespace HereticalSolutions.ObjectPools.Decorators.Unity
{
	/// <summary>Pop argument: set the GameObject's parent transform.</summary>
	public sealed class ParentTransformArgument : IPoolPopArgument
	{
		/// <summary>The new parent. Null detaches to root.</summary>
		public Transform Parent;

		/// <summary>Whether to keep world position when re-parenting.</summary>
		public bool WorldPositionStays = true;
	}

	/// <summary>Pop argument: set the GameObject's world position.</summary>
	public sealed class WorldPositionArgument : IPoolPopArgument
	{
		/// <summary>The world position.</summary>
		public Vector3 Position;
	}

	/// <summary>Pop argument: set the GameObject's world rotation.</summary>
	public sealed class WorldRotationArgument : IPoolPopArgument
	{
		/// <summary>The world rotation.</summary>
		public Quaternion Rotation;
	}

	/// <summary>Pop argument: set the GameObject's local position.</summary>
	public sealed class LocalPositionArgument : IPoolPopArgument
	{
		/// <summary>The local position.</summary>
		public Vector3 Position;
	}

	/// <summary>Pop argument: set the GameObject's local rotation.</summary>
	public sealed class LocalRotationArgument : IPoolPopArgument
	{
		/// <summary>The local rotation.</summary>
		public Quaternion Rotation;
	}
}
