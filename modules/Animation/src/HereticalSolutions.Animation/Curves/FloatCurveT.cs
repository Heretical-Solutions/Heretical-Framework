using System;
using System.Collections.Generic;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Scalar Hermite animation curve over absolute time in seconds.
	/// Keys are kept sorted by ascending time. Tangents are stored as
	/// slopes (value per second); the evaluator multiplies them by the
	/// segment duration.
	/// </summary>
	/// <remarks>
	/// After every structural operation (add / remove / move-time /
	/// set-key / bulk replace) the non-<see cref="ETangentMode.Free"/>
	/// tangents of the affected keys and their immediate neighbours are
	/// re-solved. Key indices are invalidated by structural operations —
	/// see <see cref="ICurve{TKey}"/>.
	/// </remarks>
	public sealed class FloatCurveT : ICurve<FloatKey>
	{
		private readonly List<FloatKey> _keys = new List<FloatKey>();

		private ECurveWrap _wrap = ECurveWrap.Clamp;

		/// <inheritdoc/>
		public ECurveWrap Wrap
		{
			get => _wrap;
			set => _wrap = value;
		}

		/// <inheritdoc/>
		public int KeyCount
		{
			get => _keys.Count;
		}

		/// <inheritdoc/>
		public float StartTime
		{
			get => _keys.Count > 0 ? _keys[0].Time : 0f;
		}

		/// <inheritdoc/>
		public float EndTime
		{
			get => _keys.Count > 0 ? _keys[_keys.Count - 1].Time : 0f;
		}

		/// <inheritdoc/>
		public int AddKey(FloatKey key)
		{
			int index = FindInsertIndex(key.Time);

			_keys.Insert(index, key);

			TangentSolver.ResolveAround(_keys, index);

			return index;
		}

		/// <inheritdoc/>
		public void RemoveKey(int index)
		{
			ValidateIndex(index);

			_keys.RemoveAt(index);

			int from = global::System.Math.Max(index - 1, 0);

			TangentSolver.ResolveRange(_keys, from, _keys.Count - 1);
		}

		/// <inheritdoc/>
		public int MoveKeyTime(int index, float newTime)
		{
			ValidateIndex(index);

			FloatKey key = _keys[index];
			key.Time = newTime;

			_keys.RemoveAt(index);

			int newIndex = FindInsertIndex(newTime);

			_keys.Insert(newIndex, key);

			TangentSolver.ResolveRange(
				_keys,
				global::System.Math.Min(index, newIndex) - 1,
				global::System.Math.Max(index, newIndex) + 1);

			return newIndex;
		}

		/// <inheritdoc/>
		public FloatKey GetKey(int index)
		{
			ValidateIndex(index);

			return _keys[index];
		}

		/// <inheritdoc/>
		public void SetKey(int index, FloatKey key)
		{
			ValidateIndex(index);

			if (key.Time != _keys[index].Time)
			{
				MoveKeyTime(index, key.Time);

				// The key moved; re-acquire its index and replace the rest.
				index = FindKeyIndex(key.Time);

				FloatKey moved = _keys[index];
				moved.Value = key.Value;
				moved.InTangent = key.InTangent;
				moved.OutTangent = key.OutTangent;
				moved.Mode = key.Mode;

				_keys[index] = moved;

				TangentSolver.ResolveAround(_keys, index);

				return;
			}

			_keys[index] = key;

			TangentSolver.ResolveAround(_keys, index);
		}

		/// <summary>
		/// Upper-bound insert position: the first slot whose existing key
		/// time is greater than <paramref name="time"/> (stable for equal
		/// times). Runs before the target key is inserted.
		/// </summary>
		internal int FindInsertIndex(float time)
		{
			int lo = 0;
			int hi = _keys.Count;

			while (lo < hi)
			{
				int mid = (lo + hi) >> 1;

				if (_keys[mid].Time <= time)
				{
					lo = mid + 1;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		/// <summary>
		/// Replaces the whole key list and re-solves all tangents. The list
		/// must already be sorted by ascending time. Used by bulk ops.
		/// </summary>
		internal void ReplaceAll(List<FloatKey> keys)
		{
			_keys.Clear();
			_keys.AddRange(keys);

			TangentSolver.ResolveAll(_keys);
		}

		/// <summary>
		/// Direct mutable storage access for bulk ops
		/// (<see cref="CurveOps"/>); callers must re-solve tangents
		/// afterwards via <see cref="ReplaceAll"/>.
		/// </summary>
		internal List<FloatKey> MutableKeys
		{
			get => _keys;
		}

		private int FindKeyIndex(float time)
		{
			for (int i = 0; i < _keys.Count; i++)
			{
				if (_keys[i].Time == time)
				{
					return i;
				}
			}

			throw new InvalidOperationException(
				"Key time not found after re-sort — this is a bug.");
		}

		private void ValidateIndex(int index)
		{
			if ((uint)index >= (uint)_keys.Count)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					$"Index {index} is out of range (KeyCount {_keys.Count}).");
			}
		}
	}
}
