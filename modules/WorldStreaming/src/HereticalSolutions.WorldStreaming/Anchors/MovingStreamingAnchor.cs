using System;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Streaming anchor that integrates its position from a velocity
	/// (players, vehicles, spline-driven cameras in POCO harnesses).
	/// </summary>
	public sealed class MovingStreamingAnchor : PositionStreamingAnchor
	{
		private Vector3 velocity;

		public MovingStreamingAnchor(
			int id,
			Vector3 position,
			IStreamingVolume volume,
			float loadRadius,
			float unloadRadius)
			: base(id, position, volume, loadRadius, unloadRadius)
		{
			velocity = Vector3.Zero;
		}

		/// <summary>Current velocity in streaming space (units/second).</summary>
		public Vector3 Velocity
		{
			get => velocity;
			set => velocity = value;
		}

		/// <summary>Advances the position by <c>Velocity * deltaTime</c>.</summary>
		public void Advance(float deltaTime)
		{
			Position += velocity * deltaTime;
		}
	}
}
