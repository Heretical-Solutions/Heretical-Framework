using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// SoLoud listener. Applies pose to SoLoud's single global listener.
	/// </summary>
	public class SoLoudListener : IListener
	{
		private readonly SoLoudDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "SoLoud Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		internal SoLoudListener(SoLoudDriver driver, Vector3 position, Vector3 forward, Vector3 up)
		{
			this.driver = driver;
			Position = position;
			Forward = forward;
			Up = up;

			Apply();
		}

		/// <summary>Pushes the current pose to SoLoud's global listener.</summary>
		public void Apply()
		{
			driver.Set3DListenerPose(this);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
