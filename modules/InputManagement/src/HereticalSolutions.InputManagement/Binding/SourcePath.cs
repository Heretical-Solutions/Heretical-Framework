using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A parsed source path: <c>[device-class | device-id :] source-id</c>.
	/// </summary>
	public readonly struct SourcePath
	{
		/// <summary>Device class scope, or null when device-id-scoped or unscoped.</summary>
		public readonly EDeviceClass? ClassScope;

		/// <summary>Specific device id scope, or null.</summary>
		public readonly string DeviceIdScope;

		/// <summary>The source id on the device.</summary>
		public readonly string SourceId;

		public SourcePath(
			EDeviceClass? classScope,
			string deviceIdScope,
			string sourceId)
		{
			ClassScope = classScope;

			DeviceIdScope = deviceIdScope;

			SourceId = sourceId;
		}

		private static readonly Dictionary<string, EDeviceClass> classNames =
			new Dictionary<string, EDeviceClass>(StringComparer.OrdinalIgnoreCase)
			{
				{ "keyboard", EDeviceClass.Keyboard },
				{ "mouse", EDeviceClass.Mouse },
				{ "gamepad", EDeviceClass.Gamepad },
				{ "touch", EDeviceClass.Touch },
				{ "sensor", EDeviceClass.Sensor },
			};

		/// <summary>
		/// Parses a path. Unscoped: <c>"KeyW"</c>. Class-scoped:
		/// <c>"gamepad:ButtonSouth"</c>. Device-scoped:
		/// <c>"sdl-pad-3:ButtonSouth"</c>.
		/// </summary>
		public static SourcePath Parse(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				throw new ArgumentException(
					"SourcePath: path is null or empty.");
			}

			int colon = path.IndexOf(':');

			if (colon < 0)
			{
				return new SourcePath(null, null, path);
			}

			string scope = path.Substring(0, colon);

			string sourceId = path.Substring(colon + 1);

			if (sourceId.Length == 0)
			{
				throw new ArgumentException(
					$"SourcePath: missing source id in '{path}'.");
			}

			if (classNames.TryGetValue(scope, out var deviceClass))
			{
				return new SourcePath(deviceClass, null, sourceId);
			}

			return new SourcePath(null, scope, sourceId);
		}

		/// <summary>Whether this path can match the given device.</summary>
		public bool MatchesDevice(IInputDevice device)
		{
			if (DeviceIdScope != null)
			{
				return string.Equals(
					device.DeviceId,
					DeviceIdScope,
					StringComparison.Ordinal);
			}

			if (ClassScope.HasValue)
			{
				return device.Class == ClassScope.Value;
			}

			return true;
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			if (DeviceIdScope != null)
			{
				return DeviceIdScope + ":" + SourceId;
			}

			if (ClassScope.HasValue)
			{
				return ClassScope.Value.ToString().ToLowerInvariant()
					+ ":" + SourceId;
			}

			return SourceId;
		}
	}
}
