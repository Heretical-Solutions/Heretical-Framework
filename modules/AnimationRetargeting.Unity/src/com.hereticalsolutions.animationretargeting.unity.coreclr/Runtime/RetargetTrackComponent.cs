using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity
{
	/// <summary>
	/// Binds an <see cref="Animator"/> + <see cref="AnimationClip"/> pair as
	/// a retargeting source track (architecture doc §9.1).
	/// </summary>
	/// <remarks>
	/// <para>
	/// This component is pure data: the runtime assembly cannot reference
	/// the editor-only samplers. The seam to the retargeting core's
	/// <c>IAnimationSampler</c> is the editor layer's
	/// <c>TrackSamplerAdapter</c>
	/// (<c>Heretical.AnimationRetargeting.Unity.Editor</c>), which wraps an
	/// <c>AnimationModeSampler</c> (default, when
	/// <see cref="UseAnimationModeSampler"/> is set) or a
	/// <c>PlayableGraphSampler</c> around <see cref="SamplingRoot"/> and
	/// <see cref="Clip"/>.
	/// </para>
	/// <para>
	/// The skeleton sampled by the adapter must have been built with its
	/// root at <see cref="SamplingRoot"/>'s transform (the
	/// <see cref="RetargetSkeletonComponent"/> convention), so the bone-id
	/// paths resolve against the same hierarchy the clip binds to.
	/// </para>
	/// </remarks>
	[AddComponentMenu("Heretical/Animation Retargeting/Retarget Track")]
	[RequireComponent(typeof(Animator))]
	public class RetargetTrackComponent : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Animator driving the sampled hierarchy. Auto-found on " +
			"the same GameObject when unassigned.")]
		private Animator _animator;

		[SerializeField]
		[Tooltip("The animation clip to sample.")]
		private AnimationClip _clip;

		[SerializeField]
		[Tooltip("Sample via AnimationMode (default; managed, " +
			"humanoid-capable, no-residual-scene guarantees). Uncheck to " +
			"sample via a PlayableGraph instead.")]
		private bool _useAnimationModeSampler = true;

		/// <summary>
		/// The animator driving the sampled hierarchy; auto-found on this
		/// GameObject when the serialized field is unassigned.
		/// </summary>
		public Animator Animator
		{
			get => _animator != null ? _animator : GetComponent<Animator>();
			set => _animator = value;
		}

		/// <summary>The animation clip to sample.</summary>
		public AnimationClip Clip
		{
			get => _clip;
			set => _clip = value;
		}

		/// <summary>
		/// <c>true</c> (default) = the adapter wraps an
		/// <c>AnimationModeSampler</c>; <c>false</c> = a
		/// <c>PlayableGraphSampler</c>.
		/// </summary>
		public bool UseAnimationModeSampler
		{
			get => _useAnimationModeSampler;
			set => _useAnimationModeSampler = value;
		}

		/// <summary>
		/// The GameObject the samplers sample the clip onto (the
		/// <see cref="Animator"/>'s GameObject; falls back to this
		/// GameObject when no animator is available).
		/// </summary>
		public GameObject SamplingRoot
		{
			get
			{
				Animator animator = Animator;

				return animator != null ? animator.gameObject : gameObject;
			}
		}

		private void Reset()
		{
			_animator = GetComponent<Animator>();
		}

		private void OnValidate()
		{
			if (_animator == null)
			{
				_animator = GetComponent<Animator>();
			}
		}
	}
}
