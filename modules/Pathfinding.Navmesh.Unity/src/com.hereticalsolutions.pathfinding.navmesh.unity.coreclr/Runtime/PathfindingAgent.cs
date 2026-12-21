using System.Threading;

using UnityEngine;

using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Navmesh.Unity;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Pathfinding.Navmesh.Unity
{
	/// <summary>
	/// Scene-facing pathfinding agent: requests paths on a
	/// <see cref="NavmeshSurface"/> and follows them with simple tick-based
	/// locomotion. Gizmo-draws the path; off-mesh legs (off-surface endpoints,
	/// link traversals) render in a distinct color.
	/// </summary>
	public class PathfindingAgent : MonoBehaviour
	{
		[Header("Navmesh")]
		[Tooltip("The navmesh surface this agent queries.")]
		[SerializeField]
		private NavmeshSurface _surface;

		[Header("Locomotion")]
		[SerializeField]
		private AgentLocomotion _locomotion = new AgentLocomotion();

		[Header("Query")]
		[SerializeField]
		private int _areaMask = 0xFFFF;

		[Header("Debug")]
		[SerializeField]
		private bool _drawPath = true;

		[SerializeField]
		private Color _pathColor = Color.green;

		[SerializeField]
		private Color _offMeshColor = Color.yellow;

		[SerializeField]
		private float _cornerRadius = 0.08f;

		private ILogger _logger;

		private NavmeshPathProvider _provider;

		private IPathResult _currentPath;

		private int _cornerIndex;

		private CancellationTokenSource _requestCancellation;

		private ILogger Logger
		{
			get
			{
				if (_logger == null)
					_logger = LoggerFactoryUnity.BuildDefaultUnityLogger<PathfindingAgent>();
				return _logger;
			}
		}

		/// <summary>The most recent path result, or null when none was requested.</summary>
		public IPathResult CurrentPath => _currentPath;

		/// <summary>True while a path request is in flight.</summary>
		public bool IsRequesting { get; private set; }

		private void Awake()
		{
			if (_surface != null)
				_provider = new NavmeshPathProvider(_surface, Logger);
		}

		private void OnDestroy()
		{
			_requestCancellation?.Cancel();
			_requestCancellation?.Dispose();
			_provider?.Dispose();
		}

		/// <summary>
		/// Binds a surface at runtime (recreates the provider).
		/// </summary>
		public void SetSurface(NavmeshSurface surface)
		{
			_surface = surface;
			_provider?.Dispose();
			_provider = surface != null ? new NavmeshPathProvider(surface, Logger) : null;
			_currentPath = null;
			_cornerIndex = 0;
		}

		/// <summary>
		/// Requests a path to a world-space destination. Synchronous; for large
		/// navmeshes prefer <see cref="SetDestinationAsync"/>.
		/// </summary>
		public IPathResult SetDestination(Vector3 worldDestination)
		{
			if (_provider == null)
			{
				Logger.LogWarning($"'{name}': no NavmeshSurface bound.");
				_currentPath = PathResult.Empty(PathStatus.NotReady);
				return _currentPath;
			}

			var settings = new PathfindingQuerySettings { AreaMask = _areaMask };

			_currentPath = _provider.FindPath(transform.position, worldDestination, settings);
			_cornerIndex = 0;

			return _currentPath;
		}

		/// <summary>
		/// Async destination request. Concurrent calls supersede each other:
		/// only the latest request updates the path.
		/// </summary>
		public async void SetDestinationAsync(Vector3 worldDestination)
		{
			if (_provider == null)
			{
				Logger.LogWarning($"'{name}': no NavmeshSurface bound.");
				_currentPath = PathResult.Empty(PathStatus.NotReady);
				return;
			}

			_requestCancellation?.Cancel();
			_requestCancellation?.Dispose();
			_requestCancellation = new CancellationTokenSource();

			var token = _requestCancellation.Token;

			IsRequesting = true;

			try
			{
				var settings = new PathfindingQuerySettings { AreaMask = _areaMask };

				var result = await _provider.FindPathAsync(transform.position, worldDestination, settings, token);

				if (token.IsCancellationRequested)
					return;

				_currentPath = result;
				_cornerIndex = 0;
			}
			catch (System.OperationCanceledException)
			{
				// Superseded by a newer request — expected.
			}
			finally
			{
				IsRequesting = false;
			}
		}

		/// <summary>Clears the current path, stopping movement.</summary>
		public void Stop()
		{
			_requestCancellation?.Cancel();
			_currentPath = null;
			_cornerIndex = 0;
		}

		private void Update()
		{
			FollowPath(Time.deltaTime);
		}

		/// <summary>
		/// Simple tick-based follow: accelerate towards the current corner, turn
		/// at AngularSpeed, advance within StoppingDistance. Off-mesh legs are
		/// traversed in a straight line (jump/link behavior is game-side).
		/// </summary>
		private void FollowPath(float deltaTime)
		{
			if (_currentPath == null || _currentPath.Corners.Count == 0)
				return;

			var locomotion = _locomotion;
			var corners = _currentPath.Corners;

			while (_cornerIndex < corners.Count)
			{
				var target = corners[_cornerIndex].Position;
				var targetWorld = new Vector3(target.X, target.Y, target.Z);

				var toCorner = targetWorld - transform.position;
				float distance = toCorner.magnitude;

				float threshold = _cornerIndex == corners.Count - 1
					? locomotion.StoppingDistance
					: Mathf.Max(0.05f, locomotion.StoppingDistance);

				if (distance > threshold)
					break;

				_cornerIndex++;
			}

			if (_cornerIndex >= corners.Count)
				return; // arrived

			var corner = corners[_cornerIndex].Position;
			var cornerWorld = new Vector3(corner.X, corner.Y, corner.Z);
			var direction = cornerWorld - transform.position;

			if (direction.sqrMagnitude < 1e-8f)
				return;

			// Turn towards the corner.
			var targetRotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z).normalized);
			transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, locomotion.AngularSpeed * deltaTime);

			// Move.
			float step = locomotion.Speed * deltaTime;
			transform.position = Vector3.MoveTowards(transform.position, cornerWorld, step);
		}

		private void OnDrawGizmos()
		{
			if (!_drawPath || _currentPath == null || _currentPath.Corners.Count < 2)
				return;

			var corners = _currentPath.Corners;

			for (int i = 1; i < corners.Count; i++)
			{
				var a = corners[i - 1];
				var b = corners[i];

				bool offMesh = !a.OnNavmesh || !b.OnNavmesh;

				Gizmos.color = offMesh ? _offMeshColor : _pathColor;
				Gizmos.DrawLine(
					new Vector3(a.Position.X, a.Position.Y, a.Position.Z),
					new Vector3(b.Position.X, b.Position.Y, b.Position.Z));

				Gizmos.DrawSphere(
					new Vector3(b.Position.X, b.Position.Y, b.Position.Z),
					_cornerRadius);
			}
		}
	}
}
