using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.MiniAudio
{
	/// <summary>
	/// MiniAudio listener (draws from miniaudio's engine-wide listener at index 0).
	/// </summary>
	public class MiniAudioListener : IListener
	{
		private readonly MiniAudioDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; set; } = "MiniAudio Listener";

		/// <inheritdoc/>
		public Vector3 Position { get; set; }

		/// <inheritdoc/>
		public Vector3 Forward { get; set; }

		/// <inheritdoc/>
		public Vector3 Up { get; set; }

		/// <inheritdoc/>
		public Vector3 Velocity { get; set; } = Vector3.Zero;

		internal MiniAudioListener(MiniAudioDriver driver, Vector3 position, Vector3 forward, Vector3 up)
		{
			this.driver = driver;
			Position = position;
			Forward = forward;
			Up = up;
		}

		/// <summary>
		/// Pushes the current pose into the engine's listener (index 0).
		/// </summary>
		public void Apply()
		{
			if (!driver.IsInitialized) return;
			var engPtr = driver.GetEngine().EnginePtr;
			unsafe
			{
				MiniAudioNative.ma_engine_listener_set_position(
					(void*)engPtr, 0, Position.X, Position.Y, Position.Z);
				MiniAudioNative.ma_engine_listener_set_direction(
					(void*)engPtr, 0, Forward.X, Forward.Y, Forward.Z);
				MiniAudioNative.ma_engine_listener_set_world_up(
					(void*)engPtr, 0, Up.X, Up.Y, Up.Z);
				MiniAudioNative.ma_engine_listener_set_velocity(
					(void*)engPtr, 0, Velocity.X, Velocity.Y, Velocity.Z);
			}
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
