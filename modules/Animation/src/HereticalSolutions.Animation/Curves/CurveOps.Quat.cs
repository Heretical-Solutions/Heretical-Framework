using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Bulk editing and processing operations for <see cref="QuatCurve"/>.
	/// Operations that mutate rotation values enforce quaternion hemisphere
	/// continuity (<see cref="CurveContinuity.EnforceQuaternionNeighborhood"/>)
	/// afterwards.
	/// </summary>
	public static partial class CurveOps
	{
		/// <summary>
		/// Premultiplies the values of the selected keys by the
		/// <paramref name="delta"/> rotation (value' = delta · value).
		/// </summary>
		public static void TranslateKeys(
			QuatCurve curve,
			int[] keys,
			Quaternion delta)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (keys == null)
			{
				throw new ArgumentNullException(nameof(keys));
			}

			Quaternion normalizedDelta = Quaternion.Normalize(delta);

			List<QuatKey> storage = curve.MutableKeys;

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				QuatKey k = storage[index];
				k.Value = Quaternion.Normalize(
					Quaternion.Multiply(normalizedDelta, k.Value));
				storage[index] = k;
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);
		}

		/// <summary>
		/// Scales selected key times about <paramref name="pivotTime"/> by
		/// <paramref name="timeScale"/> and raises their rotations toward
		/// identity by <paramref name="valueScale"/> via slerp
		/// (<c>valueScale 0 = identity, 1 = unchanged</c>). Selected keys
		/// are removed and re-added so the list stays sorted; their
		/// relative order is preserved.
		/// </summary>
		public static void ScaleKeysAbout(
			QuatCurve curve,
			int[] keys,
			float pivotTime,
			float timeScale,
			float valueScale)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (keys == null)
			{
				throw new ArgumentNullException(nameof(keys));
			}

			List<QuatKey> storage = curve.MutableKeys;

			var snapshots = new List<QuatKey>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				snapshots.Add(storage[index]);
			}

			for (int i = 0; i < snapshots.Count; i++)
			{
				QuatKey k = snapshots[i];
				k.Time = pivotTime + (k.Time - pivotTime) * timeScale;
				k.Value = Quaternion.Slerp(
					Quaternion.Identity,
					k.Value,
					valueScale);
				snapshots[i] = k;
			}

			snapshots.Sort((a, b) => a.Time.CompareTo(b.Time));

			var ordered = DistinctOrderedIndices(keys);

			for (int i = ordered.Count - 1; i >= 0; i--)
			{
				curve.RemoveKey(ordered[i]);
			}

			foreach (QuatKey k in snapshots)
			{
				curve.AddKey(k);
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);
		}

		/// <summary>
		/// Remaps keys inside [t0, t1] linearly into [newT0, newT1]; keys
		/// after t1 shift by (newT1 − t1); keys before t0 are unchanged.
		/// Values are untouched (quat curves carry no tangents).
		/// </summary>
		public static void WarpRange(
			QuatCurve curve,
			float t0,
			float t1,
			float newT0,
			float newT1)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float dtOld = t1 - t0;
			float dtNew = newT1 - newT0;

			if (dtNew <= NumericsHelpers.EPSILON)
			{
				throw new ArgumentException(
					"The new range must have positive duration.",
					nameof(newT1));
			}

			List<QuatKey> storage = curve.MutableKeys;

			float tailShift = newT1 - t1;

			var result = new List<QuatKey>(storage.Count);

			for (int i = 0; i < storage.Count; i++)
			{
				QuatKey k = storage[i];

				if (k.Time < t0)
				{
					result.Add(k);

					continue;
				}

				if (k.Time <= t1)
				{
					float u = (dtOld > NumericsHelpers.EPSILON)
						? (k.Time - t0) / dtOld
						: 0f;

					k.Time = newT0 + u * dtNew;
				}
				else
				{
					k.Time = k.Time + tailShift;
				}

				result.Add(k);
			}

			curve.ReplaceAll(result);
		}

		/// <summary>
		/// Blends each selected key's rotation toward the average of its
		/// immediate neighbours by <paramref name="strength"/> ∈ [0, 1].
		/// The neighbour average is computed via two shortest-path slerps
		/// (slerp(slerp(prev, next, 0.5), cur, 0.5)); neighbours are taken
		/// from the curve's current (unmodified) state.
		/// </summary>
		public static void Smooth(
			QuatCurve curve,
			int[] keys,
			float strength)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (keys == null)
			{
				throw new ArgumentNullException(nameof(keys));
			}

			List<QuatKey> storage = curve.MutableKeys;

			float amount = NumericsHelpers.Clamp01(strength);

			var targets = new List<(int Index, Quaternion Value)>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				if (index <= 0 || index >= storage.Count - 1)
				{
					continue;
				}

				Quaternion prev = Shortest(storage[index].Value, storage[index - 1].Value);
				Quaternion next = Shortest(storage[index].Value, storage[index + 1].Value);

				Quaternion average = Quaternion.Slerp(
					Quaternion.Slerp(prev, next, 0.5f),
					storage[index].Value,
					0.5f);

				Quaternion value = Quaternion.Normalize(
					Quaternion.Slerp(storage[index].Value, average, amount));

				targets.Add((index, value));
			}

			foreach (var (index, value) in targets)
			{
				QuatKey k = storage[index];
				k.Value = value;
				storage[index] = k;
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);
		}

		/// <summary>
		/// Greedy reduction: repeatedly removes the key whose removal least
		/// increases the maximum evaluation error (angular distance in
		/// radians, measured against the original curve at ~32 samples per
		/// original segment), while the error stays within
		/// <paramref name="tolerance"/>.
		/// </summary>
		/// <returns>
		/// The fraction of keys removed (0 when nothing was removed).
		/// </returns>
		public static float Reduce(QuatCurve curve, float tolerance)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<QuatKey> storage = curve.MutableKeys;

			int originalCount = storage.Count;

			if (originalCount <= 2)
			{
				return 0f;
			}

			var sampleTimes = new List<float>();
			var sampleValues = new List<Quaternion>();

			for (int i = 0; i < originalCount - 1; i++)
			{
				float segStart = storage[i].Time;
				float segEnd = storage[i + 1].Time;

				for (int s = 0; s < REDUCE_SAMPLES_PER_SEGMENT; s++)
				{
					float u = (float)s / REDUCE_SAMPLES_PER_SEGMENT;
					float t = segStart + (segEnd - segStart) * u;

					sampleTimes.Add(t);
					sampleValues.Add(CurveEvaluator.Evaluate(curve, t));
				}
			}

			sampleTimes.Add(storage[originalCount - 1].Time);
			sampleValues.Add(storage[originalCount - 1].Value);

			int removed = 0;

			while (storage.Count > 2)
			{
				int bestIndex = -1;
				float bestError = float.MaxValue;

				for (int i = 1; i < storage.Count - 1; i++)
				{
					QuatKey removedKey = storage[i];

					storage.RemoveAt(i);

					float error = MaxSampleError(curve, sampleTimes, sampleValues);

					if (error < bestError)
					{
						bestError = error;
						bestIndex = i;
					}

					storage.Insert(i, removedKey);
				}

				if (bestIndex < 0 || bestError > tolerance)
				{
					break;
				}

				storage.RemoveAt(bestIndex);

				removed++;
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			return (float)removed / originalCount;
		}

		/// <summary>
		/// Replaces the curve with uniform keys at
		/// <paramref name="frameRate"/> frames per second, sampled from the
		/// original curve over [StartTime, EndTime]. The resampled curve
		/// approximates the original by nlerp segments at the frame
		/// interval.
		/// </summary>
		public static void Resample(QuatCurve curve, float frameRate)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (frameRate <= 0f)
			{
				throw new ArgumentException(
					"Frame rate must be positive.",
					nameof(frameRate));
			}

			List<QuatKey> storage = curve.MutableKeys;

			if (storage.Count == 0)
			{
				return;
			}

			float start = curve.StartTime;
			float end = curve.EndTime;

			float step = 1f / frameRate;

			var newKeys = new List<QuatKey>();

			if (end - start <= NumericsHelpers.EPSILON)
			{
				newKeys.Add(new QuatKey(
					start,
					CurveEvaluator.Evaluate(curve, start),
					ETangentMode.Linear));
			}
			else
			{
				int intervals = (int)MathF.Floor((end - start) / step);

				for (int j = 0; j <= intervals; j++)
				{
					float t = start + step * j;

					if (t > end)
					{
						t = end;
					}

					newKeys.Add(new QuatKey(
						t,
						CurveEvaluator.Evaluate(curve, t),
						ETangentMode.Linear));
				}

				if (newKeys[newKeys.Count - 1].Time < end - NumericsHelpers.EPSILON)
				{
					newKeys.Add(new QuatKey(
						end,
						CurveEvaluator.Evaluate(curve, end),
						ETangentMode.Linear));
				}
			}

			curve.ReplaceAll(newKeys);

			CurveContinuity.EnforceQuaternionNeighborhood(curve);
		}

		/// <summary>
		/// Unmasked merge: blends the values of the two curves' keys toward
		/// <paramref name="b"/> by <paramref name="bWeight"/> (slerp) at the
		/// union of both curves' key times. Modes and wrap follow
		/// <paramref name="a"/>. Masked merge requires the channel layer
		/// (<c>ClipBlender</c>).
		/// </summary>
		public static QuatCurve Merge(
			QuatCurve a,
			QuatCurve b,
			float bWeight)
		{
			if (a == null)
			{
				throw new ArgumentNullException(nameof(a));
			}

			if (b == null)
			{
				throw new ArgumentNullException(nameof(b));
			}

			float amount = NumericsHelpers.Clamp01(bWeight);

			var merged = new QuatCurve { Wrap = a.Wrap };

			foreach (QuatKey k in a.MutableKeys)
			{
				Quaternion value = Quaternion.Normalize(Quaternion.Slerp(
					k.Value,
					CurveEvaluator.Evaluate(b, k.Time),
					amount));

				merged.AddKey(new QuatKey(k.Time, value, k.Mode));
			}

			foreach (QuatKey k in b.MutableKeys)
			{
				if (ContainsTime(a.MutableKeys, k.Time))
				{
					continue;
				}

				Quaternion value = Quaternion.Normalize(Quaternion.Slerp(
					CurveEvaluator.Evaluate(a, k.Time),
					k.Value,
					amount));

				merged.AddKey(QuatKey.Auto(k.Time, value));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(merged);

			return merged;
		}

		/// <summary>
		/// Returns <paramref name="q"/>, negated when it lies in the
		/// opposite hemisphere of <paramref name="reference"/>.
		/// </summary>
		private static Quaternion Shortest(Quaternion reference, Quaternion q)
		{
			if (Quaternion.Dot(reference, q) < 0f)
			{
				return new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
			}

			return q;
		}

		private static float MaxSampleError(
			QuatCurve curve,
			List<float> sampleTimes,
			List<Quaternion> sampleValues)
		{
			float max = 0f;

			for (int i = 0; i < sampleTimes.Count; i++)
			{
				float dot = Quaternion.Dot(
					CurveEvaluator.Evaluate(curve, sampleTimes[i]),
					sampleValues[i]);

				dot = NumericsHelpers.Clamp(MathF.Abs(dot), -1f, 1f);

				float error = 2f * MathF.Acos(dot);

				if (error > max)
				{
					max = error;
				}
			}

			return max;
		}

		private static void ValidateIndex(List<QuatKey> keys, int index)
		{
			if ((uint)index >= (uint)keys.Count)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					$"Key index {index} is out of range (KeyCount {keys.Count}).");
			}
		}

		private static bool ContainsTime(List<QuatKey> keys, float time)
		{
			for (int i = 0; i < keys.Count; i++)
			{
				if (keys[i].Time == time)
				{
					return true;
				}
			}

			return false;
		}
	}
}
