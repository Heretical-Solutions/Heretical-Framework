using System;
using System.Collections.Generic;


using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math.Unity;

using UnityEngine;

using NVector3 = System.Numerics.Vector3;
using NQuaternion = System.Numerics.Quaternion;

using UnityVector3 = UnityEngine.Vector3;

namespace HereticalSolutions.Animation.Unity
{
	/// <summary>
	/// Conversions between the engine-agnostic curve types
	/// (<see cref="FloatCurveT"/>, <see cref="Vec3Curve"/>,
	/// <see cref="QuatCurve"/>) and Unity's <see cref="AnimationCurve"/>.
	/// </summary>
	/// <remarks>
	/// <b>Tangent model:</b> both stacks store Hermite tangents as slopes
	/// (value per second) — our <see cref="FloatKey.InTangent"/> maps
	/// directly to <see cref="Keyframe.inTangent"/> and
	/// <see cref="FloatKey.OutTangent"/> to <see cref="Keyframe.outTangent"/>.
	/// Tangent <i>modes</i> (<see cref="ETangentMode.Flat"/> /
	/// <see cref="ETangentMode.Linear"/> / <see cref="ETangentMode.Auto"/>)
	/// are resolved by our tangent solver before export (Auto is
	/// Catmull-Rom, computed deterministically on our side), so exported
	/// Unity keys always carry concrete slopes with
	/// <see cref="WeightedMode.None"/>.
	///
	/// <b>Weighted tangents:</b> Unity's weighted tangents (<see cref="WeightedMode"/>
	/// other than <see cref="WeightedMode.None"/>) have no Hermite
	/// equivalent; on import the weight information is dropped and the key
	/// is approximated as a plain (non-weighted) Hermite key with the same
	/// slopes. The parity fixtures bound the resulting error.
	///
		/// <b>Wrap:</b> <see cref="ECurveWrap.Loop"/> maps to
		/// <see cref="WrapMode.Loop"/> pre/post wrap on the Unity curve;
		/// <see cref="ECurveWrap.Clamp"/> maps to
		/// <see cref="WrapMode.ClampForever"/> (hold the endpoint values).
		/// NOTE: <see cref="WrapMode.Default"/> on a standalone
		/// <see cref="AnimationCurve"/> does NOT clamp — it repeats the
		/// keyed range (Default defers to the owning clip's legacy wrap
		/// mode, which a free-standing curve resolves as loop), so it must
		/// never be used for the clamp mapping. On import only
		/// <see cref="WrapMode.Loop"/> maps back to
		/// <see cref="ECurveWrap.Loop"/> (PingPong and the clamp variants
		/// have no counterpart).
		/// </remarks>
	public static class AnimationCurveInterop
	{
		/// <summary>
		/// Half-step of the central finite difference used to estimate
		/// tangents at merged (non-key) times on import.
		/// </summary>
		private const float FINITE_DIFFERENCE_STEP = 1e-4f;

		#region FloatCurveT ↔ AnimationCurve

		/// <summary>
		/// Converts a <see cref="FloatCurveT"/> to an
		/// <see cref="AnimationCurve"/>. Key times, values and resolved
		/// tangent slopes are copied verbatim; the curve's wrap mode maps
		/// to the Unity curve's pre/post wrap modes.
		/// </summary>
		public static AnimationCurve ToUnity(FloatCurveT curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			var keys = new Keyframe[curve.KeyCount];

			for (int i = 0; i < keys.Length; i++)
			{
				FloatKey key = curve.GetKey(i);

				keys[i] = new Keyframe(
					key.Time,
					key.Value,
					key.InTangent,
					key.OutTangent)
				{
					weightedMode = WeightedMode.None
				};
			}

			var result = new AnimationCurve(keys);

			WrapMode wrapMode = ToUnityWrapMode(curve.Wrap);

			result.preWrapMode = wrapMode;
			result.postWrapMode = wrapMode;

			return result;
		}

		/// <summary>
		/// Converts an <see cref="AnimationCurve"/> to a
		/// <see cref="FloatCurveT"/>. Keys are imported as
		/// <see cref="ETangentMode.Free"/> with their stored slopes — the
		/// tangent mode that produced them is not recoverable and is not
		/// reconstructed. Weighted tangents are approximated as plain
		/// Hermite keys.
		/// </summary>
		public static FloatCurveT FromUnity(AnimationCurve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			var result = new FloatCurveT
			{
				Wrap = FromUnityWrapMode(curve.postWrapMode)
			};

			foreach (Keyframe key in curve.keys)
			{
				result.AddKey(
					new FloatKey(
						key.time,
						key.value,
						key.inTangent,
						key.outTangent,
						ETangentMode.Free));
			}

			return result;
		}

		#endregion

		#region Vec3Curve → AnimationCurve[3]

