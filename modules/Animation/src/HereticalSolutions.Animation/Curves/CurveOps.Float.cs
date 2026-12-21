using System;
using System.Collections.Generic;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Bulk editing and processing operations for <see cref="FloatCurveT"/>.
	/// </summary>
	public static partial class CurveOps
	{
		/// <summary>
		/// Adds <paramref name="delta"/> to the values of the selected keys.
		/// </summary>
		public static void TranslateKeys(
			FloatCurveT curve,
			int[] keys,
			float delta)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (keys == null)
			{
				throw new ArgumentNullException(nameof(keys));
			}

			List<FloatKey> storage = curve.MutableKeys;

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				FloatKey k = storage[index];
				k.Value += delta;
				storage[index] = k;
			}

			TangentSolver.ResolveAll(storage);
		}

		/// <summary>
		/// Scales selected key times about <paramref name="pivotTime"/> by
		/// <paramref name="timeScale"/> and multiplies their values by
		/// <paramref name="valueScale"/>. Selected keys are removed and
		/// re-added (in descending index order) so the list stays sorted;
		/// their relative order is preserved.
		/// </summary>
		public static void ScaleKeysAbout(
			FloatCurveT curve,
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

			List<FloatKey> storage = curve.MutableKeys;

			var snapshots = new List<FloatKey>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				snapshots.Add(storage[index]);
			}

			for (int i = 0; i < snapshots.Count; i++)
			{
				FloatKey k = snapshots[i];
				k.Time = pivotTime + (k.Time - pivotTime) * timeScale;
				k.Value *= valueScale;
				snapshots[i] = k;
			}

			snapshots.Sort((a, b) => a.Time.CompareTo(b.Time));

			var ordered = DistinctOrderedIndices(keys);

			for (int i = ordered.Count - 1; i >= 0; i--)
			{
				curve.RemoveKey(ordered[i]);
			}

			foreach (FloatKey k in snapshots)
			{
				curve.AddKey(k);
			}
		}

		/// <summary>
		/// Remaps keys inside [t0, t1] linearly into [newT0, newT1]; keys
		/// after t1 shift by (newT1 − t1); keys before t0 are unchanged.
		/// Stored tangent slopes of moved interior keys are divided by the
		/// segment stretch factor (dt_new / dt_old) so the interpolated
		/// shape is preserved under the warp (eval(warped, mappedT) ==
		/// eval(original, t)).
		/// </summary>
		/// <remarks>
		/// Boundary keys bridge into unwarped segments; their slopes are
		/// kept so the outer half-segments stay unchanged, and Auto/Linear
		/// tangents are re-solved afterwards. For Auto/Linear curves the
		/// boundary-adjacent warped half-segments therefore trade exact
		/// shape preservation for outer-segment preservation (a Hermite
		/// boundary tangent cannot keep both neighbors exact at once).
		/// </remarks>
		public static void WarpRange(
			FloatCurveT curve,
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

			List<FloatKey> storage = curve.MutableKeys;

			float stretch = (dtOld > NumericsHelpers.EPSILON)
				? dtNew / dtOld
				: 1f;

			float tailShift = newT1 - t1;

			var result = new List<FloatKey>(storage.Count);

			for (int i = 0; i < storage.Count; i++)
			{
				FloatKey k = storage[i];

				if (k.Time < t0)
				{
					result.Add(k);

					continue;
				}

				float newTime;

				if (k.Time <= t1)
				{
					float u = (dtOld > NumericsHelpers.EPSILON)
						? (k.Time - t0) / dtOld
						: 0f;

					newTime = newT0 + u * dtNew;

					// Slopes are value/sec: dividing by the stretch factor
					// keeps the Hermite shape invariant under the warp.
					// Only interior keys bridge two warped segments;
					// boundary keys bridge into unwarped segments, where
					// their stored slopes stay valid (Auto/Linear keys are
					// re-solved by ReplaceAll anyway).
					bool interior =
						k.Time > t0 + NumericsHelpers.EPSILON
						&& k.Time < t1 - NumericsHelpers.EPSILON;

					if (interior)
					{
						k.InTangent /= stretch;
						k.OutTangent /= stretch;
					}
				}
				else
				{
					newTime = k.Time + tailShift;
				}

				k.Time = newTime;

				result.Add(k);
			}

			curve.ReplaceAll(result);
		}

		/// <summary>
		/// Blends each selected key's value toward the average of its
		/// immediate neighbours by <paramref name="strength"/> ∈ [0, 1]
		/// (0 = unchanged, 1 = exactly the neighbour average). Neighbours
		/// are taken from the curve's current (unmodified) state.
		/// </summary>
		public static void Smooth(
			FloatCurveT curve,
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

			List<FloatKey> storage = curve.MutableKeys;

			float amount = NumericsHelpers.Clamp01(strength);

			var targets = new List<(int Index, float Value)>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				if (index <= 0 || index >= storage.Count - 1)
				{
					continue;
				}

				float average =
					(storage[index - 1].Value + storage[index + 1].Value) * 0.5f;

				float value = storage[index].Value
					+ (average - storage[index].Value) * amount;

				targets.Add((index, value));
			}

			foreach (var (index, value) in targets)
			{
				FloatKey k = storage[index];
				k.Value = value;
				storage[index] = k;
			}

			TangentSolver.ResolveAll(storage);
		}

		/// <summary>
		/// Greedy reduction: repeatedly removes the key whose removal least
		/// increases the maximum evaluation error (measured against the
		/// original curve at ~32 samples per original segment), while the
		/// error stays within <paramref name="tolerance"/>.
		/// </summary>
		/// <returns>
		/// The fraction of keys removed (0 when nothing was removed).
		/// </returns>
		public static float Reduce(FloatCurveT curve, float tolerance)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<FloatKey> storage = curve.MutableKeys;

			int originalCount = storage.Count;

			if (originalCount <= 2)
			{
				return 0f;
			}

			// Dense reference sampling of the original curve.
			var sampleTimes = new List<float>();
			var sampleValues = new List<float>();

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

				// Endpoint removal is never considered: it would shrink the
				// time range.
				for (int i = 1; i < storage.Count - 1; i++)
				{
					FloatKey removedKey = storage[i];

					storage.RemoveAt(i);

					TangentSolver.ResolveRange(storage, i - 1, i);

					float error = MaxSampleError(curve, sampleTimes, sampleValues);

					if (error < bestError)
					{
						bestError = error;
						bestIndex = i;
					}

					// Restore.
					storage.Insert(i, removedKey);

					TangentSolver.ResolveRange(storage, i - 1, i + 1);
				}

				if (bestIndex < 0 || bestError > tolerance)
				{
					break;
				}

				storage.RemoveAt(bestIndex);

				TangentSolver.ResolveRange(storage, bestIndex - 1, bestIndex);

				removed++;
			}

			return (float)removed / originalCount;
		}

		/// <summary>
		/// Replaces the curve with uniform keys at
		/// <paramref name="frameRate"/> frames per second, sampled from the
		/// original curve over [StartTime, EndTime]. The resulting tangents
		/// are linear (key-to-key slopes), so the resampled curve
		/// approximates the original by piecewise-linear segments at the
		/// frame interval.
		/// </summary>
		public static void Resample(FloatCurveT curve, float frameRate)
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

			List<FloatKey> storage = curve.MutableKeys;

			if (storage.Count == 0)
			{
				return;
			}

			float start = curve.StartTime;
			float end = curve.EndTime;

			float step = 1f / frameRate;

			var newKeys = new List<FloatKey>();

			if (end - start <= NumericsHelpers.EPSILON)
			{
				newKeys.Add(new FloatKey(
					start,
					CurveEvaluator.Evaluate(curve, start),
					0f,
					0f,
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

					newKeys.Add(new FloatKey(
						t,
						CurveEvaluator.Evaluate(curve, t),
						0f,
						0f,
						ETangentMode.Linear));
				}

				// Guarantee the exact end time is keyed.
				if (newKeys[newKeys.Count - 1].Time < end - NumericsHelpers.EPSILON)
				{
					newKeys.Add(new FloatKey(
						end,
						CurveEvaluator.Evaluate(curve, end),
						0f,
						0f,
						ETangentMode.Linear));
				}
			}

			curve.ReplaceAll(newKeys);
		}

		/// <summary>
		/// Unmasked merge: blends the values of the two curves' keys toward
		/// <paramref name="b"/> by <paramref name="bWeight"/> at the union
		/// of both curves' key times (each curve evaluated at times where it
		/// has no key). Modes and wrap follow <paramref name="a"/>. Masked
		/// merge requires the channel layer (<c>ClipBlender</c>).
		/// </summary>
		public static FloatCurveT Merge(
			FloatCurveT a,
			FloatCurveT b,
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

			var merged = new FloatCurveT { Wrap = a.Wrap };

			foreach (FloatKey k in a.MutableKeys)
			{
				float value = NumericsHelpers.LerpUnclamped(
					k.Value,
					CurveEvaluator.Evaluate(b, k.Time),
					amount);

				merged.AddKey(new FloatKey(
					k.Time, value, k.InTangent, k.OutTangent, k.Mode));
			}

			foreach (FloatKey k in b.MutableKeys)
			{
				if (ContainsTime(a.MutableKeys, k.Time))
				{
					continue;
				}

				float value = NumericsHelpers.LerpUnclamped(
					CurveEvaluator.Evaluate(a, k.Time),
					k.Value,
					amount);

				merged.AddKey(FloatKey.Auto(k.Time, value));
			}

			return merged;
		}

		private static float MaxSampleError(
			FloatCurveT curve,
			List<float> sampleTimes,
			List<float> sampleValues)
		{
			float max = 0f;

			for (int i = 0; i < sampleTimes.Count; i++)
			{
				float error = MathF.Abs(
					CurveEvaluator.Evaluate(curve, sampleTimes[i]) - sampleValues[i]);

				if (error > max)
				{
					max = error;
				}
			}

			return max;
		}

		private static void ValidateIndex(List<FloatKey> keys, int index)
		{
			if ((uint)index >= (uint)keys.Count)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					$"Key index {index} is out of range (KeyCount {keys.Count}).");
			}
		}

		private static bool ContainsTime(List<FloatKey> keys, float time)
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

		/// <summary>
		/// Returns the given indices ascending with duplicates removed.
		/// </summary>
		private static List<int> DistinctOrderedIndices(int[] keys)
		{
			var result = new List<int>(keys);

			result.Sort();

			int write = 0;

			for (int read = 1; read < result.Count; read++)
			{
				if (result[read] != result[write])
				{
					write++;
					result[write] = result[read];
				}
			}

			if (write + 1 < result.Count)
			{
				result.RemoveRange(write + 1, result.Count - write - 1);
			}

			return result;
		}
	}
}
