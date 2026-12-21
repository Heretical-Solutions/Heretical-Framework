using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests
{
	/// <summary>
	/// Hand-built clip fixtures for the clip and timeline tests. All curves use
	/// <see cref="ETangentMode.Linear"/> float/vector keys so evaluation
	/// is exact piecewise-linear interpolation, and single-key or two-key
	/// quaternion curves evaluated exactly at key times.
	/// </summary>
	public static class ClipTestFixtures
	{
		/// <summary>Builds a clip with one linear custom-float channel.</summary>
		public static AnimationClipData MakeCustomFloatClip(
			string targetId,
			string property,
			float[] times,
			float[] values,
			float duration = 0f,
			string name = "fixture")
		{
			var curve = new FloatCurveT();

			for (int i = 0; i < times.Length; i++)
			{
				curve.AddKey(new FloatKey(
					times[i],
					values[i],
					0f,
					0f,
					ETangentMode.Linear));
			}

			var channel = new AnimationChannel
			{
				Binding = new ChannelBinding(
					targetId,
					EChannelProperty.Custom,
					property),
				Float = curve,
			};

			return new AnimationClipData
			{
				Name = name,
				Duration = duration > 0f ? duration : times[times.Length - 1],
				Channels = new[] { channel },
			};
		}

		/// <summary>Builds a clip with one linear local-position channel.</summary>
		public static AnimationClipData MakePositionClip(
			string targetId,
			float[] times,
			Vector3[] values,
			float duration = 0f,
			string name = "fixture")
		{
			var curve = new Vec3Curve();

			for (int i = 0; i < times.Length; i++)
			{
				curve.AddKey(new Vec3Key(
					times[i],
					values[i],
					Vector3.Zero,
					Vector3.Zero,
					ETangentMode.Linear));
			}

			var channel = new AnimationChannel
			{
				Binding = new ChannelBinding(
					targetId,
					EChannelProperty.LocalPosition),
				Vec3 = curve,
			};

			return new AnimationClipData
			{
				Name = name,
				Duration = duration > 0f ? duration : times[times.Length - 1],
				Channels = new[] { channel },
			};
		}

		/// <summary>Builds a clip with one linear local-scale channel.</summary>
		public static AnimationClipData MakeScaleClip(
			string targetId,
			float[] times,
			Vector3[] values,
			float duration = 0f,
			string name = "fixture")
		{
			var curve = new Vec3Curve();

			for (int i = 0; i < times.Length; i++)
			{
				curve.AddKey(new Vec3Key(
					times[i],
					values[i],
					Vector3.Zero,
					Vector3.Zero,
					ETangentMode.Linear));
			}

			var channel = new AnimationChannel
			{
				Binding = new ChannelBinding(
					targetId,
					EChannelProperty.LocalScale),
				Vec3 = curve,
			};

			return new AnimationClipData
			{
				Name = name,
				Duration = duration > 0f ? duration : times[times.Length - 1],
				Channels = new[] { channel },
			};
		}

		/// <summary>
		/// Builds a clip with one rotation channel from axis-angle key
		/// values (axis, degrees).
		/// </summary>
		public static AnimationClipData MakeRotationClip(
			string targetId,
			float[] times,
			(Vector3 Axis, float Degrees)[] values,
			float duration = 0f,
			string name = "fixture")
		{
			var curve = new QuatCurve();

			for (int i = 0; i < times.Length; i++)
			{
				Quaternion value = Quaternion.CreateFromAxisAngle(
					values[i].Axis,
					values[i].Degrees * (MathF.PI / 180f));

				curve.AddKey(QuatKey.Auto(times[i], value));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			var channel = new AnimationChannel
			{
				Binding = new ChannelBinding(
					targetId,
					EChannelProperty.LocalRotation),
				Quat = curve,
			};

			return new AnimationClipData
			{
				Name = name,
				Duration = duration > 0f ? duration : times[times.Length - 1],
				Channels = new[] { channel },
			};
		}

		/// <summary>Builds a clip with one linear custom-vector channel.</summary>
		public static AnimationClipData MakeCustomVec3Clip(
			string targetId,
			string property,
			float[] times,
			Vector3[] values,
			float duration = 0f,
			string name = "fixture")
		{
			var curve = new Vec3Curve();

			for (int i = 0; i < times.Length; i++)
			{
				curve.AddKey(new Vec3Key(
					times[i],
					values[i],
					Vector3.Zero,
					Vector3.Zero,
					ETangentMode.Linear));
			}

			var channel = new AnimationChannel
			{
				Binding = new ChannelBinding(
					targetId,
					EChannelProperty.Custom,
					property),
				Vec3 = curve,
			};

			return new AnimationClipData
			{
				Name = name,
				Duration = duration > 0f ? duration : times[times.Length - 1],
				Channels = new[] { channel },
			};
		}
	}

	/// <summary>
	/// <see cref="IClipOutputSink"/> that stores the latest written value
	/// per binding and counts writes. Getters can be forced to report
	/// "not tracked" via <see cref="GettersFail"/>.
	/// </summary>
	public sealed class RecordingSink : IClipOutputSink
	{
		private readonly Dictionary<string, Vector3> _positions
			= new Dictionary<string, Vector3>();

		private readonly Dictionary<string, Quaternion> _rotations
			= new Dictionary<string, Quaternion>();

		private readonly Dictionary<string, Vector3> _scales
			= new Dictionary<string, Vector3>();

		private readonly Dictionary<(string TargetId, string Property), float> _customFloats
			= new Dictionary<(string TargetId, string Property), float>();

		private readonly Dictionary<(string TargetId, string Property), Vector3> _customVec3s
			= new Dictionary<(string TargetId, string Property), Vector3>();

		/// <summary>When true, all TryGet getters return false.</summary>
		public bool GettersFail;

		public int PositionWrites;
		public int RotationWrites;
		public int ScaleWrites;
		public int CustomFloatWrites;
		public int CustomVec3Writes;

		public void SetLocalPosition(string targetId, in Vector3 value)
		{
			_positions[targetId] = value;

			PositionWrites++;
		}

		public void SetLocalRotation(string targetId, in Quaternion value)
		{
			_rotations[targetId] = value;

			RotationWrites++;
		}

		public void SetLocalScale(string targetId, in Vector3 value)
		{
			_scales[targetId] = value;

			ScaleWrites++;
		}

		public void SetCustomFloat(string targetId, string property, float value)
		{
			_customFloats[(targetId, property)] = value;

			CustomFloatWrites++;
		}

		public void SetCustomVec3(string targetId, string property, in Vector3 value)
		{
			_customVec3s[(targetId, property)] = value;

			CustomVec3Writes++;
		}

		public bool TryGetLocalPosition(string targetId, out Vector3 value)
		{
			if (GettersFail)
			{
				value = default;

				return false;
			}

			return _positions.TryGetValue(targetId, out value);
		}

		public bool TryGetLocalRotation(string targetId, out Quaternion value)
		{
			if (GettersFail)
			{
				value = default;

				return false;
			}

			return _rotations.TryGetValue(targetId, out value);
		}

		public bool TryGetLocalScale(string targetId, out Vector3 value)
		{
			if (GettersFail)
			{
				value = default;

				return false;
			}

			return _scales.TryGetValue(targetId, out value);
		}

		public bool TryGetCustomFloat(string targetId, string property, out float value)
		{
			if (GettersFail)
			{
				value = default;

				return false;
			}

			return _customFloats.TryGetValue((targetId, property), out value);
		}

		public bool TryGetCustomVec3(string targetId, string property, out Vector3 value)
		{
			if (GettersFail)
			{
				value = default;

				return false;
			}

			return _customVec3s.TryGetValue((targetId, property), out value);
		}

		public bool HasPosition(string targetId)
		{
			return _positions.ContainsKey(targetId);
		}

		public Vector3 GetPosition(string targetId)
		{
			return _positions[targetId];
		}

		public bool HasRotation(string targetId)
		{
			return _rotations.ContainsKey(targetId);
		}

		public Quaternion GetRotation(string targetId)
		{
			return _rotations[targetId];
		}

		public bool HasScale(string targetId)
		{
			return _scales.ContainsKey(targetId);
		}

		public Vector3 GetScale(string targetId)
		{
			return _scales[targetId];
		}

		public bool HasCustomFloat(string targetId, string property)
		{
			return _customFloats.ContainsKey((targetId, property));
		}

		public float GetCustomFloat(string targetId, string property)
		{
			return _customFloats[(targetId, property)];
		}

		public bool HasCustomVec3(string targetId, string property)
		{
			return _customVec3s.ContainsKey((targetId, property));
		}

		public Vector3 GetCustomVec3(string targetId, string property)
		{
			return _customVec3s[(targetId, property)];
		}
	}

	/// <summary>
	/// Approximate-equality assertions for System.Numerics values.
	/// </summary>
	public static class SinkAssert
	{
		public const float TOLERANCE = 1e-4f;

		public static void Vec3(Vector3 expected, Vector3 actual)
		{
			Assert.AreEqual(expected.X, actual.X, TOLERANCE, "X");
			Assert.AreEqual(expected.Y, actual.Y, TOLERANCE, "Y");
			Assert.AreEqual(expected.Z, actual.Z, TOLERANCE, "Z");
		}

		/// <summary>
		/// Compares rotations as rotations (q and −q are equal).
		/// </summary>
		public static void Quat(Quaternion expected, Quaternion actual)
		{
			float dot = MathF.Abs(Quaternion.Dot(expected, actual));

			Assert.AreEqual(1f, dot, TOLERANCE,
				$"Quaternion mismatch: expected {expected}, actual {actual}");
		}
	}
}
