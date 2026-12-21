using System;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.SpatialAudio
{
	/// <summary>
	/// Spatial listener wrapper. Pose updates are pushed to the driver listener.
	/// </summary>
	public class SpatialAudioListener : IDisposable
	{
		private readonly SpatialAudioEngine engine;

		/// <summary>The underlying driver listener.</summary>
		public IListener DriverListener { get; }

		/// <inheritdoc cref="IListener.Name"/>
		public string Name
		{
			get => DriverListener.Name;
			set => DriverListener.Name = value;
		}

		/// <inheritdoc cref="IListener.Position"/>
		public Vector3 Position
		{
			get => DriverListener.Position;
			set => DriverListener.Position = value;
		}

		/// <inheritdoc cref="IListener.Forward"/>
		public Vector3 Forward
		{
			get => DriverListener.Forward;
			set => DriverListener.Forward = value;
		}

		/// <inheritdoc cref="IListener.Up"/>
		public Vector3 Up
		{
			get => DriverListener.Up;
			set => DriverListener.Up = value;
		}

		/// <inheritdoc cref="IListener.Velocity"/>
		public Vector3 Velocity
		{
			get => DriverListener.Velocity;
			set => DriverListener.Velocity = value;
		}

		internal SpatialAudioListener(SpatialAudioEngine engine, IListener driverListener, string name)
		{
			this.engine = engine;
			DriverListener = driverListener;
			DriverListener.Name = name;
		}

		/// <summary>Sets the full pose and pushes it to the driver.</summary>
		public void SetPose(Vector3 position, Vector3 forward, Vector3 up, Vector3 velocity = default)
		{
			Position = position;
			Forward = forward;
			Up = up;
			Velocity = velocity;
			Apply();
		}

		/// <summary>Pushes the current pose to the driver listener.</summary>
		public void Apply()
		{
			var spatial = engine.ActiveDriver?.GetCapability<ISpatialAudioDriver>();
			spatial?.Set3DListenerPose(DriverListener);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			DriverListener?.Dispose();
		}
	}
}