		/// <summary>
		/// Splits a <see cref="Vec3Curve"/> into three component curves
		/// ([x, y, z]). Resolved tangent slopes are copied verbatim (the
		/// component keys are exported as <see cref="ETangentMode.Free"/>
		/// carriers of the already-resolved slopes).
		/// </summary>
		public static AnimationCurve[] ToUnity(Vec3Curve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			var x = new FloatCurveT { Wrap = curve.Wrap };
			var y = new FloatCurveT { Wrap = curve.Wrap };
			var z = new FloatCurveT { Wrap = curve.Wrap };

			for (int i = 0; i < curve.KeyCount; i++)
			{
				Vec3Key key = curve.GetKey(i);

				x.AddKey(
					new FloatKey(
						key.Time, key.Value.X,
						key.InTangent.X, key.OutTangent.X,
						ETangentMode.Free));

				y.AddKey(
					new FloatKey(
						key.Time, key.Value.Y,
						key.InTangent.Y, key.OutTangent.Y,
						ETangentMode.Free));

				z.AddKey(
					new FloatKey(
						key.Time, key.Value.Z,
						key.InTangent.Z, key.OutTangent.Z,
						ETangentMode.Free));
			}

			return new[] { ToUnity(x), ToUnity(y), ToUnity(z) };
		}

		#endregion

		#region QuatCurve → AnimationCurve[4] (quaternion) / [3] (euler)

		/// <summary>
		/// Splits a <see cref="QuatCurve"/> into four quaternion component
		/// curves ([x, y, z, w]). The sign-unroll invariant is enforced in
		/// place first (value-preserving). Component tangents are
		/// solved as piecewise-linear slopes so that Unity's
		/// component-wise lerp (followed by its internal quaternion
		/// normalization) approximates our nlerp evaluation.
		/// </summary>
		public static AnimationCurve[] ToUnity(QuatCurve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			var x = new FloatCurveT { Wrap = curve.Wrap };
			var y = new FloatCurveT { Wrap = curve.Wrap };
			var z = new FloatCurveT { Wrap = curve.Wrap };
			var w = new FloatCurveT { Wrap = curve.Wrap };

			for (int i = 0; i < curve.KeyCount; i++)
			{
				QuatKey key = curve.GetKey(i);

				NQuaternion value = key.Value;

				x.AddKey(new FloatKey(key.Time, value.X, 0f, 0f, ETangentMode.Linear));
				y.AddKey(new FloatKey(key.Time, value.Y, 0f, 0f, ETangentMode.Linear));
				z.AddKey(new FloatKey(key.Time, value.Z, 0f, 0f, ETangentMode.Linear));
				w.AddKey(new FloatKey(key.Time, value.W, 0f, 0f, ETangentMode.Linear));
			}

			return new[]
			{
				ToUnity(x),
				ToUnity(y),
				ToUnity(z),
				ToUnity(w)
			};
		}

		/// <summary>
		/// Converts a <see cref="QuatCurve"/> to three Euler component
		/// curves in degrees ([x, y, z]) using Unity's euler angle
		/// convention. Values are unwrapped across ±360° jumps via
		/// <see cref="CurveContinuity.EnforceEulerUnroll"/>; the Auto
		/// (Catmull-Rom) tangents are solved <i>after</i> the unwrap so
		/// the unwrap cannot leave slope spikes behind.
		/// </summary>
		public static AnimationCurve[] ToUnityEuler(QuatCurve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			var x = new FloatCurveT { Wrap = curve.Wrap };
			var y = new FloatCurveT { Wrap = curve.Wrap };
			var z = new FloatCurveT { Wrap = curve.Wrap };

			for (int i = 0; i < curve.KeyCount; i++)
			{
				QuatKey key = curve.GetKey(i);

				UnityVector3 euler = key.Value.ToUnity().eulerAngles;

				x.AddKey(FloatKey.Auto(key.Time, euler.x));
				y.AddKey(FloatKey.Auto(key.Time, euler.y));
				z.AddKey(FloatKey.Auto(key.Time, euler.z));
			}

			CurveContinuity.EnforceEulerUnroll(x, y, z);

			// EnforceEulerUnroll mutates values without re-solving
			// tangents — rebuild so Auto tangents are solved on the
			// UNROLLED values.
			x = RebuildAuto(x);
			y = RebuildAuto(y);
			z = RebuildAuto(z);

			return new[] { ToUnity(x), ToUnity(y), ToUnity(z) };
		}

		/// <summary>
		/// Re-adds every key of <paramref name="curve"/> as
		/// <see cref="ETangentMode.Auto"/> so the tangent solver runs on
		/// the current (possibly unrolled) values.
		/// </summary>
		private static FloatCurveT RebuildAuto(FloatCurveT curve)
		{
			var result = new FloatCurveT { Wrap = curve.Wrap };

			for (int i = 0; i < curve.KeyCount; i++)
			{
				FloatKey key = curve.GetKey(i);

				result.AddKey(FloatKey.Auto(key.Time, key.Value));
			}

			return result;
		}

		#endregion

