using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A resolved binding to one source, potentially across several devices.
	/// A device-id-scoped path binds exactly one device; a class-scoped or
	/// unscoped path binds EVERY matching device and reads the one currently
	/// producing the strongest signal (so "gamepad:LeftStick" answers any
	/// connected pad, and "Space" answers any keyboard). Resolution happens
	/// at compile time and on device connect/disconnect — never per frame.
	/// </summary>
	public sealed class ResolvedSource
	{
		private readonly List<Binding> bindings = new List<Binding>(2);

		private struct Binding
		{
			public IInputDevice Device;

			public int SourceHandle;
		}

		/// <summary>The parsed path this binding came from.</summary>
		public readonly SourcePath Path;

		public ResolvedSource(SourcePath path)
		{
			Path = path;
		}

		/// <summary>True when bound to at least one live source.</summary>
		public bool IsResolved
		{
			get
			{
				for (int i = 0; i < bindings.Count; i++)
				{
					if (bindings[i].SourceHandle >= 0
						&& bindings[i].Device.IsConnected)
					{
						return true;
					}
				}

				return false;
			}
		}

		/// <summary>
		/// The bound device currently producing the strongest signal, or null.
		/// Used for the action event's device handle. (Note: <see cref="Read"/>
		/// combines all bound devices; this reports only the dominant one.)
		/// </summary>
		public IInputDevice Device
		{
			get
			{
				int index = StrongestBindingIndex();

				return index >= 0
					? bindings[index].Device
					: null;
			}
		}

		/// <summary>
		/// Reads the current value, combining all bound devices:
		/// buttons → logical OR; floats → max-magnitude; vectors → summed
		/// (then magnitude-clamped to 1). Summing vectors lets a class-scoped
		/// path like "gamepad:LeftStick" aggregate every connected pad, which
		/// the evaluator then sums with other sets (e.g. WASD).
		/// </summary>
		public InputValue Read()
		{
			int count = bindings.Count;

			if (count == 0)
			{
				return InputValue.None;
			}

			// Fast path: single binding.

			if (count == 1)
			{
				var b = bindings[0];

				return b.SourceHandle >= 0 && b.Device.IsConnected
					? b.Device.ReadSource(b.SourceHandle)
					: InputValue.None;
			}

			// Multi-device combine.

			bool anyButton = false;

			float floatSum = 0f;

			float floatBestMag = 0f;

			System.Numerics.Vector2 vec2Sum = System.Numerics.Vector2.Zero;

			System.Numerics.Vector3 vec3Sum = System.Numerics.Vector3.Zero;

			EInputValueKind kind = EInputValueKind.None;

			for (int i = 0; i < count; i++)
			{
				var b = bindings[i];

				if (b.SourceHandle < 0
					|| !b.Device.IsConnected)
				{
					continue;
				}

				var value = b.Device.ReadSource(b.SourceHandle);

				kind = value.Kind;

				switch (value.Kind)
				{
					case EInputValueKind.Button:
						anyButton |= value.AsButton();

						break;

					case EInputValueKind.Float:
						float magnitude = System.Math.Abs(value.AsFloat());

						if (magnitude > floatBestMag)
						{
							floatBestMag = magnitude;

							floatSum = value.AsFloat();
						}

						break;

					case EInputValueKind.Vector2:
						vec2Sum += value.AsVector2();

						break;

					case EInputValueKind.Vector3:
						vec3Sum += value.AsVector3();

						break;
				}
			}

			switch (kind)
			{
				case EInputValueKind.Button:
					return InputValue.FromButton(anyButton);

				case EInputValueKind.Float:
					return InputValue.FromFloat(floatSum);

				case EInputValueKind.Vector2:
					if (vec2Sum.LengthSquared() > 1f)
					{
						vec2Sum = System.Numerics.Vector2.Normalize(vec2Sum);
					}

					return InputValue.FromVector2(vec2Sum);

				case EInputValueKind.Vector3:
					if (vec3Sum.LengthSquared() > 1f)
					{
						vec3Sum = System.Numerics.Vector3.Normalize(vec3Sum);
					}

					return InputValue.FromVector3(vec3Sum);

				default:
					return InputValue.None;
			}
		}

		private int StrongestBindingIndex()
		{
			int best = -1;

			float bestMagnitude = -1f;

			for (int i = 0; i < bindings.Count; i++)
			{
				var b = bindings[i];

				if (b.SourceHandle < 0
					|| !b.Device.IsConnected)
				{
					continue;
				}

				float magnitude = b.Device
					.ReadSource(b.SourceHandle)
					.Magnitude();

				// First connected device is the default; any device with a
				// stronger (non-zero) signal takes over. Among idle devices
				// the first wins (deterministic).

				if (best < 0
					|| magnitude > bestMagnitude)
				{
					best = i;

					bestMagnitude = magnitude;
				}
			}

			return best;
		}

		/// <summary>
		/// (Re)resolves against the device registry. Device-id-scoped paths
		/// bind the single matching device; class-scoped and unscoped paths
		/// bind ALL matching devices. Re-runs on hot-plug.
		/// </summary>
		public void Resolve(DeviceRegistry registry)
		{
			bindings.Clear();

			var devices = registry.Devices;

			bool deviceScoped = Path.DeviceIdScope != null;

			for (int i = 0; i < devices.Count; i++)
			{
				var device = devices[i];

				if (!Path.MatchesDevice(device))
				{
					continue;
				}

				int handle = device.GetSourceHandle(Path.SourceId);

				if (handle < 0)
				{
					continue;
				}

				bindings.Add(new Binding
				{
					Device = device,
					SourceHandle = handle,
				});

				// A device-id-scoped path binds exactly one device.

				if (deviceScoped)
				{
					break;
				}
			}
		}

		/// <summary>Drops bindings pointing at the given device.</summary>
		/// <returns>True if any binding was dropped.</returns>
		public bool UnresolveIfBoundTo(IInputDevice device)
		{
			bool dropped = false;

			for (int i = bindings.Count - 1; i >= 0; i--)
			{
				if (ReferenceEquals(bindings[i].Device, device))
				{
					bindings.RemoveAt(i);

					dropped = true;
				}
			}

			return dropped;
		}

		/// <summary>True if any binding points at the given device.</summary>
		public bool IsBoundTo(IInputDevice device)
		{
			for (int i = 0; i < bindings.Count; i++)
			{
				if (ReferenceEquals(bindings[i].Device, device))
				{
					return true;
				}
			}

			return false;
		}
	}
}
