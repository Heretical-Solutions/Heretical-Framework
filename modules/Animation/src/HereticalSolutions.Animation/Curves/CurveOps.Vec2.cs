using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Bulk editing and processing operations for <see cref="Vec2Curve"/>.
	/// </summary>
	public static partial class CurveOps
	{
		/// <summary>
		/// Adds <paramref name="delta"/> to the values of the selected keys
		/// (component-wise).
		/// </summary>
		public static void TranslateKeys(
			Vec2Curve curve,
			int[] keys,
			Vector2 delta)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			if (keys == null)
			{
				throw new ArgumentNullException(nameof(keys));
			}

			List<Vec2Key> storage = curve.MutableKeys;

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				Vec2Key k = storage[index];
				k.Value += delta;
				storage[index] = k;
			}

			TangentSolver.ResolveAll(storage);
		}

		/// <summary>
		/// Scales selected key times about <paramref name="pivotTime"/> by
		/// <paramref name="timeScale"/> and multiplies their values by
		/// <paramref name="valueScale"/> (component-wise). Selected keys are
		/// removed and re-added so the list stays sorted; their relative
		/// order is preserved.
		/// </summary>
		public static void ScaleKeysAbout(
			Vec2Curve curve,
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

			List<Vec2Key> storage = curve.MutableKeys;

			var snapshots = new List<Vec2Key>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				snapshots.Add(storage[index]);
			}

			for (int i = 0; i < snapshots.Count; i++)
			{
				Vec2Key k = snapshots[i];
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

			foreach (Vec2Key k in snapshots)
			{
				curve.AddKey(k);
			}
		}

		/// <summary>
		/// Remaps keys inside [t0, t1] linearly into [newT0, newT1]; keys
		/// after t1 shift by (newT1 − t1); keys before t0 are unchanged.
		/// Stored tangent slopes of moved keys are divided by the segment
		/// stretch factor (dt_new / dt_old) so the interpolated shape is
		/// preserved under the warp.
		/// </summary>
		public static void WarpRange(
			Vec2Curve curve,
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

			List<Vec2Key> storage = curve.MutableKeys;

			float stretch = (dtOld > NumericsHelpers.EPSILON)
				? dtNew / dtOld
				: 1f;

			float tailShift = newT1 - t1;

			var result = new List<Vec2Key>(storage.Count);

			for (int i = 0; i < storage.Count; i++)
			{
				Vec2Key k = storage[i];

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
		/// (component-wise). Neighbours are taken from the curve's current
		/// (unmodified) state.
		/// </summary>
		public static void Smooth(
			Vec2Curve curve,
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

			List<Vec2Key> storage = curve.MutableKeys;

			float amount = NumericsHelpers.Clamp01(strength);

			var targets = new List<(int Index, Vector2 Value)>(keys.Length);

			foreach (int index in keys)
			{
				ValidateIndex(storage, index);

				if (index <= 0 || index >= storage.Count - 1)
				{
					continue;
				}

				Vector2 average =
					(storage[index - 1].Value + storage[index + 1].Value) * 0.5f;

				Vector2 value = storage[index].Value
					+ (average - storage[index].Value) * amount;

				targets.Add((index, value));
			}

			foreach (var (index, value) in targets)
			{
				Vec2Key k = storage[index];
				k.Value = value;
				storage[index] = k;
			}

			TangentSolver.ResolveAll(storage);
		}

		/// <summary>
		/// Greedy reduction: repeatedly removes the key whose removal least
		/// increases the maximum evaluation error (Euclidean distance,
		/// measured against the original curve at ~32 samples per original
		/// segment), while the error stays within <paramref name="tolerance"/>.
		/// </summary>
		/// <returns>
		/// The fraction of keys removed (0 when nothing was removed).
		/// </returns>
		public static float Reduce(Vec2Curve curve, float tolerance)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<Vec2Key> storage = curve.MutableKeys;

			int originalCount = storage.Count;

			if (originalCount <= 2)
			{
				return 0f;
			}

			var sampleTimes = new List<float>();
			var sampleValues = new List<Vector2>();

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
					Vec2Key removedKey = storage[i];

					storage.RemoveAt(i);

					TangentSolver.ResolveRange(storage, i - 1, i);

					float error = MaxSampleError(curve, sampleTimes, sampleValues);

					if (error < bestError)
					{
						bestError = error;
						bestIndex = i;
					}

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
		public static void Resample(Vec2Curve curve, float frameRate)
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

			List<Vec2Key> storage = curve.MutableKeys;

			if (storage.Count == 0)
			{
				return;
			}

			float start = curve.StartTime;
			float end = curve.EndTime;

			float step = 1f / frameRate;

			var newKeys = new List<Vec2Key>();

			if (end - start <= NumericsHelpers.EPSILON)
			{
				newKeys.Add(new Vec2Key(
					start,
					CurveEvaluator.Evaluate(curve, start),
					Vector2.Zero,
					Vector2.Zero,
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

					newKeys.Add(new Vec2Key(
						t,
						CurveEvaluator.Evaluate(curve, t),
						Vector2.Zero,
						Vector2.Zero,
						ETangentMode.Linear));
				}

				if (newKeys[newKeys.Count - 1].Time < end - NumericsHelpers.EPSILON)
				{
					newKeys.Add(new Vec2Key(
						end,
						CurveEvaluator.Evaluate(curve, end),
						Vector2.Zero,
						Vector2.Zero,
						ETangentMode.Linear));
				}
			}

			curve.ReplaceAll(newKeys);
		}

		/// <summary>
		/// Unmasked merge: blends the values of the two curves' keys toward
		/// <paramref name="b"/> by <paramref name="bWeight"/> at the union
		/// of both curves' key times. Modes and wrap follow
		/// <paramref name="a"/>. Masked merge requires the channel layer
		/// (<c>ClipBlender</c>).
		/// </summary>
		public static Vec2Curve Merge(
			Vec2Curve a,
			Vec2Curve b,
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

			var merged = new Vec2Curve { Wrap = a.Wrap };

			foreach (Vec2Key k in a.MutableKeys)
			{
				Vector2 value = k.Value
					+ (CurveEvaluator.Evaluate(b, k.Time) - k.Value) * amount;

				merged.AddKey(new Vec2Key(
					k.Time, value, k.InTangent, k.OutTangent, k.Mode));
			}

			foreach (Vec2Key k in b.MutableKeys)
			{
				if (ContainsTime(a.MutableKeys, k.Time))
				{
					continue;
				}

				Vector2 value = CurveEvaluator.Evaluate(a, k.Time)
					+ (k.Value - CurveEvaluator.Evaluate(a, k.Time)) * amount;

				merged.AddKey(Vec2Key.Auto(k.Time, value));
			}

			return merged;
		}

		private static float MaxSampleError(
			Vec2Curve curve,
			List<float> sampleTimes,
			List<Vector2> sampleValues)
		{
			float max = 0f;

			for (int i = 0; i < sampleTimes.Count; i++)
			{
				float error = (
					CurveEvaluator.Evaluate(curve, sampleTimes[i]) - sampleValues[i])
					.Length();

				if (error > max)
				{
					max = error;
				}
			}

			return max;
		}

		private static void ValidateIndex(List<Vec2Key> keys, int index)
		{
			if ((uint)index >= (uint)keys.Count)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					$"Key index {index} is out of range (KeyCount {keys.Count}).");
			}
		}

		private static bool ContainsTime(List<Vec2Key> keys, float time)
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
