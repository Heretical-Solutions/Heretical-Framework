using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// An audio input device reported by <see cref="IRecordingCapabilities.AvailableAudioDevices"/>.
	/// </summary>
	public readonly struct AudioDevice
		: IEquatable<AudioDevice>
	{
		public string Name { get; }

		public string Id { get; }

		public bool IsDefault { get; }

		public AudioSourceKind Kind { get; }

		public AudioDevice(string name, string id, bool isDefault, AudioSourceKind kind)
		{
			Name = name;
			Id = id;
			IsDefault = isDefault;
			Kind = kind;
		}

		/// <inheritdoc/>
		public bool Equals(AudioDevice other)
		{
			return Id == other.Id;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is AudioDevice other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return Id?.GetHashCode() ?? 0;
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return IsDefault ? $"{Name} (Default)" : Name;
		}

		public static bool operator ==(AudioDevice left, AudioDevice right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(AudioDevice left, AudioDevice right)
		{
			return !left.Equals(right);
		}
	}
}
