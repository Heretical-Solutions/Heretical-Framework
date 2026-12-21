using System;
using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.Animation.Unity.EditorTools
{
	/// <summary>
	/// Deterministic editor-time sampler for an
	/// <see cref="AnimationClip"/> on a <see cref="GameObject"/> hierarchy,
	/// built on <see cref="AnimationMode"/> (the editor preview pipeline
	/// used by the Animation window).
	/// </summary>
	/// <remarks>
	/// <b>Lifecycle:</b> constructing a sampler enters
	/// <see cref="AnimationMode"/> (via
	/// <see cref="AnimationMode.StartAnimationMode"/>); every
	/// <see cref="Sample"/> call wraps
	/// <see cref="AnimationMode.BeginSampling"/> /
	/// <see cref="AnimationMode.EndSampling"/> in try/finally;
	/// <see cref="Dispose"/> ends animation mode (idempotently), which
	/// restores every property the mode was driving. Sampling state is
	/// never leaked — this is what retargeting's
	/// <c>IAnimationSampler</c> wraps.
	///
	/// <b>Adoption:</b> if animation mode is already active when the
	/// sampler is constructed (an outer tool owns the session), the
	/// sampler does NOT end it on dispose — the owner remains
	/// responsible. Validation still runs, so a broken outer session is
	/// reported rather than silently sampled.
	///
	/// <b>Humanoid clips</b> (<see cref="AnimationClip.isHumanMotion"/>):
	/// the root must carry an <see cref="Animator"/> with a valid humanoid
	/// <see cref="Avatar"/> (<see cref="Avatar.isValid"/> and
	/// <see cref="Avatar.isHuman"/>); otherwise the constructor throws
	/// <see cref="InvalidOperationException"/> BEFORE animation mode is
	/// entered.
	/// </remarks>
	public sealed class AnimationModeSampler : IDisposable
	{
		private readonly GameObject _root;

		private readonly AnimationClip _clip;

		private readonly bool _ownsAnimationMode;

		private bool _disposed;

		/// <summary>
		/// Validates the root/clip combination and enters animation mode.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="root"/> or <paramref name="clip"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The clip is humanoid but the root does not provide a humanoid
		/// avatar.
		/// </exception>
		public AnimationModeSampler(GameObject root, AnimationClip clip)
		{
			if (root == null)
			{
				throw new ArgumentNullException(nameof(root));
			}

			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			ValidateRootForClip(root, clip);

			_root = root;
			_clip = clip;

			if (!AnimationMode.InAnimationMode())
			{
				AnimationMode.StartAnimationMode();

				_ownsAnimationMode = true;
			}
		}

		/// <summary>The hierarchy root being sampled.</summary>
		public GameObject Root
		{
			get => _root;
		}

		/// <summary>The clip being sampled.</summary>
		public AnimationClip Clip
		{
			get => _clip;
		}

		/// <summary>
		/// Validates that <paramref name="root"/> can be sampled with
		/// <paramref name="clip"/>: humanoid clips
		/// (<see cref="AnimationClip.isHumanMotion"/>) require an
		/// <see cref="Animator"/> on the root with a valid humanoid
		/// <see cref="Avatar"/>. Generic (non-humanoid) clips impose no
		/// requirements.
		/// </summary>
		/// <exception cref="InvalidOperationException">
		/// The clip is humanoid and the requirement is not met.
		/// </exception>
		public static void ValidateRootForClip(GameObject root, AnimationClip clip)
		{
			if (!clip.isHumanMotion)
			{
				return;
			}

			var animator = root.GetComponent<Animator>();

			if (animator == null)
			{
				throw new InvalidOperationException(
					$"Cannot sample humanoid clip '{clip.name}': root " +
					$"'{root.name}' has no Animator component. Humanoid " +
					$"clips require an Animator with a valid humanoid Avatar.");
			}

			Avatar avatar = animator.avatar;

			if (avatar == null || !avatar.isValid)
			{
				throw new InvalidOperationException(
					$"Cannot sample humanoid clip '{clip.name}': the Animator " +
					$"on '{root.name}' has no Avatar (or an invalid one). " +
					$"Humanoid clips require a valid humanoid Avatar.");
			}

			if (!avatar.isHuman)
			{
				throw new InvalidOperationException(
					$"Cannot sample humanoid clip '{clip.name}': the Avatar " +
					$"'{avatar.name}' on '{root.name}' is not humanoid " +
					$"(Avatar.isHuman == false).");
			}
		}

		/// <summary>
		/// Samples the clip at <paramref name="time"/> (seconds, clip-local)
		/// onto the hierarchy. Sampling state is entered and left inside
		/// try/finally, so an exception never leaks a begun sampling
		/// session.
		/// </summary>
		public void Sample(float time)
		{
			ThrowIfDisposed();

			AnimationMode.BeginSampling();

			try
			{
				AnimationMode.SampleAnimationClip(_root, _clip, time);
			}
			finally
			{
				AnimationMode.EndSampling();
			}
		}

		/// <summary>
		/// Ends animation mode when this sampler owns it. Idempotent.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;

			if (_ownsAnimationMode
				&& AnimationMode.InAnimationMode())
			{
				AnimationMode.StopAnimationMode();
			}
		}

		/// <summary>
		/// Captures the local TRS of <paramref name="root"/> and every
		/// transform below it (including inactive children). Used by
		/// <see cref="VerifyNoResidualState"/>.
		/// </summary>
		public static Dictionary<Transform, (Vector3 Position, Quaternion Rotation, Vector3 Scale)>
			CaptureLocalTRS(GameObject root)
		{
			var snapshot =
				new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();

			foreach (Transform child in
				root.GetComponentsInChildren<Transform>(true))
			{
				snapshot[child] = (
					child.localPosition,
					child.localRotation,
					child.localScale);
			}

			return snapshot;
		}

		/// <summary>
		/// Debug helper for tests: asserts that the local TRS captured by
		/// <paramref name="before"/> has been fully restored (which
		/// <see cref="AnimationMode.StopAnimationMode"/> guarantees for
		/// properties the mode drove). Returns <c>true</c> when the state
		/// matches; returns <c>false</c> and logs the mismatches
		/// otherwise. Positions/scales compare component-wise within
		/// <paramref name="tolerance"/>; rotations within
		/// <paramref name="rotationToleranceDegrees"/> (degrees, via
		/// <see cref="UnityEngine.Quaternion.Angle"/>).
		/// </summary>
		public static bool VerifyNoResidualState(
			Dictionary<Transform, (Vector3 Position, Quaternion Rotation, Vector3 Scale)> before,
			float tolerance = 1e-4f,
			float rotationToleranceDegrees = 1e-2f)
		{
			bool clean = true;

			foreach (var pair in before)
			{
				Transform target = pair.Key;

				if (target == null)
				{
					Debug.LogError(
						"[AnimationModeSampler] VerifyNoResidualState: a " +
						"captured transform was destroyed during sampling.");

					clean = false;

					continue;
				}

				var (position, rotation, scale) = pair.Value;

				float positionError =
					(target.localPosition - position).sqrMagnitude;

				float scaleError =
					(target.localScale - scale).sqrMagnitude;

				float rotationError =
					Quaternion.Angle(target.localRotation, rotation);

				if (positionError > tolerance * tolerance
					|| scaleError > tolerance * tolerance
					|| rotationError > rotationToleranceDegrees)
				{
					Debug.LogError(
						$"[AnimationModeSampler] Residual state on " +
						$"'{GetPath(target)}': pos Δ²={positionError}, " +
						$"rot Δ={rotationError}°, scale Δ²={scaleError}.");

					clean = false;
				}
			}

			return clean;
		}

		private static string GetPath(Transform transform)
		{
			string path = transform.name;

			while (transform.parent != null)
			{
				transform = transform.parent;

				path = transform.name + "/" + path;
			}

			return path;
		}

		private void ThrowIfDisposed()
		{
			if (_disposed)
			{
				throw new ObjectDisposedException(nameof(AnimationModeSampler));
			}
		}
	}
}
