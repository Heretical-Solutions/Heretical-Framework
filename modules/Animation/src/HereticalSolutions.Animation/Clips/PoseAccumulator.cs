using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Scratch <see cref="IClipOutputSink"/> that stores the latest
	/// written value per binding in dictionaries, then replays them into
	/// another sink via <see cref="FlushTo"/>. Used by
	/// <see cref="ClipBlender"/> to accumulate a base pose before layers
	/// are applied.
	/// </summary>
	/// <remarks>
	/// <b>Allocation:</b> the internal dictionaries grow on first writes
	/// to previously unseen bindings. This is the documented scratch
	/// allocation of the sampling pipeline; reuse an instance via
	/// <see cref="Clear"/> to keep subsequent blends allocation-free.
	/// Custom properties are keyed by (targetId, property) tuple.
	/// </remarks>
	public sealed class PoseAccumulator : IClipOutputSink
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

		/// <summary>Read access to accumulated positions (per target id).</summary>
		public IReadOnlyDictionary<string, Vector3> Positions
		{
			get => _positions;
		}

		/// <summary>Read access to accumulated rotations (per target id).</summary>
		public IReadOnlyDictionary<string, Quaternion> Rotations
		{
			get => _rotations;
		}

		/// <summary>Read access to accumulated scales (per target id).</summary>
		public IReadOnlyDictionary<string, Vector3> Scales
		{
			get => _scales;
		}

		/// <summary>Read access to accumulated custom scalars.</summary>
		public IReadOnlyDictionary<(string TargetId, string Property), float> CustomFloats
		{
			get => _customFloats;
		}

		/// <summary>Read access to accumulated custom vectors.</summary>
		public IReadOnlyDictionary<(string TargetId, string Property), Vector3> CustomVec3s
		{
			get => _customVec3s;
		}

		/// <inheritdoc/>
		public void SetLocalPosition(string targetId, in Vector3 value)
		{
			_positions[targetId] = value;
		}

		/// <inheritdoc/>
		public void SetLocalRotation(string targetId, in Quaternion value)
		{
			_rotations[targetId] = value;
		}

		/// <inheritdoc/>
		public void SetLocalScale(string targetId, in Vector3 value)
		{
			_scales[targetId] = value;
		}

		/// <inheritdoc/>
		public void SetCustomFloat(string targetId, string property, float value)
		{
			_customFloats[(targetId, property)] = value;
		}

		/// <inheritdoc/>
		public void SetCustomVec3(string targetId, string property, in Vector3 value)
		{
			_customVec3s[(targetId, property)] = value;
		}

		/// <inheritdoc/>
		public bool TryGetLocalPosition(string targetId, out Vector3 value)
		{
			return _positions.TryGetValue(targetId, out value);
		}

		/// <inheritdoc/>
		public bool TryGetLocalRotation(string targetId, out Quaternion value)
		{
			return _rotations.TryGetValue(targetId, out value);
		}

		/// <inheritdoc/>
		public bool TryGetLocalScale(string targetId, out Vector3 value)
		{
			return _scales.TryGetValue(targetId, out value);
		}

		/// <inheritdoc/>
		public bool TryGetCustomFloat(string targetId, string property, out float value)
		{
			return _customFloats.TryGetValue((targetId, property), out value);
		}

		/// <inheritdoc/>
		public bool TryGetCustomVec3(string targetId, string property, out Vector3 value)
		{
			return _customVec3s.TryGetValue((targetId, property), out value);
		}

		/// <summary>
		/// Removes all accumulated values. Reusing the instance after
		/// <see cref="Clear"/> keeps the already-grown dictionaries, so
		/// subsequent accumulation stays allocation-free.
		/// </summary>
		public void Clear()
		{
			_positions.Clear();
			_rotations.Clear();
			_scales.Clear();
			_customFloats.Clear();
			_customVec3s.Clear();
		}

		/// <summary>
		/// Replays every accumulated value into
		/// <paramref name="sink"/>.
		/// </summary>
		public void FlushTo(IClipOutputSink sink)
		{
			if (sink == null)
			{
				throw new ArgumentNullException(nameof(sink));
			}

			foreach (KeyValuePair<string, Vector3> pair in _positions)
			{
				sink.SetLocalPosition(pair.Key, pair.Value);
			}

			foreach (KeyValuePair<string, Quaternion> pair in _rotations)
			{
				sink.SetLocalRotation(pair.Key, pair.Value);
			}

			foreach (KeyValuePair<string, Vector3> pair in _scales)
			{
				sink.SetLocalScale(pair.Key, pair.Value);
			}

			foreach (KeyValuePair<(string TargetId, string Property), float> pair in _customFloats)
			{
				sink.SetCustomFloat(pair.Key.TargetId, pair.Key.Property, pair.Value);
			}

			foreach (KeyValuePair<(string TargetId, string Property), Vector3> pair in _customVec3s)
			{
				sink.SetCustomVec3(pair.Key.TargetId, pair.Key.Property, pair.Value);
			}
		}
	}
}
