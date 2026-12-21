using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Whole-clip utilities: additive baking and range extraction.
	/// Operations are pure — the source clip is never mutated; a new
	/// clip with deep-copied curves is returned.
	/// </summary>
	/// <remarks>
	/// Curve evaluation inside these ops honors each curve's own
	/// <see cref="ICurve.Wrap"/> (not the clip-level wrap); callers
	/// wanting clip-loop semantics should set the curve wrap accordingly.
	/// Quaternion-producing operations enforce hemisphere continuity
	/// (<see cref="CurveContinuity.EnforceQuaternionNeighborhood"/>)
	/// afterwards (AN-2).
	/// </remarks>
	public static class ClipOps
	{
		/// <summary>
		/// Bakes <paramref name="clip"/> into additive form: a new clip
		/// whose channel values are the deltas from the pose evaluated at
		/// <paramref name="referenceTime"/>. Scalar/vector keys subtract
		/// the reference value (tangents are unchanged — subtracting a
		/// constant does not alter slopes); quaternion keys become
		/// <c>q · qRef⁻¹</c> (normalized). The result is flagged
		/// <see cref="AnimationClipData.IsAdditive"/> with
		/// <see cref="AnimationClipData.AdditiveReferenceTime"/> set.
		/// Applying the baked clip as a full-weight additive layer over
		/// the reference pose reproduces the original values.
		/// </summary>
		public static AnimationClipData MakeAdditive(
			AnimationClipData clip,
			float referenceTime)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			AnimationChannel[] sourceChannels = clip.Channels;

			var channels = new AnimationChannel[sourceChannels.Length];

			for (int i = 0; i < sourceChannels.Length; i++)
			{
				AnimationChannel source = sourceChannels[i];

				if (source == null)
				{
					continue;
				}

				channels[i] = new AnimationChannel
				{
					Binding = source.Binding,
					Enabled = source.Enabled,
					Vec3 = source.Vec3 != null
						? MakeAdditiveVec3(source.Vec3, referenceTime)
						: null,
					Quat = source.Quat != null
						? MakeAdditiveQuat(source.Quat, referenceTime)
						: null,
					Float = source.Float != null
						? MakeAdditiveFloat(source.Float, referenceTime)
						: null,
				};
			}

			return new AnimationClipData
			{
				Name = clip.Name,
				FrameRate = clip.FrameRate,
				Duration = clip.Duration,
				Wrap = clip.Wrap,
				Channels = channels,
				Events = clip.Events,
				IsAdditive = true,
				AdditiveReferenceTime = referenceTime,
			};
		}

		private static Vec3Curve MakeAdditiveVec3(Vec3Curve source, float referenceTime)
		{
			Vector3 reference = CurveEvaluator.Evaluate(source, referenceTime);

			List<Vec3Key> sourceKeys = source.MutableKeys;

			var keys = new List<Vec3Key>(sourceKeys.Count);

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				Vec3Key k = sourceKeys[i];
				k.Value = k.Value - reference;
				keys.Add(k);
			}

			var curve = new Vec3Curve { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			return curve;
		}

		private static QuatCurve MakeAdditiveQuat(QuatCurve source, float referenceTime)
		{
			Quaternion reference = CurveEvaluator.Evaluate(source, referenceTime);

			Quaternion inverseReference = Quaternion.Inverse(reference);

			List<QuatKey> sourceKeys = source.MutableKeys;

			var keys = new List<QuatKey>(sourceKeys.Count);

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				QuatKey k = sourceKeys[i];
				k.Value = Quaternion.Normalize(
					Quaternion.Multiply(k.Value, inverseReference));
				keys.Add(k);
			}

			var curve = new QuatCurve { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			return curve;
		}

		private static FloatCurveT MakeAdditiveFloat(FloatCurveT source, float referenceTime)
		{
			float reference = CurveEvaluator.Evaluate(source, referenceTime);

			List<FloatKey> sourceKeys = source.MutableKeys;

			var keys = new List<FloatKey>(sourceKeys.Count);

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				FloatKey k = sourceKeys[i];
				k.Value = k.Value - reference;
				keys.Add(k);
			}

			var curve = new FloatCurveT { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			return curve;
		}

		/// <summary>
		/// Extracts the time range [<paramref name="t0"/>,
		/// <paramref name="t1"/>] of <paramref name="clip"/> into a new
		/// clip starting at time 0. Keys strictly inside the range keep
		/// their values/modes and are shifted by −<paramref name="t0"/>;
		/// boundary keys are inserted at 0 and at <c>t1 − t0</c> with the
		/// evaluated values at the range edges (Flat tangents), so the
		/// extracted range edges are exact. Events inside the range are
		/// shifted likewise. Additive flags are copied unchanged.
		/// </summary>
		public static AnimationClipData ExtractRange(
			AnimationClipData clip,
			float t0,
			float t1,
			string newName)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (t1 <= t0)
			{
				throw new ArgumentException(
					"The range end must be greater than the range start.",
					nameof(t1));
			}

			AnimationChannel[] sourceChannels = clip.Channels;

			var channels = new AnimationChannel[sourceChannels.Length];

			for (int i = 0; i < sourceChannels.Length; i++)
			{
				AnimationChannel source = sourceChannels[i];

				if (source == null)
				{
					continue;
				}

				channels[i] = new AnimationChannel
				{
					Binding = source.Binding,
					Enabled = source.Enabled,
					Vec3 = source.Vec3 != null
						? ExtractVec3(source.Vec3, t0, t1)
						: null,
					Quat = source.Quat != null
						? ExtractQuat(source.Quat, t0, t1)
						: null,
					Float = source.Float != null
						? ExtractFloat(source.Float, t0, t1)
						: null,
				};
			}

			return new AnimationClipData
			{
				Name = newName,
				FrameRate = clip.FrameRate,
				Duration = t1 - t0,
				Wrap = clip.Wrap,
				Channels = channels,
				Events = ExtractEvents(clip.Events, t0, t1),
				IsAdditive = clip.IsAdditive,
				AdditiveReferenceTime = clip.AdditiveReferenceTime,
			};
		}

		private static ClipEvent[] ExtractEvents(ClipEvent[] source, float t0, float t1)
		{
			var events = new List<ClipEvent>(source.Length);

			for (int i = 0; i < source.Length; i++)
			{
				ClipEvent clipEvent = source[i];

				if (clipEvent.Time >= t0 && clipEvent.Time <= t1)
				{
					events.Add(new ClipEvent(
						clipEvent.Time - t0,
						clipEvent.Id,
						clipEvent.FloatParam,
						clipEvent.StringParam));
				}
			}

			return events.ToArray();
		}

		private static Vec3Curve ExtractVec3(Vec3Curve source, float t0, float t1)
		{
			List<Vec3Key> sourceKeys = source.MutableKeys;

			var keys = new List<Vec3Key>(sourceKeys.Count + 2);

			keys.Add(new Vec3Key(
				0f,
				CurveEvaluator.Evaluate(source, t0),
				Vector3.Zero,
				Vector3.Zero,
				ETangentMode.Flat));

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				Vec3Key k = sourceKeys[i];

				if (k.Time <= t0 + NumericsHelpers.EPSILON
					|| k.Time >= t1 - NumericsHelpers.EPSILON)
				{
					continue;
				}

				k.Time = k.Time - t0;

				keys.Add(k);
			}

			keys.Add(new Vec3Key(
				t1 - t0,
				CurveEvaluator.Evaluate(source, t1),
				Vector3.Zero,
				Vector3.Zero,
				ETangentMode.Flat));

			var curve = new Vec3Curve { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			return curve;
		}

		private static QuatCurve ExtractQuat(QuatCurve source, float t0, float t1)
		{
			List<QuatKey> sourceKeys = source.MutableKeys;

			var keys = new List<QuatKey>(sourceKeys.Count + 2);

			keys.Add(new QuatKey(
				0f,
				CurveEvaluator.Evaluate(source, t0),
				ETangentMode.Flat));

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				QuatKey k = sourceKeys[i];

				if (k.Time <= t0 + NumericsHelpers.EPSILON
					|| k.Time >= t1 - NumericsHelpers.EPSILON)
				{
					continue;
				}

				k.Time = k.Time - t0;

				keys.Add(k);
			}

			keys.Add(new QuatKey(
				t1 - t0,
				CurveEvaluator.Evaluate(source, t1),
				ETangentMode.Flat));

			var curve = new QuatCurve { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			return curve;
		}

		private static FloatCurveT ExtractFloat(FloatCurveT source, float t0, float t1)
		{
			List<FloatKey> sourceKeys = source.MutableKeys;

			var keys = new List<FloatKey>(sourceKeys.Count + 2);

			keys.Add(new FloatKey(
				0f,
				CurveEvaluator.Evaluate(source, t0),
				0f,
				0f,
				ETangentMode.Flat));

			for (int i = 0; i < sourceKeys.Count; i++)
			{
				FloatKey k = sourceKeys[i];

				if (k.Time <= t0 + NumericsHelpers.EPSILON
					|| k.Time >= t1 - NumericsHelpers.EPSILON)
				{
					continue;
				}

				k.Time = k.Time - t0;

				keys.Add(k);
			}

			keys.Add(new FloatKey(
				t1 - t0,
				CurveEvaluator.Evaluate(source, t1),
				0f,
				0f,
				ETangentMode.Flat));

			var curve = new FloatCurveT { Wrap = source.Wrap };

			curve.ReplaceAll(keys);

			return curve;
		}
	}
}
