using UnityEngine;

namespace HereticalSolutions.Pathfinding.Navmesh.Unity
{
	/// <summary>
	/// Agent locomotion parameters — consumed by movement components only.
	/// Deliberately separate from query settings: these describe how the agent
	/// MOVES along a path, not how the path is found. (the legacy pathfinder carried these where they
	/// were dead weight.)
	/// </summary>
	[System.Serializable]
	public class AgentLocomotion
	{
		[Tooltip("Movement speed in units/second.")]
		[Min(0f)]
		public float Speed = 3.5f;

		[Tooltip("Acceleration in units/second².")]
		[Min(0f)]
		public float Acceleration = 8f;

		[Tooltip("Turn speed in degrees/second.")]
		[Min(0f)]
		public float AngularSpeed = 360f;

		[Tooltip("Distance from the final corner at which the agent stops.")]
		[Min(0f)]
		public float StoppingDistance = 0.1f;
	}
}
