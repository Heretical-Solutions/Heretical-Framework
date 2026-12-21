using System;

using UnityEditor;

using UnityEngine;

using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HereticalSolutions.Animation.Unity.EditorTools
{
	/// <summary>
	/// Deterministic editor-time sampler for an
	/// <see cref="AnimationClip"/> on a <see cref="GameObject"/> hierarchy,
	/// built on the Playables API
	/// (<see cref="AnimationClipPlayable"/> driving an
	/// <see cref="AnimationPlayableOutput"/>).
	/// </summary>
	/// <remarks>
	/// <b>Disposal contract:</b> <see cref="Dispose"/> destroys the
	/// playable graph — no graph is ever leaked. Disposal is idempotent;
	/// <see cref="IsGraphValid"/> reports the graph lifetime.
	///
	/// <b>Evaluation:</b> the graph runs in manual time-update mode with
	/// director playing disabled; sampling sets the clip playable's time
	/// and calls <see cref="PlayableGraph.Evaluate(float)"/> with a zero
	/// delta, which is the documented editor-sampling pattern (values are
	/// pushed to the bound transforms by the animation output).
	///
	/// <b>Humanoid clips</b> impose the same root/avatar requirement as
	/// <see cref="AnimationModeSampler"/>; it is validated in the
	/// constructor BEFORE the graph is created.
	/// </remarks>
	public sealed class PlayableGraphSampler : IDisposable
	{
		private readonly GameObject _root;

		private readonly AnimationClip _clip;

		private PlayableGraph _graph;

		private AnimationClipPlayable _clipPlayable;

		private bool _disposed;

		/// <summary>
		/// Creates the sampler: validates the root/clip combination, then
		/// builds a playable graph with a single clip playable feeding an
		/// animation output bound to the root's animator.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="root"/> or <paramref name="clip"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The root has no <see cref="Animator"/>, or the clip is humanoid
		/// and the root does not provide a humanoid avatar.
		/// </exception>
		public PlayableGraphSampler(GameObject root, AnimationClip clip)
		{
			if (root == null)
			{
				throw new ArgumentNullException(nameof(root));
			}

			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			// Shared humanoid validation with AnimationModeSampler.
			AnimationModeSampler.ValidateRootForClip(root, clip);

			var animator = root.GetComponent<Animator>();

			if (animator == null)
			{
				throw new InvalidOperationException(
					$"Cannot sample clip '{clip.name}' via Playables: root " +
					$"'{root.name}' has no Animator component. An " +
					$"AnimationPlayableOutput requires a target Animator.");
			}

			_root = root;
			_clip = clip;

			_graph = PlayableGraph.Create($"{root.name}_AnimationSampling");

			_graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

			_clipPlayable = AnimationClipPlayable.Create(_graph, clip);

			var output = AnimationPlayableOutput.Create(
				_graph,
				"AnimationSampling",
				animator);

			output.SetSourcePlayable(_clipPlayable);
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
		/// <c>true</c> while the internal playable graph is alive;
		/// <c>false</c> after <see cref="Dispose"/>.
		/// </summary>
		public bool IsGraphValid
		{
			get => _graph.IsValid();
		}

		/// <summary>
		/// Samples the clip at <paramref name="time"/> (seconds,
		/// clip-local) onto the hierarchy: sets the clip playable's time
		/// and evaluates the graph with a zero delta.
		/// </summary>
		public void Sample(float time)
		{
			ThrowIfDisposed();

			_clipPlayable.SetTime(time);

			_graph.Evaluate(0f);
		}

		/// <summary>
		/// Destroys the playable graph. Idempotent.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;

			if (_graph.IsValid())
			{
				_graph.Destroy();
			}
		}

		private void ThrowIfDisposed()
		{
			if (_disposed)
			{
				throw new ObjectDisposedException(nameof(PlayableGraphSampler));
			}
		}
	}
}
