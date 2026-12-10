using System;
using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// A position in GLOBAL space: stable, high-range coordinates used for
	/// identity, manifests, gameplay logic and save data.
	/// </summary>
	/// <remarks>
	/// Components are <see cref="float"/>; the *range* comes from never
	/// leaving global space logically — the world is periodically rebased so
	/// presentation-space positions stay near the engine origin (GTA-era
	/// approach). Doubles were rejected: <c>System.Numerics</c> has no double
	/// <see cref="Vector3"/> and doubles would infect every math consumer
	/// (spec, Q1).
	/// <para>
	/// Arithmetic is closed over the type: adding/subtracting raw
	/// <see cref="Vector3"/> deltas yields global positions; subtracting two
	/// global positions yields the raw <see cref="Vector3"/> offset between
	/// them. Conversions to and from <see cref="Vector3"/> are explicit so
	/// global and presentation values can never mix silently.
	/// </para>
	/// </remarks>
	public readonly struct GlobalPosition
		: IEquatable<GlobalPosition>
	{
		/// <summary>The global origin (0, 0, 0).</summary>
		public static readonly GlobalPosition Zero = new GlobalPosition(Vector3.Zero);

		/// <summary>The position as raw components.</summary>
		public readonly Vector3 Value;

		public GlobalPosition(float x, float y, float z)
		{
			Value = new Vector3(x, y, z);
		}

		public GlobalPosition(Vector3 value)
		{
			Value = value;
		}

		/// <summary>X component.</summary>
		public float X => Value.X;

		/// <summary>Y component.</summary>
		public float Y => Value.Y;

		/// <summary>Z component.</summary>
		public float Z => Value.Z;

		#region Arithmetic

		/// <summary>Translates a global position by a raw offset.</summary>
		public static GlobalPosition operator +(GlobalPosition a, Vector3 delta)
		{
			return new GlobalPosition(a.Value + delta);
		}

		/// <summary>Translates a global position by a raw offset.</summary>
		public static GlobalPosition operator +(Vector3 delta, GlobalPosition a)
		{
			return new GlobalPosition(delta + a.Value);
		}

		/// <summary>Translates a global position by a negated raw offset.</summary>
		public static GlobalPosition operator -(GlobalPosition a, Vector3 delta)
		{
			return new GlobalPosition(a.Value - delta);
		}

		/// <summary>
		/// The raw offset between two global positions
		/// (<c>a - b</c> points from <paramref name="b"/> to <paramref name="a"/>).
		/// </summary>
		public static Vector3 operator -(GlobalPosition a, GlobalPosition b)
		{
			return a.Value - b.Value;
		}

		#endregion

		#region Conversions

		/// <summary>
		/// Wraps raw components as a global position. Explicit: the caller
		/// asserts the components already mean "global".
		/// </summary>
		public static explicit operator GlobalPosition(Vector3 value)
		{
			return new GlobalPosition(value);
		}

		/// <summary>Unwraps the raw components.</summary>
		public static explicit operator Vector3(GlobalPosition position)
		{
			return position.Value;
		}

		#endregion

		#region Equality

		public bool Equals(GlobalPosition other)
		{
			return Value.Equals(other.Value);
		}

		public override bool Equals(object obj)
		{
			return obj is GlobalPosition other && Equals(other);
		}

		public override int GetHashCode()
		{
			return Value.GetHashCode();
		}

		public static bool operator ==(GlobalPosition a, GlobalPosition b)
		{
			return a.Equals(b);
		}

		public static bool operator !=(GlobalPosition a, GlobalPosition b)
		{
			return !a.Equals(b);
		}

		#endregion

		public override string ToString()
		{
			return $"Global({Value.X}, {Value.Y}, {Value.Z})";
		}
	}
}
