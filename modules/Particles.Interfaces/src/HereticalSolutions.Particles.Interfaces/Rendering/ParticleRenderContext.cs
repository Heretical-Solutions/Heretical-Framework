using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Per-render camera + emitter input supplied by the host. The core uses the camera
	/// for depth sorting and billboard orientation, and the emitter transform for
	/// local-space simulation (emitter-relative particles are transformed to world space
	/// at expand time). View-projection math stays driver-side. Read-only value type.
	/// </summary>
	public readonly struct ParticleRenderContext
	{
		/// <summary>Camera world position.</summary>
		public readonly Vector3 CameraPosition;

		/// <summary>Camera forward direction (normalized).</summary>
		public readonly Vector3 CameraForward;

		/// <summary>Camera up direction (normalized).</summary>
		public readonly Vector3 CameraUp;

		/// <summary>
		/// Emitter localToWorld matrix. Applied to particle positions when the system
		/// simulates in local space; identity for world-space systems.
		/// </summary>
		public readonly Matrix4x4 EmitterLocalToWorld;

		public ParticleRenderContext(Vector3 cameraPosition, Vector3 cameraForward, Vector3 cameraUp)
		{
			CameraPosition = cameraPosition;
			CameraForward = cameraForward;
			CameraUp = cameraUp;
			EmitterLocalToWorld = Matrix4x4.Identity;
		}

		public ParticleRenderContext(Vector3 cameraPosition, Vector3 cameraForward, Vector3 cameraUp, Matrix4x4 emitterLocalToWorld)
		{
			CameraPosition = cameraPosition;
			CameraForward = cameraForward;
			CameraUp = cameraUp;
			EmitterLocalToWorld = emitterLocalToWorld;
		}
	}
}
