using System;
using System.Numerics;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Core listener interface. Represents the entity hearing spatial audio.
	/// </summary>
	public interface IListener : IDisposable
	{
		/// <summary>Unique identifier for the listener.</summary>
		Guid Id { get; }

		/// <summary>Display name of the listener.</summary>
		string Name { get; set; }

		/// <summary>3D position of the listener.</summary>
		Vector3 Position { get; set; }

		/// <summary>Forward vector (unit-length expected).</summary>
		Vector3 Forward { get; set; }

		/// <summary>Up vector (unit-length expected).</summary>
		Vector3 Up { get; set; }

		/// <summary>Right vector (derived from Forward and Up).</summary>
		Vector3 Right => Vector3.Cross(Forward, Up);

		/// <summary>Velocity (m/s) — used by Doppler computation.</summary>
		Vector3 Velocity { get; set; }
	}
}
