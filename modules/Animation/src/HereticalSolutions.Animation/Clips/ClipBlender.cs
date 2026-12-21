using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Blends a base clip with override and additive layers into one
	/// output sink.
	/// </summary>
	/// <remarks>
	/// Evaluation order:
	/// <list type="number">
	/// <item>The base clip is sampled at full weight (masked by nothing)
	/// into the internal scratch accumulator.</item>
	/// <item>Each <b>override</b> layer samples its clip (masked) into a
	/// scratch pose, then blends every value the layer actually wrote
	/// toward the layer value by <c>BlendLayer.Weight</c>. Channels the
	/// layer did not write (no curve, masked out, disabled) keep the
	/// accumulated base value.</item>
	/// <item>Each <b>additive</b> layer samples its clip at the layer
	/// time and at the clip's <c>AdditiveReferenceTime</c>, then applies
	/// the delta scaled by the weight on top of the accumulated base:
	/// floats/vectors add <c>(layer − reference) × weight</c>, rotations
	/// compose <c>slerp(identity, layer · reference⁻¹, weight) ·
	/// base</c>. When the clip's <c>IsAdditive</c> flag is false the
	/// layer is skipped (documented strictness — the flag marks the clip
	/// as baked deltas; sampling an unbaked clip additively would
	/// compose absolute poses).</item>
	/// <item>The accumulated pose is flushed into the destination
	/// sink.</item>
	/// </list>
	/// Values the base clip did not write and an override layer wrote are
	/// written at full strength (there is no base to blend from).
	/// Additive layers apply their delta to whatever the base wrote;
	/// values the base did not write receive the reference pose plus the
	/// scaled delta (identity reference for rotations).
	/// </remarks>
	/// <remarks>
	/// <b>Allocations:</b> the two scratch <see cref="PoseAccumulator"/>s
	/// are instance state and reused across calls (cleared per call), so
	/// steady-state blending allocates nothing per channel beyond the
	/// documented accumulator growth.
	/// </remarks>
	public sealed class ClipBlender
	{
		private readonly ClipSampler _sampler = new ClipSampler();

		private readonly PoseAccumulator _basePose = new PoseAccumulator();

		private readonly PoseAccumulator _layerPose = new PoseAccumulator();

		/// <summary>
		/// Samples <paramref name="baseClip"/> at
		/// <paramref name="baseTime"/> and applies every layer of
		/// <paramref name="layers"/> in order, writing the resulting pose
		/// into <paramref name="sink"/>.
		/// </summary>
		public void Blend(
			AnimationClipData baseClip,
			float baseTime,
			IReadOnlyList<BlendLayer> layers,
			IClipOutputSink sink)
		{
			if (baseClip == null)
			{
				throw new ArgumentNullException(nameof(baseClip));
			}

			if (layers == null)
			{
				throw new ArgumentNullException(nameof(layers));
			}

			if (sink == null)
			{
				throw new ArgumentNullException(nameof(sink));
			}

			_basePose.Clear();

			_sampler.Sample(baseClip, baseTime, _basePose);

			for (int i = 0; i < layers.Count; i++)
			{
				BlendLayer layer = layers[i];

				if (layer.Clip == null)
				{
					continue;
				}

				if (layer.Additive)
				{
					ApplyAdditiveLayer(layer);
				}
				else
				{
					ApplyOverrideLayer(layer);
				}
			}

			_basePose.FlushTo(sink);
		}

		private void ApplyOverrideLayer(BlendLayer layer)
		{
			float weight = NumericsHelpers.Clamp01(layer.Weight);

			_layerPose.Clear();

			_sampler.Sample(layer.Clip, layer.Time, _layerPose, layer.Mask);

			MergePositions(_layerPose.Positions, weight);
			MergeRotations(_layerPose.Rotations, weight);
			MergeScales(_layerPose.Scales, weight);
			MergeCustomFloats(_layerPose.CustomFloats, weight);
			MergeCustomVec3s(_layerPose.CustomVec3s, weight);
		}

		private void MergePositions(
			IReadOnlyDictionary<string, Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (_basePose.TryGetLocalPosition(pair.Key, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				_basePose.SetLocalPosition(pair.Key, value);
			}
		}

		private void MergeRotations(
			IReadOnlyDictionary<string, Quaternion> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Quaternion> pair in layerValues)
			{
				Quaternion value = pair.Value;

				if (_basePose.TryGetLocalRotation(pair.Key, out Quaternion baseValue))
				{
					value = Quaternion.Normalize(
						Quaternion.Slerp(baseValue, value, weight));
				}

				_basePose.SetLocalRotation(pair.Key, value);
			}
		}

		private void MergeScales(
			IReadOnlyDictionary<string, Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (_basePose.TryGetLocalScale(pair.Key, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				_basePose.SetLocalScale(pair.Key, value);
			}
		}

		private void MergeCustomFloats(
			IReadOnlyDictionary<(string TargetId, string Property), float> layerValues,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), float> pair in layerValues)
			{
				float value = pair.Value;

				if (_basePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float baseValue))
				{
					value = baseValue + (value - baseValue) * weight;
				}

				_basePose.SetCustomFloat(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private void MergeCustomVec3s(
			IReadOnlyDictionary<(string TargetId, string Property), Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (_basePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				_basePose.SetCustomVec3(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private void ApplyAdditiveLayer(BlendLayer layer)
		{
			// Only clips baked as deltas (IsAdditive) are valid additive
			// layers; skip anything else. See the type remarks.
			if (!layer.Clip.IsAdditive)
			{
				return;
			}

			float weight = NumericsHelpers.Clamp01(layer.Weight);

			float referenceTime = layer.Clip.AdditiveReferenceTime;

			_layerPose.Clear();

			_sampler.Sample(layer.Clip, layer.Time, _layerPose, layer.Mask);

			var referencePose = new PoseAccumulator();

			_sampler.Sample(layer.Clip, referenceTime, referencePose, layer.Mask);

			ComposePositions(_layerPose.Positions, referencePose, weight);
			ComposeRotations(_layerPose.Rotations, referencePose, weight);
			ComposeScales(_layerPose.Scales, referencePose, weight);
			ComposeCustomFloats(_layerPose.CustomFloats, referencePose, weight);
			ComposeCustomVec3s(_layerPose.CustomVec3s, referencePose, weight);
		}

		private void ComposePositions(
			IReadOnlyDictionary<string, Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				referencePose.TryGetLocalPosition(pair.Key, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (_basePose.TryGetLocalPosition(pair.Key, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				_basePose.SetLocalPosition(pair.Key, value);
			}
		}

		private void ComposeRotations(
			IReadOnlyDictionary<string, Quaternion> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Quaternion> pair in layerValues)
			{
				Quaternion delta = pair.Value;

				if (referencePose.TryGetLocalRotation(pair.Key, out Quaternion reference))
				{
					// Delta in the reference pose's frame:
					// value = delta · reference ⇒ delta = value · reference⁻¹.
					delta = Quaternion.Normalize(
						Quaternion.Multiply(pair.Value, Quaternion.Inverse(reference)));
				}

				Quaternion scaledDelta = Quaternion.Normalize(
					Quaternion.Slerp(Quaternion.Identity, delta, weight));

				Quaternion value = Quaternion.Normalize(
					Quaternion.Multiply(scaledDelta, reference));

				if (_basePose.TryGetLocalRotation(pair.Key, out Quaternion baseValue))
				{
					value = Quaternion.Normalize(
						Quaternion.Multiply(scaledDelta, baseValue));
				}

				_basePose.SetLocalRotation(pair.Key, value);
			}
		}

		private void ComposeScales(
			IReadOnlyDictionary<string, Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				referencePose.TryGetLocalScale(pair.Key, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (_basePose.TryGetLocalScale(pair.Key, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				_basePose.SetLocalScale(pair.Key, value);
			}
		}

		private void ComposeCustomFloats(
			IReadOnlyDictionary<(string TargetId, string Property), float> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), float> pair in layerValues)
			{
				referencePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float reference);

				float delta = (pair.Value - reference) * weight;

				float value = reference + delta;

				if (_basePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float baseValue))
				{
					value = baseValue + delta;
				}

				_basePose.SetCustomFloat(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private void ComposeCustomVec3s(
			IReadOnlyDictionary<(string TargetId, string Property), Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), Vector3> pair in layerValues)
			{
				referencePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (_basePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				_basePose.SetCustomVec3(pair.Key.TargetId, pair.Key.Property, value);
			}
		}
	}
}
