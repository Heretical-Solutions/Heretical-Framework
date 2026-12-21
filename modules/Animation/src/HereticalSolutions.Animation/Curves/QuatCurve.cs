using System;
using System.Collections.Generic;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Rotation animation curve over absolute time in seconds. Keys are
	/// kept sorted by ascending time. Evaluation is nlerp between
	/// sign-unrolled keys — call
	/// <see cref="CurveContinuity.EnforceQuaternionNeighborhood"/> after
	/// authoring to bake the sign-unroll invariant (the evaluator also
	/// corrects stray signs defensively).
	/// </summary>
	/// <remarks>
	/// Key indices are invalidated by structural operations — see
	/// <see cref="ICurve{TKey}"/>. Quat keys carry no tangents, so no
	/// tangent solving runs on structural edits.
	/// </remarks>
	public sealed class QuatCurve : ICurve<QuatKey>
	{
		private readonly List<QuatKey> _keys = new List<QuatKey>();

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
		public int AddKey(QuatKey key)
		{
			int index = FindInsertIndex(key.Time);

			_keys.Insert(index, key);

			return index;
		}

		/// <inheritdoc/>
		public void RemoveKey(int index)
		{
			ValidateIndex(index);

			_keys.RemoveAt(index);
		}

		/// <inheritdoc/>
		public int MoveKeyTime(int index, float newTime)
		{
			ValidateIndex(index);

			QuatKey key = _keys[index];
			key.Time = newTime;

			_keys.RemoveAt(index);

			int newIndex = FindInsertIndex(newTime);

			_keys.Insert(newIndex, key);

			return newIndex;
		}

		/// <inheritdoc/>
		public QuatKey GetKey(int index)
		{
			ValidateIndex(index);

			return _keys[index];
		}

		/// <inheritdoc/>
		public void SetKey(int index, QuatKey key)
		{
			ValidateIndex(index);

			if (key.Time != _keys[index].Time)
			{
				MoveKeyTime(index, key.Time);

				index = FindKeyIndex(key.Time);

				QuatKey moved = _keys[index];
				moved.Value = key.Value;
				moved.Mode = key.Mode;

				_keys[index] = moved;

				return;
			}

			_keys[index] = key;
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
		/// Replaces the whole key list. The list must already be sorted by
		/// ascending time. Used by bulk ops. Does not enforce the
		/// sign-unroll invariant — callers should run
		/// <see cref="CurveContinuity.EnforceQuaternionNeighborhood"/>
		/// afterwards.
		/// </summary>
		internal void ReplaceAll(List<QuatKey> keys)
		{
			_keys.Clear();
			_keys.AddRange(keys);
		}

		/// <summary>
		/// Direct mutable storage access for bulk ops
		/// (<see cref="CurveOps"/>); callers must re-apply sortedness and
		/// continuity afterwards via <see cref="ReplaceAll"/>.
		/// </summary>
		internal List<QuatKey> MutableKeys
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
