using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SDL2
{
	/// <summary>
	/// SDL2 listener. SDL has no built-in listener — this is a lightweight pose
	/// holder used by higher-level mixers.
	/// </summary>
	public class SDL2Listener : IListener
	{
		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "SDL2 Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
