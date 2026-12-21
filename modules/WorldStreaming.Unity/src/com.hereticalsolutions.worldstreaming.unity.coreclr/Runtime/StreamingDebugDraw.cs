using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Gizmo drawing for the streaming core (editor only): the manifest's
	/// chunk grid overlay tinted by residency state, the broadphase
	/// candidate set, and the registered anchors' volumes and frusta.
	/// All drawing uses the current <see cref="Gizmos"/> state it sets and
	/// restores the color afterwards.
	/// </summary>
	public static class StreamingDebugDraw
	{
		private static readonly Color UnloadedColor =
			new Color(0.5f, 0.5f, 0.5f, 0.15f);

		private static readonly Color QueuedColor =
			new Color(0.2f, 0.6f, 1f, 0.45f);

		private static readonly Color LoadingColor =
			new Color(1f, 0.85f, 0.2f, 0.55f);

		private static readonly Color LoadedColor =
			new Color(0.4f, 1f, 0.5f, 0.5f);

		private static readonly Color ActivatingColor =
			new Color(0.3f, 1f, 0.8f, 0.55f);

		private static readonly Color ResidentColor =
			new Color(0.2f, 0.9f, 0.3f, 0.6f);

		private static readonly Color EvictingColor =
			new Color(1f, 0.4f, 0.2f, 0.6f);

		private static readonly Color CandidateNotDesiredColor =
			new Color(0.7f, 0.7f, 0.7f, 0.10f);

		private static readonly Color AnchorSphereColor =
			new Color(0.2f, 0.8f, 1f, 0.8f);

		private static readonly Color AnchorFrustumColor =
			new Color(1f, 0.6f, 0.1f, 0.8f);

		/// <summary>
		/// Draws the full overlay for one configured streamer: chunk grid
		/// with residency-state colors, the broadphase candidate set (when
		/// <paramref name="drawCandidates"/>), and every registered
		/// <see cref="CameraStreamingAnchor"/>'s volumes and frustum.
		/// </summary>
		public static void DrawStreamer(
			WorldStreamerBehaviour streamer,
			bool drawCandidates)
		{
			IStreamingManifest manifest = streamer.Manifest;

			if (manifest == null)
				return;

			Color previous = Gizmos.color;

			try
			{
				DrawChunkGrid(streamer, drawCandidates);

				IReadOnlyList<IStreamingAnchor> anchors = streamer.Anchors;

				for (int i = 0; i < anchors.Count; i++)
					if (anchors[i] is CameraStreamingAnchor cameraAnchor)
						DrawAnchor(cameraAnchor);
			}
			finally
			{
				Gizmos.color = previous;
			}
		}

		/// <summary>
		/// Draws the manifest's chunk grid: one wire cube per cell, tinted
		/// by the cell's current residency state (gray = unloaded, blue =
		/// queued, yellow = loading, green = resident, red = evicting).
		/// </summary>
		public static void DrawChunkGrid(
			WorldStreamerBehaviour streamer,
			bool drawCandidates)
		{
			StreamingScheduler scheduler = streamer.Scheduler;

			foreach (StreamingCellDescriptor descriptor in streamer.Manifest.All)
			{
				CellState state =
					scheduler != null
						? scheduler.GetState(descriptor.Id)
						: CellState.Unloaded;

				Gizmos.color = ColorForState(state);

				DrawBounds(descriptor.Bounds);
			}

			if (!drawCandidates)
				return;

			DesiredSetResult desired = streamer.DesiredSet;

			if (desired == null)
				return;

			List<CellInterestInfo> candidates = desired.Candidates;

			for (int i = 0; i < candidates.Count; i++)
			{
				CellInterestInfo info = candidates[i];

				Gizmos.color = info.Desired
					? ColorForState(
						scheduler != null
							? scheduler.GetState(info.Descriptor.Id)
							: CellState.Unloaded)
					: CandidateNotDesiredColor;

				// Slight inset so candidates don't z-fight the grid cubes.
				DrawBounds(info.Descriptor.Bounds, 0.98f);
			}
		}

		/// <summary>
		/// Draws one camera anchor: the near-radius sphere, the load/unload
		/// radii, and the camera frustum.
		/// </summary>
		public static void DrawAnchor(CameraStreamingAnchor anchor)
		{
			UnityEngine.Vector3 position = anchor.transform.position;

			Gizmos.color = AnchorSphereColor;

			Gizmos.DrawWireSphere(position, anchor.NearRadius);

			Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);

			Gizmos.DrawWireSphere(position, anchor.LoadRadius);

			Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.3f);

			Gizmos.DrawWireSphere(position, anchor.UnloadRadius);

			DrawCameraFrustum(anchor.CameraComponent);
		}

		/// <summary>
		/// Draws a camera's frustum as four rays and near/far rectangles
		/// (perspective), or a wire box (orthographic).
		/// </summary>
		public static void DrawCameraFrustum(Camera camera)
		{
			if (camera == null)
				return;

			Color previous = Gizmos.color;
			Gizmos.color = AnchorFrustumColor;

			if (camera.orthographic)
			{
				DrawOrthographicFrustum(camera);
			}
			else
			{
				DrawPerspectiveFrustum(camera);
			}

			Gizmos.color = previous;
		}

		private static void DrawPerspectiveFrustum(Camera camera)
		{
			float near = camera.nearClipPlane;
			float far = camera.farClipPlane;

			float nearHalfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * near;
			float nearHalfWidth = nearHalfHeight * camera.aspect;

			float farHalfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * far;
			float farHalfWidth = farHalfHeight * camera.aspect;

			Transform t = camera.transform;

			UnityEngine.Vector3 nearCenter = t.position + t.forward * near;
			UnityEngine.Vector3 farCenter = t.position + t.forward * far;

			UnityEngine.Vector3 up = t.up;
			UnityEngine.Vector3 right = t.right;

			UnityEngine.Vector3[] nearCorners = new UnityEngine.Vector3[4]
			{
				nearCenter - right * nearHalfWidth + up * nearHalfHeight,
				nearCenter + right * nearHalfWidth + up * nearHalfHeight,
				nearCenter + right * nearHalfWidth - up * nearHalfHeight,
				nearCenter - right * nearHalfWidth - up * nearHalfHeight,
			};

			UnityEngine.Vector3[] farCorners = new UnityEngine.Vector3[4]
			{
				farCenter - right * farHalfWidth + up * farHalfHeight,
				farCenter + right * farHalfWidth + up * farHalfHeight,
				farCenter + right * farHalfWidth - up * farHalfHeight,
				farCenter - right * farHalfWidth - up * farHalfHeight,
			};

			for (int i = 0; i < 4; i++)
			{
				Gizmos.DrawLine(t.position, farCorners[i]);
				Gizmos.DrawLine(nearCorners[i], nearCorners[(i + 1) % 4]);
				Gizmos.DrawLine(farCorners[i], farCorners[(i + 1) % 4]);
				Gizmos.DrawLine(nearCorners[i], farCorners[i]);
			}
		}

		private static void DrawOrthographicFrustum(Camera camera)
		{
			float halfHeight = camera.orthographicSize;
			float halfWidth = halfHeight * camera.aspect;

			float near = camera.nearClipPlane;
			float far = camera.farClipPlane;

			Transform t = camera.transform;

			UnityEngine.Vector3 center =
				t.position + t.forward * ((near + far) * 0.5f);

			Gizmos.DrawWireCube(
				center,
				new UnityEngine.Vector3(
					halfWidth * 2f,
					halfHeight * 2f,
					far - near));
		}

		/// <summary>Draws one AABB as a wire cube.</summary>
		public static void DrawBounds(in AABB3 bounds)
		{
			DrawBounds(in bounds, 1f);
		}

		private static void DrawBounds(in AABB3 bounds, float scale)
		{
			System.Numerics.Vector3 center = bounds.Center;
			System.Numerics.Vector3 size = bounds.Size;

			Gizmos.DrawWireCube(
				new UnityEngine.Vector3(center.X, center.Y, center.Z),
				new UnityEngine.Vector3(size.X, size.Y, size.Z) * scale);
		}

		private static Color ColorForState(CellState state)
		{
			switch (state)
			{
				case CellState.Queued: return QueuedColor;
				case CellState.Loading: return LoadingColor;
				case CellState.Loaded: return LoadedColor;
				case CellState.Activating: return ActivatingColor;
				case CellState.Resident: return ResidentColor;
				case CellState.Evicting: return EvictingColor;
				default: return UnloadedColor;
			}
		}
	}
}
