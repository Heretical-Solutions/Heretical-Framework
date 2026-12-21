using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen
{
	/// <summary>
	/// Resonance listener — pose pushed into the driver's head pose.
	/// </summary>
	public class ResonanceListener : IListener
	{
		private readonly ResonanceAudioDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "Resonance Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		internal ResonanceListener(ResonanceAudioDriver driver, Vector3 position, Vector3 forward, Vector3 up)
		{
			this.driver = driver;
			Position = position;
			Forward = forward;
			Up = up;
			Apply();
		}

		/// <summary>Pushes the pose into the driver.</summary>
		public void Apply()
		{
			driver.Set3DListenerPose(this);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
