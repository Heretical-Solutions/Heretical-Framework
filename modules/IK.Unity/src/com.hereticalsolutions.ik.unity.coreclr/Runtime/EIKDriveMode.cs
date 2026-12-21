using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// How a solver component is driven each frame.
	/// </summary>
	public enum EIKDriveMode
	{
		/// <summary>
		/// The user calls <see cref="AIKSolverComponent.SolveNow"/> manually.
		/// </summary>
		Manual,

		/// <summary>
		/// Solved in <see cref="MonoBehaviour.LateUpdate"/>.
		/// </summary>
		LateUpdate,

		/// <summary>
		/// Solved from
		/// <see cref="HereticalSolutions.Synchronization.ISynchronizable.Synchronize"/>.
		/// </summary>
		Synchronizable
	}

	/// <summary>
	/// How the joint transforms of a chain are arranged in the hierarchy.
	/// </summary>
	public enum EIKRigStyle
	{
		/// <summary>
		/// Detect the style from the hierarchy: a joint whose parent is the
		/// previous joint means nested, otherwise siblings.
		/// </summary>
		Auto,

		/// <summary>
		/// Each joint is a child of the previous joint (typical skeleton).
		/// Rotations are written back as local rotations.
		/// </summary>
		Nested,

		/// <summary>
		/// All joints share a common parent and are spaced by world position
		/// (the Tentacles playground style). Positions are written back from
		/// FK world positions; rotations are written back as the chain's
		/// per-joint local rotations (which equal world rotations relative to
		/// the shared parent frame).
		/// </summary>
		Siblings
	}
}
