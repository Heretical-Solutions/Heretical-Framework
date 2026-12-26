using UnityEngine;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Drives the monorail car along the layout's closed loop (waypoints +
	/// per-station dwell from <see cref="MonorailLevelPlan"/>) and keeps the
	/// follow camera at a cinematic offset behind/above the car, looking
	/// slightly ahead of it. The camera carries the
	/// <see cref="HereticalSolutions.WorldStreaming.Unity.CameraStreamingAnchor"/>,
	/// so the ride IS the streaming stress test.
	/// </summary>
	/// <remarks>
	/// Motion is pure waypoint interpolation at constant speed (the loop's
	/// arcs are emitted as waypoints, so no curve math is needed). Layout
	/// coordinates are used verbatim (see the handedness note on
	/// <see cref="MonorailPlacedInstanceAdapter"/>).
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/Samples/Monorail Loop Driver")]
	public sealed class MonorailLoopDriver : MonoBehaviour
	{
		[Header("Rig")]

		[SerializeField]
		[Tooltip("The transform the car mesh hangs under (moved along the loop).")]
		private Transform carRoot;

		[SerializeField]
		[Tooltip("The follow camera (carries the streaming anchor).")]
		private Camera followCamera;

		[Header("Motion")]

		[SerializeField]
		[Tooltip("Car speed along the loop, meters per second.")]
		private float speedMetersPerSecond = MonorailLevelLayout.CarSpeedMps;

		[Header("Cinematic camera")]

		[SerializeField]
		[Tooltip("Distance the camera trails behind the car, meters.")]
		private float cameraBack = 26f;

		[SerializeField]
		[Tooltip("Camera height above the beam, meters.")]
		private float cameraUp = 14f;

		[SerializeField]
		[Tooltip("Look-at point ahead of the car, meters.")]
		private float lookAhead = 14f;

		private Vector3[] waypoints;

		private float[] cumulative;

		private MonorailStation[] stations;

		private float totalLength;

		private float distance;

		private float dwellRemaining;

		private int nextStation;

		/// <summary>Total loop length in meters (0 until configured).</summary>
		public float TotalLength
		{
			get { return totalLength; }
		}

		/// <summary>Distance travelled along the loop, meters.</summary>
		public float Distance
		{
			get { return distance; }
		}

		/// <summary>Configurable car speed (m/s).</summary>
		public float SpeedMetersPerSecond
		{
			get { return speedMetersPerSecond; }
			set { speedMetersPerSecond = value; }
		}

		/// <summary>The transform the car hangs under.</summary>
		public Transform CarRoot
		{
			get { return carRoot; }
			set { carRoot = value; }
		}

		/// <summary>The follow camera.</summary>
		public Camera FollowCamera
		{
			get { return followCamera; }
			set { followCamera = value; }
		}

		/// <summary>
		/// Wires the loop from the assembled level plan and teleports the
		/// rig to the first waypoint.
		/// </summary>
		public void Configure(MonorailLevelPlan plan)
		{
			if (plan == null || plan.LoopWaypoints == null || plan.LoopWaypoints.Length < 2)
			{
				Debug.LogError("[MonorailLoopDriver] Plan has no usable loop waypoints.");

				enabled = false;

				return;
			}

			System.Numerics.Vector3[] layoutWaypoints = plan.LoopWaypoints;

			waypoints = new Vector3[layoutWaypoints.Length];

			// Handedness: layout coordinates are used verbatim (the layout
			// pre-negated Z; the mesh materializer negates again — the two
			// conversions cancel).
			for (int i = 0; i < layoutWaypoints.Length; i++)
			{
				waypoints[i] = new Vector3(
					layoutWaypoints[i].X,
					layoutWaypoints[i].Y,
					layoutWaypoints[i].Z);
			}

			stations = plan.Stations ?? new MonorailStation[0];

			cumulative = new float[waypoints.Length];

			totalLength = 0f;

			for (int i = 1; i < waypoints.Length; i++)
			{
				totalLength += Vector3.Distance(waypoints[i - 1], waypoints[i]);

				cumulative[i] = totalLength;
			}

			// Closing segment (last → first).
			totalLength += Vector3.Distance(waypoints[waypoints.Length - 1], waypoints[0]);

			// Stations sorted by anchor distance for the dwell scanner.
			System.Array.Sort(
				stations,
				(a, b) => AnchorDistance(a.WaypointIndex).CompareTo(AnchorDistance(b.WaypointIndex)));

			nextStation = 0;

			// Skip a station anchored exactly at the start point — the car
			// departs immediately rather than dwelling before the first pass.
			while (nextStation < stations.Length
				&& AnchorDistance(stations[nextStation].WaypointIndex) <= 0f)
			{
				nextStation++;
			}

			distance = 0f;

			dwellRemaining = 0f;

			ApplyPose();
		}

		private void Update()
		{
			if (waypoints == null || waypoints.Length < 2 || totalLength <= 0f)
				return;

			float dt = Time.deltaTime;

			if (dwellRemaining > 0f)
			{
				dwellRemaining -= dt;

				UpdateCamera();

				return;
			}

			float advance = speedMetersPerSecond * dt;

			float previous = distance;

			distance = (distance + advance) % totalLength;

			// Station crossing scan (loop wrap-safe: stations are sorted by
			// anchor distance; a wrap replays the scan from zero).
			while (nextStation < stations.Length)
			{
				float anchor = AnchorDistance(stations[nextStation].WaypointIndex);

				bool crossed = previous <= distance
					? (anchor > previous && anchor <= distance)
					: (anchor > previous || anchor <= distance);

				if (!crossed)
					break;

				dwellRemaining += stations[nextStation].DwellSeconds;

				nextStation++;
			}

			if (nextStation >= stations.Length && previous > distance)
				nextStation = 0;

			ApplyPose();

			UpdateCamera();
		}

		private float AnchorDistance(int waypointIndex)
		{
			if (waypointIndex <= 0)
				return 0f;

			if (waypointIndex >= waypoints.Length)
				return totalLength;

			return cumulative[waypointIndex];
		}

		private void ApplyPose()
		{
			if (carRoot == null)
				return;

			Vector3 position;

			Vector3 tangent;

			Evaluate(distance, out position, out tangent);

			carRoot.position = position;

			if (tangent.sqrMagnitude > 1e-6f)
				carRoot.rotation = Quaternion.LookRotation(tangent, Vector3.up);
		}

		private void UpdateCamera()
		{
			if (followCamera == null || carRoot == null)
				return;

			Vector3 forward = carRoot.forward;

			Vector3 position = carRoot.position;

			followCamera.transform.position =
				position - forward * cameraBack + Vector3.up * cameraUp;

			followCamera.transform.LookAt(position + forward * lookAhead);
		}

		/// <summary>Loop position/tangent at arc distance (wraps).</summary>
		private void Evaluate(float at, out Vector3 position, out Vector3 tangent)
		{
			float wrapped = at % totalLength;

			if (wrapped < 0f)
				wrapped += totalLength;

			for (int i = 1; i < waypoints.Length; i++)
			{
				if (wrapped <= cumulative[i])
				{
					float segmentStart = cumulative[i - 1];

					float segmentLength = cumulative[i] - segmentStart;

					float t = segmentLength > 1e-6f
						? (wrapped - segmentStart) / segmentLength
						: 0f;

					position = Vector3.LerpUnclamped(waypoints[i - 1], waypoints[i], t);

					tangent = (waypoints[i] - waypoints[i - 1]).normalized;

					return;
				}
			}

			// Closing segment.
			float lastStart = cumulative[waypoints.Length - 1];

			float lastLength = totalLength - lastStart;

			float tail = lastLength > 1e-6f ? (wrapped - lastStart) / lastLength : 0f;

			position = Vector3.LerpUnclamped(waypoints[waypoints.Length - 1], waypoints[0], tail);

			tangent = (waypoints[0] - waypoints[waypoints.Length - 1]).normalized;
		}
	}
}
