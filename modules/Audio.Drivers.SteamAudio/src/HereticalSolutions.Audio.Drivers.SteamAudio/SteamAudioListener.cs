using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Steam Audio listener. Pose is consumed by the driver during binaural rendering.
	/// </summary>
	public class SteamAudioListener : IListener
	{
		private readonly SteamAudioDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "Steam Audio Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		internal SteamAudioListener(SteamAudioDriver driver, Vector3 position, Vector3 forward, Vector3 up)
		{
			this.driver = driver;
			Position = position;
			Forward = forward;
			Up = up;

			Apply();
		}

		/// <summary>Pushes pose into the driver's listener fields.</summary>
		public void Apply()
		{
			driver.Set3DListenerPose(this);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
