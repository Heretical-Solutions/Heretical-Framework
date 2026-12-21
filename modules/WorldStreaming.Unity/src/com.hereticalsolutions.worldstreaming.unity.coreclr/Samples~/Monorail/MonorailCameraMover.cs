using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity.Samples
{
	/// <summary>
	/// Simple circular camera mover for the Monorail sample (spec §3
	/// sample driver): orbits the generated placeholder world at a fixed
	/// height, looking at a lead point ahead on the orbit so the frustum
	/// interest volume sweeps the grid.
	/// </summary>
	public sealed class MonorailCameraMover : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Orbit center (world space).")]
		private Vector3 center = Vector3.zero;

		[SerializeField]
		[Tooltip("Orbit radius (meters).")]
		[Min(1f)]
		private float orbitRadius = 200f;

		[SerializeField]
		[Tooltip("Orbit height (meters).")]
		[Min(0f)]
		private float height = 35f;

		[SerializeField]
		[Tooltip("Angular speed (degrees per second).")]
		private float angularSpeedDegPerSec = 14f;

		[SerializeField]
		[Tooltip("How far ahead on the orbit the camera looks (fraction of the radius).")]
		[Range(0f, 1f)]
		private float lookAheadFraction = 0.35f;

		private float angleDeg;

		private void OnEnable()
		{
			angleDeg = 0f;
			ApplyTransform();
		}

		private void Update()
		{
			angleDeg += angularSpeedDegPerSec * Time.deltaTime;

			ApplyTransform();
		}

		private void ApplyTransform()
		{
			float radians = angleDeg * Mathf.Deg2Rad;

			Vector3 position = center + new Vector3(
				Mathf.Cos(radians) * orbitRadius,
				height,
				Mathf.Sin(radians) * orbitRadius);

			float leadRadians = radians + lookAheadFraction;

			Vector3 lookTarget = center + new Vector3(
				Mathf.Cos(leadRadians) * orbitRadius,
				height * 0.5f,
				Mathf.Sin(leadRadians) * orbitRadius);

			transform.SetPositionAndRotation(
				position,
				Quaternion.LookRotation(lookTarget - position, Vector3.up));
		}
	}
}
