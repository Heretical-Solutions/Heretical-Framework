using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// OpenAL-Soft listener. Stores pose, applies it to the AL listener.
	/// </summary>
	public class OpenALSoftListener : IListener
	{
		private readonly OpenALSoftDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "OpenAL-Soft Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		internal OpenALSoftListener(OpenALSoftDriver driver, Vector3 position, Vector3 forward, Vector3 up)
		{
			this.driver = driver;
			Position = position;
			Forward = forward;
			Up = up;

			Apply();
		}

		/// <summary>
		/// Pushes the current pose to the driver (AL listener).
		/// </summary>
		public void Apply()
		{
			driver.Set3DListenerPose(this);
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