		#region AnimationCurve[] → Vec3Curve / QuatCurve

		/// <summary>
		/// Merges three component curves into a <see cref="Vec3Curve"/>.
		/// The key grid is the union of the components' key times; values
		/// at non-key times are sampled. Tangents: authored slopes at
		/// exact key times (outgoing slope; incoming at the last key),
		/// central finite differences elsewhere. A <c>null</c> component
		/// contributes 0.
		/// </summary>
		public static Vec3Curve Vec3FromUnity(
			AnimationCurve x,
			AnimationCurve y,
			AnimationCurve z)
		{
			var result = new Vec3Curve
			{
				Wrap = DominantWrap(x, y, z)
			};

			foreach (float time in CollectKeyTimes(x, y, z))
			{
				var value = new NVector3(
					EvaluateOrZero(x, time),
					EvaluateOrZero(y, time),
					EvaluateOrZero(z, time));

				var tangent = new NVector3(
					EstimateSlope(x, time),
					EstimateSlope(y, time),
					EstimateSlope(z, time));

				result.AddKey(
					new Vec3Key(
						time,
						value,
						tangent,
						tangent,
						ETangentMode.Free));
			}

			return result;
		}

		/// <summary>
		/// Merges four quaternion component curves into a
		/// <see cref="QuatCurve"/>. Component values are sampled on the
		/// union key grid and normalized (degenerate all-zero samples
		/// become <see cref="System.Numerics.Quaternion.Identity"/>); the sign-unroll
		/// invariant is enforced on the result. A <c>null</c>
		/// component contributes 0.
		/// </summary>
		public static QuatCurve QuatFromUnity(
			AnimationCurve x,
			AnimationCurve y,
			AnimationCurve z,
			AnimationCurve w)
		{
			var result = new QuatCurve
			{
				Wrap = DominantWrap(x, y, z, w)
			};

			foreach (float time in CollectKeyTimes(x, y, z, w))
			{
				var value = new NQuaternion(
					EvaluateOrZero(x, time),
					EvaluateOrZero(y, time),
					EvaluateOrZero(z, time),
					EvaluateOrZero(w, time));

				float lengthSq = value.LengthSquared();

				value = lengthSq > 1e-12f
					? NQuaternion.Normalize(value)
					: System.Numerics.Quaternion.Identity;

				result.AddKey(QuatKey.Auto(time, value));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(result);

			return result;
		}

		#endregion

		#region Helpers

		private static SortedSet<float> CollectKeyTimes(
			params AnimationCurve[] curves)
		{
			var times = new SortedSet<float>();

			foreach (AnimationCurve curve in curves)
			{
				if (curve == null)
				{
					continue;
				}

				foreach (Keyframe key in curve.keys)
				{
					times.Add(key.time);
				}
			}

			return times;
		}

		private static ECurveWrap DominantWrap(params AnimationCurve[] curves)
		{
			foreach (AnimationCurve curve in curves)
			{
				if (curve != null)
				{
					return FromUnityWrapMode(curve.postWrapMode);
				}
			}

			return ECurveWrap.Clamp;
		}

		private static float EvaluateOrZero(AnimationCurve curve, float time)
		{
			return curve != null
				? curve.Evaluate(time)
				: 0f;
		}

		private static float EstimateSlope(AnimationCurve curve, float time)
		{
			if (curve == null)
			{
				return 0f;
			}

			Keyframe[] keys = curve.keys;

			if (keys.Length == 0)
			{
				return 0f;
			}

			for (int i = 0; i < keys.Length; i++)
			{
				if (keys[i].time == time)
				{
					// Authored slope: outgoing everywhere but the last
					// key, incoming at the last key.
					return i < keys.Length - 1
						? keys[i].outTangent
						: keys[i].inTangent;
				}
			}

			const float h = FINITE_DIFFERENCE_STEP;

			if (time - h < keys[0].time)
			{
				return (curve.Evaluate(time + h) - curve.Evaluate(time)) / h;
			}

			if (time + h > keys[keys.Length - 1].time)
			{
				return (curve.Evaluate(time) - curve.Evaluate(time - h)) / h;
			}

			return (curve.Evaluate(time + h) - curve.Evaluate(time - h))
				/ (2f * h);
		}

		private static WrapMode ToUnityWrapMode(ECurveWrap wrap)
		{
			// WrapMode.Default on a standalone AnimationCurve REPEATS the
			// keyed range (it defers to a legacy clip wrap mode that
			// free-standing curves resolve as loop) — ClampForever is the
			// hold-endpoint-values mode our Clamp semantics require.
			return wrap == ECurveWrap.Loop
				? WrapMode.Loop
				: WrapMode.ClampForever;
		}

		private static ECurveWrap FromUnityWrapMode(WrapMode wrapMode)
		{
			return wrapMode == WrapMode.Loop
				? ECurveWrap.Loop
				: ECurveWrap.Clamp;
		}

		#endregion
	}
}
