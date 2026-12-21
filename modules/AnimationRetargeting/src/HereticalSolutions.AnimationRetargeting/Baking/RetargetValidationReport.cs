using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Baking
{
	/// <summary>
	/// The validation report data model for one baked retarget
	/// (architecture doc §14; the DearImGui validation tab
	/// renders this). Plain data — no Unity types.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Contents:
	/// </para>
	/// <list type="bullet">
	/// <item><description>Mapping coverage: the percentage of source
	/// bones with an existing target mapping, plus the ids of
	/// retarget-enabled deforming source bones left unmapped (lifted from
	/// <see cref="BoneMapper.Validate"/> so the report and the mapping
	/// UI agree).</description></item>
	/// <item><description>Transfer fidelity: the per-frame and aggregate
	/// RMS/max angular deviation (radians) across the mapped bone pairs,
	/// comparing the source bone's world-space delta from its rest
	/// (<c>R_src_world · R_src_rest⁻¹</c>) against the baked target
	/// bone's world-space delta (<c>R_tgt_world · R_tgt_rest⁻¹</c>) —
	/// i.e. how faithfully the world rotation transfer landed.
	/// </description></item>
	/// <item><description>Foot skate aggregation: the
	/// <c>foot.&lt;id&gt;.Skate</c> running-mean metrics a
	/// <see cref="FootPlantPass"/> records, collapsed to per-foot final
	/// values and aggregated to a mean and a max.</description></item>
	/// <item><description>The raw per-pass metric dump (every
	/// <see cref="PassMetric"/> recorded during the bake).</description></item>
	/// </list>
	/// <para>
	/// Fidelity is computed by evaluating BOTH sides at the source
	/// track's frame times: the source locals come straight from the
	/// <see cref="SampledTrack"/> rows, the baked target locals from
	/// <see cref="SampledTrackConverter.FromClipData"/> of the produced
	/// <see cref="AnimationClipData"/>; both poses are FK-evaluated with
	/// <see cref="PoseState"/> and compared bone pair by bone pair.
	/// </para>
	/// <para>
	/// Caveats: pairs whose profile carries calibration alignment
	/// rotations (<see cref="BoneMappingProfile.SourceAlignmentRotations"/>
	/// /
	/// <see cref="BoneMappingProfile.TargetAlignmentRotations"/>) can
	/// legitimately deviate — the comparison is the plain delta-vs-delta
	/// form, not the alignment-conjugated one. The same holds for pairs
	/// mapped at partial <see cref="BoneMappingEntry.Weight"/> (their
	/// target locals are slerped toward rest by design). The metric is a
	/// transfer-faithfulness indicator, not a correctness proof.
	/// </para>
	/// </remarks>
	public sealed class RetargetValidationReport
	{
		/// <summary>Name of the baked clip this report describes.</summary>
		public string ClipName;

		/// <summary>
		/// Mapping coverage as a percentage (0..100) of source bones with
		/// an existing target mapping.
		/// </summary>
		public float CoveragePercent;

		/// <summary>
		/// Ids of retarget-enabled deforming source bones with no target
		/// mapping.
		/// </summary>
		public string[] UnmappedDeformingBones = new string[0];

		/// <summary>
		/// Number of mapped bone pairs the fidelity metric ran over
		/// (entries resolving on both skeletons; a contested target bone
		/// counts once, the later entry winning — mirroring
		/// <see cref="Retargeting.RetargetContext.Prepare"/>).
		/// </summary>
		public int MappedPairCount;

		/// <summary>
		/// Number of frames the fidelity metric ran over (the smaller of
		/// the source track's and the re-sampled baked clip's frame
		/// counts).
		/// </summary>
		public int FrameCount;

		/// <summary>
		/// Per-frame RMS angular deviation (radians) across the mapped
		/// pairs; zero-filled when <see cref="MappedPairCount"/> is 0.
		/// </summary>
		public float[] PerFrameRmsAngularDeviation = new float[0];

		/// <summary>
		/// Per-frame maximum angular deviation (radians) across the
		/// mapped pairs.
		/// </summary>
		public float[] PerFrameMaxAngularDeviation = new float[0];

		/// <summary>
		/// RMS angular deviation (radians) across all (frame, pair)
		/// samples; 0 when there are none.
		/// </summary>
		public float AggregateRmsAngularDeviation;

		/// <summary>
		/// Maximum angular deviation (radians) across all (frame, pair)
		/// samples; 0 when there are none.
		/// </summary>
		public float AggregateMaxAngularDeviation;

		/// <summary>
		/// Mean of the per-foot final skate values (world units per
		/// frame, horizontal drift across full-pin frames); 0 when no
		/// <c>foot.*.Skate</c> metrics were recorded.
		/// </summary>
		public float MeanFootSkate;

		/// <summary>Worst per-foot final skate value; 0 when none.</summary>
		public float MaxFootSkate;

		/// <summary>
		/// Every metric the passes recorded during the bake, in append
		/// order (copied from the run's <see cref="PassMetrics"/>).
		/// </summary>
		public PassMetric[] PassMetrics = new PassMetric[0];

		/// <summary>
		/// Builds the report for one baked clip.
		/// </summary>
		/// <param name="source">The source skeleton.</param>
		/// <param name="target">The target skeleton.</param>
		/// <param name="profile">The mapping profile the bake ran with.</param>
		/// <param name="sourceTrack">
		/// The sampled source track the bake consumed.
		/// </param>
		/// <param name="bakedClip">The produced clip.</param>
		/// <param name="passMetrics">
		/// The pass run's metrics; <c>null</c> = no pass data (empty
		/// dump, zero skate).
		/// </param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="source"/>, <paramref name="target"/>,
		/// <paramref name="profile"/>, <paramref name="sourceTrack"/> or
		/// <paramref name="bakedClip"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// A frame row of <paramref name="sourceTrack"/> does not match
		/// the source skeleton's bone count, or the baked clip's frame
		/// rate is not positive.
		/// </exception>
		public static RetargetValidationReport Build(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile,
			SampledTrack sourceTrack,
			AnimationClipData bakedClip,
			PassMetrics passMetrics)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			if (sourceTrack == null)
			{
				throw new ArgumentNullException(nameof(sourceTrack));
			}

			if (bakedClip == null)
			{
				throw new ArgumentNullException(nameof(bakedClip));
			}

			var report = new RetargetValidationReport
			{
				ClipName = bakedClip.Name,
			};

			BuildCoverage(source, target, profile, report);

			BuildFidelity(source, target, profile, sourceTrack, bakedClip, report);

			BuildPassMetrics(passMetrics, report);

			return report;
		}

		// Coverage + unmapped deforming bones, lifted from the mapper's
		// own validation so the numbers match the mapping UI exactly.
		private static void BuildCoverage(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile,
			RetargetValidationReport report)
		{
			MappingValidationReport mapping =
				new BoneMapper().Validate(source, target, profile);

			report.CoveragePercent = mapping.Coverage;

			report.UnmappedDeformingBones = mapping.UnmappedDeformingBones
				?? new string[0];
		}

		// Transfer fidelity: per mapped pair, per frame, the angle between
		// the source bone's world delta from rest and the baked target
		// bone's world delta from rest.
		private static void BuildFidelity(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile,
			SampledTrack sourceTrack,
			AnimationClipData bakedClip,
			RetargetValidationReport report)
		{
			// Mapped pairs, keyed by target bone index; later entries win
			// a contested target bone (RetargetContext.Prepare semantics).
			var sourceIndexByTargetIndex = new int[target.BoneCount];

			for (int i = 0; i < sourceIndexByTargetIndex.Length; i++)
			{
				sourceIndexByTargetIndex[i] = -1;
			}

			BoneMappingEntry[] entries =
				profile.Entries ?? new BoneMappingEntry[0];

			for (int e = 0; e < entries.Length; e++)
			{
				if (entries[e].TargetBoneId == null)
				{
					continue;
				}

				int targetIndex = target.IndexOf(entries[e].TargetBoneId);

				if (targetIndex < 0)
				{
					continue;
				}

				int sourceIndex = source.IndexOf(entries[e].SourceBoneId);

				if (sourceIndex < 0)
				{
					continue;
				}

				sourceIndexByTargetIndex[targetIndex] = sourceIndex;
			}

			var pairs = new List<(int SourceIndex, int TargetIndex)>();

			for (int t = 0; t < sourceIndexByTargetIndex.Length; t++)
			{
				if (sourceIndexByTargetIndex[t] >= 0)
				{
					pairs.Add((sourceIndexByTargetIndex[t], t));
				}
			}

			report.MappedPairCount = pairs.Count;

			// The baked clip re-sampled onto its own frame grid; the bake
			// keeps keys on the source track's frame times, so the grids
			// coincide (the counts are reconciled defensively below).
			SampledTrack bakedTrack = SampledTrackConverter.FromClipData(
				bakedClip,
				target,
				bakedClip.FrameRate);

			int frameCount = System.Math.Min(
				sourceTrack.Frames.Length,
				bakedTrack.Frames.Length);

			report.FrameCount = frameCount;
			report.PerFrameRmsAngularDeviation = new float[frameCount];
			report.PerFrameMaxAngularDeviation = new float[frameCount];

			if (frameCount == 0 || pairs.Count == 0)
			{
				return;
			}

			int sourceBoneCount = source.BoneCount;

			var sourcePose = new PoseState(source);

			var targetPose = new PoseState(target);

			Quaternion[] sourceRestWorld = source.RestWorldRotations;
			Quaternion[] targetRestWorld = target.RestWorldRotations;

			double aggregateSumSquares = 0.0;

			float aggregateMax = 0f;

			for (int f = 0; f < frameCount; f++)
			{
				BonePose[] sourceFrame = sourceTrack.Frames[f];

				if (sourceFrame == null || sourceFrame.Length != sourceBoneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has " +
						$"{(sourceFrame == null ? 0 : sourceFrame.Length)} " +
						$"bones, expected {sourceBoneCount} (source skeleton).",
						nameof(sourceTrack));
				}

				for (int bone = 0; bone < sourceBoneCount; bone++)
				{
					sourcePose.SetLocal(bone, sourceFrame[bone]);
				}

				BonePose[] targetFrame = bakedTrack.Frames[f];

				for (int bone = 0; bone < target.BoneCount; bone++)
				{
					targetPose.SetLocal(bone, targetFrame[bone]);
				}

				sourcePose.EvaluateWorld();
				targetPose.EvaluateWorld();

				double frameSumSquares = 0.0;

				float frameMax = 0f;

				for (int p = 0; p < pairs.Count; p++)
				{
					int sourceIndex = pairs[p].SourceIndex;
					int targetIndex = pairs[p].TargetIndex;

					Quaternion sourceDelta = Quaternion.Normalize(
						sourcePose.WorldRotations[sourceIndex]
						* Quaternion.Inverse(sourceRestWorld[sourceIndex]));

					Quaternion targetDelta = Quaternion.Normalize(
						targetPose.WorldRotations[targetIndex]
						* Quaternion.Inverse(targetRestWorld[targetIndex]));

					float deviation = AngleBetween(sourceDelta, targetDelta);

					frameSumSquares += (double)deviation * deviation;

					if (deviation > frameMax)
					{
						frameMax = deviation;
					}
				}

				report.PerFrameRmsAngularDeviation[f] = (float)System.Math.Sqrt(
					frameSumSquares / pairs.Count);

				report.PerFrameMaxAngularDeviation[f] = frameMax;

				aggregateSumSquares += frameSumSquares;

				if (frameMax > aggregateMax)
				{
					aggregateMax = frameMax;
				}
			}

			report.AggregateRmsAngularDeviation = (float)System.Math.Sqrt(
				aggregateSumSquares / (frameCount * pairs.Count));

			report.AggregateMaxAngularDeviation = aggregateMax;
		}

		// The pass metric dump + the foot skate aggregation (per-foot
		// final running mean, then mean/max across feet).
		private static void BuildPassMetrics(
			PassMetrics passMetrics,
			RetargetValidationReport report)
		{
			if (passMetrics == null)
			{
				return;
			}

			IReadOnlyList<PassMetric> entries = passMetrics.Entries;

			var dump = new PassMetric[entries.Count];

			// The per-foot final value is the LAST Skate sample of that
			// foot (each entry carries the running mean up to its frame).
			var lastSkateByFoot = new Dictionary<string, float>(
				StringComparer.Ordinal);

			for (int i = 0; i < entries.Count; i++)
			{
				PassMetric entry = entries[i];

				dump[i] = entry;

				if (entry.Label != null
					&& entry.Label.StartsWith("foot.", StringComparison.Ordinal)
					&& entry.Label.EndsWith(".Skate", StringComparison.Ordinal))
				{
					lastSkateByFoot[entry.Label] = entry.Value;
				}
			}

			report.PassMetrics = dump;

			if (lastSkateByFoot.Count == 0)
			{
				return;
			}

			float sum = 0f;

			float max = 0f;

			bool first = true;

			foreach (float skate in lastSkateByFoot.Values)
			{
				sum += skate;

				if (first || skate > max)
				{
					max = skate;

					first = false;
				}
			}

			report.MeanFootSkate = sum / lastSkateByFoot.Count;

			report.MaxFootSkate = max;
		}

		// Sign-agnostic rotation angle between two quaternions:
		// 2·atan2(|q_vec|, |q_w|) of the hemisphere-aligned delta (stable
		// near identity, unlike 2·acos(|dot|)).
		private static float AngleBetween(Quaternion a, Quaternion b)
		{
			a = Quaternion.Normalize(a);
			b = Quaternion.Normalize(b);

			Quaternion d = Quaternion.Normalize(a * Quaternion.Inverse(b));

			float w = d.W < 0f ? -d.W : d.W;

			float vecMagnitude = MathF.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);

			return 2f * MathF.Atan2(vecMagnitude, w);
		}
	}
}
