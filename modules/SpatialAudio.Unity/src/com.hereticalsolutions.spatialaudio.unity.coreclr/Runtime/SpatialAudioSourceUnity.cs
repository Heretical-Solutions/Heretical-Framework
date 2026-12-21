using HereticalSolutions.Audio;
using HereticalSolutions.SpatialAudio;
using UnityEngine;

namespace HereticalSolutions.SpatialAudio.Unity
{
	/// <summary>
	/// Binds a Transform to a spatial source. Resolves the buffer from an AudioClip
	/// (converted to interleaved PCM) or a file path, creates the source on enable,
	/// syncs position and velocity each frame, and stops and destroys the source on
	/// disable.
	///
	/// The bootstrap's engine tick pushes positions and velocities into live spatial
	/// voices and reclaims finished ones, so this component only sets the source's
	/// Position/Velocity properties per frame and never calls the driver directly.
	///
	/// Buffers are ref-counted and name-keyed in the engine cache. By default this
	/// component does not release its buffer on destroy (shared buffers under one name
	/// are the cache's point); call the engine's ReleaseBuffer when done, or enable
	/// releaseBufferOnDestroy for per-component ownership semantics.
	///
	/// The bootstrap must be initialized before this component is enabled; wire the
	/// explicit reference and, if script order matters, set the Script Execution Order.
	/// </summary>
	public class SpatialAudioSourceUnity : MonoBehaviour
	{
		[Header("Bootstrap")]

		[SerializeField]
		private SpatialAudioUnityBootstrap bootstrap = null;

		[Header("Buffer")]

		[SerializeField]
		private AudioClip clip = null;

		[SerializeField]
		private string bufferFilePath = string.Empty;

		[SerializeField]
		private string bufferName = string.Empty;

		[Header("Spatialization")]

		[SerializeField]
		private bool spatialized = true;

		[SerializeField]
		private float minDistance = 1.0f;

		[SerializeField]
		private float maxDistance = 1000.0f;

		[SerializeField]
		private DistanceModel distanceModel = DistanceModel.Inverse;

		[SerializeField]
		private float rolloffFactor = 1.0f;

		[SerializeField]
		private float dopplerFactor = 1.0f;

		[SerializeField]
		private float coneInnerAngle = 0.0f;

		[SerializeField]
		private float coneOuterAngle = 360.0f;

		[SerializeField]
		private float coneOuterVolume = 1.0f;

		[Header("Playback")]

		[SerializeField]
		private float volume = 1.0f;

		[SerializeField]
		private float pitch = 1.0f;

		[SerializeField]
		private bool loop = false;

		[SerializeField]
		private bool playOnAwake = false;

		[Header("Velocity")]

		[SerializeField]
		private bool useRigidbodyVelocity = false;

		[SerializeField]
		private bool releaseBufferOnDestroy = false;

		private SpatialAudioSource source;

		private Rigidbody rigidBody;

		private Vector3 previousPosition;

		private string activeBufferName;

		/// <summary>
		/// The bound spatial source, or null before enable / after disable.
		/// </summary>
		public SpatialAudioSource Source => source;

		private void OnEnable()
		{
			if (bootstrap == null || bootstrap.Engine == null)
			{
				Debug.LogError(
					"SpatialAudioSourceUnity: an initialized SpatialAudioUnityBootstrap reference is required.",
					this);
				return;
			}

			if (rigidBody == null)
				rigidBody = GetComponent<Rigidbody>();

			IBuffer buffer = ResolveBuffer();
			if (buffer == null)
				return;

			source = bootstrap.Engine.CreateSource(buffer, activeBufferName);
			ApplySettings(source);

			source.Position = transform.position.ToNumerics();
			source.Forward = transform.forward.ToNumerics();
			previousPosition = transform.position;

			if (playOnAwake)
				source.Play();
		}

		private void Update()
		{
			if (source == null)
				return;

			source.Position = transform.position.ToNumerics();
			source.Velocity = ResolveVelocity();

			previousPosition = transform.position;
		}

		private void OnDisable()
		{
			if (source == null)
				return;

			source.StopAll();
			bootstrap?.Engine?.DestroySource(source);
			source = null;

			if (releaseBufferOnDestroy && !string.IsNullOrEmpty(activeBufferName))
			{
				bootstrap?.Engine?.ReleaseBuffer(activeBufferName);
				activeBufferName = null;
			}
		}

		private IBuffer ResolveBuffer()
		{
			var engine = bootstrap.Engine;

			if (clip != null)
			{
				activeBufferName = string.IsNullOrEmpty(bufferName) ? clip.name : bufferName;
				byte[] pcm = AudioClipPcmConverter.ToInterleavedPcm(clip, out BufferFormat format);
				return engine.CreateBuffer(pcm, format, activeBufferName);
			}

			if (!string.IsNullOrEmpty(bufferFilePath))
			{
				activeBufferName = string.IsNullOrEmpty(bufferName) ? bufferFilePath : bufferName;
				return engine.LoadBuffer(bufferFilePath, string.IsNullOrEmpty(bufferName) ? null : bufferName);
			}

			Debug.LogError(
				"SpatialAudioSourceUnity: assign either an AudioClip or a buffer file path.",
				this);
			return null;
		}

		private void ApplySettings(SpatialAudioSource source)
		{
			source.Spatial = new SpatialSettings
			{
				MinDistance = minDistance,
				MaxDistance = maxDistance,
				DistanceModel = distanceModel,
				RolloffFactor = rolloffFactor,
				DopplerFactor = dopplerFactor,
				Is2D = !spatialized,
				ConeInnerAngle = coneInnerAngle,
				ConeOuterAngle = coneOuterAngle,
				ConeOuterVolume = coneOuterVolume,
			};

			source.Volume = volume;
			source.Pitch = pitch;
			source.DefaultPlaybackMode = loop ? PlaybackMode.Loop : PlaybackMode.OneShot;
		}

		private System.Numerics.Vector3 ResolveVelocity()
		{
			if (useRigidbodyVelocity && rigidBody != null)
				return rigidBody.linearVelocity.ToNumerics();

			Vector3 delta = transform.position - previousPosition;
			float deltaTime = Time.deltaTime;

			if (deltaTime <= 0f)
				return System.Numerics.Vector3.Zero;

			return delta.ToNumerics() / deltaTime;
		}
	}
}