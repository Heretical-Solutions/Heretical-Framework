using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Null listener implementation for tests. Stores pose without doing anything with it.
	/// </summary>
	public class NullListener : IListener
	{
		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "Null Listener";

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
