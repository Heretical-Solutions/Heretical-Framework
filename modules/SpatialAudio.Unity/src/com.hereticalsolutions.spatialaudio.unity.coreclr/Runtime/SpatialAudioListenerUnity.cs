using HereticalSolutions.SpatialAudio;
using UnityEngine;

namespace HereticalSolutions.SpatialAudio.Unity
{
	/// <summary>
	/// Binds a Transform to a spatial listener. Creates the listener on enable, syncs
	/// the pose properties each frame, and destroys the listener on disable.
	///
	/// The bootstrap's engine tick pushes the primary listener pose into the driver, so
	/// this component only sets the listener's Position/Forward/Up/Velocity properties
	/// per frame and never calls SetPose/Apply per frame (that would add a redundant
	/// driver push on top of the engine tick). The initial pose is pushed once via
	/// SetPose on enable.
	///
	/// Non-primary listeners are a niche case: the engine tick syncs only the primary
	/// listener, so a non-primary listener component needs its own Apply() calls.
	///
	/// The bootstrap must be initialized before this component is enabled; wire the
	/// explicit reference and, if script order matters, set the Script Execution Order.
	/// </summary>
	public class SpatialAudioListenerUnity : MonoBehaviour
	{
		[Header("Listener Settings")]

		[SerializeField]
		private SpatialAudioUnityBootstrap bootstrap = null;

		[SerializeField]
		private bool makePrimary = true;

		[SerializeField]
		private bool useRigidbodyVelocity = false;

		private SpatialAudioListener listener;

		private Rigidbody rigidBody;

		/// <summary>
		/// The bound spatial listener, or null before enable / after disable.
		/// </summary>
		public SpatialAudioListener Listener => listener;

		private void OnEnable()
		{
			if (bootstrap == null || bootstrap.Engine == null)
			{
				Debug.LogError(
					"SpatialAudioListenerUnity: an initialized SpatialAudioUnityBootstrap reference is required.",
					this);
				return;
			}

			if (rigidBody == null)
				rigidBody = GetComponent<Rigidbody>();

			listener = bootstrap.Engine.CreateListener(gameObject.name);

			if (makePrimary)
				bootstrap.Engine.SetPrimaryListener(listener);

			PushInitialPose();
		}

		private void Update()
		{
			if (listener == null)
				return;

			listener.Position = transform.position.ToNumerics();
			listener.Forward = transform.forward.ToNumerics();
			listener.Up = transform.up.ToNumerics();
			listener.Velocity = ResolveVelocity();
		}

		private void OnDisable()
		{
			if (listener == null)
				return;

			bootstrap?.Engine?.DestroyListener(listener);
			listener = null;
		}

		private void PushInitialPose()
		{
			listener.SetPose(
				transform.position.ToNumerics(),
				transform.forward.ToNumerics(),
				transform.up.ToNumerics(),
				ResolveVelocity());
		}

		private System.Numerics.Vector3 ResolveVelocity()
		{
			if (useRigidbodyVelocity && rigidBody != null)
				return rigidBody.linearVelocity.ToNumerics();

			return System.Numerics.Vector3.Zero;
		}
	}
}