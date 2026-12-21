using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-70 pass: layer masking (architecture doc §7) — blends the
	/// bones OUTSIDE the configured <see cref="Layers.BoneLayer"/>
	/// (<see cref="ELayerMode.OnlyLayer"/>) or INSIDE it
	/// (<see cref="ELayerMode.ExcludeLayer"/>) toward a reference pose, so
	/// a retarget can be restricted to a part of the body (partial-body
	/// retarget) or a part can be pinned back to a reference.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The pipeline's current target pose at this pass's entry is the
	/// "retargeted" result the mask is applied over. Per frame, per
	/// affected bone, the pass blends local rotation (slerp) and local
	/// scale (lerp) toward the reference by the effective weight
	/// (<c>clamp01(Config.Weight) * clamp01(Config.Layer.Weight)</c>);
	/// local POSITION is blended only on the hips bone (the bone whose id
	/// equals <see cref="SkeletonModel.HipsBoneId"/>) — it is the single
	/// translation carrier of this pipeline (§6.3), every other bone's
	/// local offset is structural and never blended.
	/// </para>
	/// <para>
	/// Reference sources (<see cref="LayerMaskConfig.Reference"/>):
	/// <see cref="EReferenceSource.RestPose"/> blends toward the target
	/// skeleton's rest local TRS (weight 1 = full replacement with rest);
	/// <see cref="EReferenceSource.SourceTrack"/> snapshots the target
	/// pose AT PASS ENTRY (the pass copies the current locals into a
	/// pass-owned scratch buffer first, then blends) — blending toward the
	/// entry snapshot is an identity operation, which is the sane semantic
	/// for a mask with nothing upstream to mask against: the pass can
	/// never destroy pose data it was handed.
	/// </para>
	/// <para>
	/// Bone membership is resolved against the target skeleton once per
	/// retarget context and layer instance and cached (the
	/// <see cref="ChainFillPass"/> <c>_preparedFor</c> pattern): swapping
	/// the retarget context or assigning a fresh
	/// <see cref="LayerMaskConfig.Layer"/> instance rebuilds the cache;
	/// mutating a layer's fields in place is NOT observed — call
	/// <see cref="InvalidateCache"/> to force a rebuild. Unknown bone ids
	/// are skipped and reported as metrics at resolve time, never an
	/// exception.
	/// </para>
	/// <para>
	/// After writing locals, the pass re-evaluates the pose's world
	/// transforms and republishes the context's target scratch world
	/// arrays in full, keeping them coherent for downstream passes (the
	/// <see cref="IPass"/> contract).
	/// </para>
	/// </remarks>
	public sealed class LayerMaskPass : IPass
	{
		// Cached resolution (rebuilt when the retarget context or the
		// layer instance changes).
		private int[] _layerIndices;

		private bool[] _inLayer;

		private int _hipsIndex;

		// Pass-owned scratch for the EReferenceSource.SourceTrack entry
		// snapshot (sized to the target skeleton's bone count).
		private BonePose[] _entrySnapshot;

		private RetargetContext _preparedFor;

		private BoneLayer _cachedLayer;

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public LayerMaskPass()
		{
			Config = new LayerMaskConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Layer Mask";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 70;
		}

		/// <summary>Pass settings (see <see cref="LayerMaskConfig"/>).</summary>
		public LayerMaskConfig Config { get; }

		/// <summary>
		/// Drops the cached layer resolution; the next <see cref="Apply"/>
		/// re-resolves the layer against the incoming context. Call after
		/// mutating the configured layer's fields in place.
		/// </summary>
		public void InvalidateCache()
		{
			_preparedFor = null;

			_cachedLayer = null;
		}

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		public void Apply(PassContext ctx)
		{
			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			RetargetContext retarget = ctx.Retarget;

			if (!retarget.IsPrepared)
			{
				retarget.Prepare();
			}

			BoneLayer layer = Config.Layer;

			// No layer configured: nothing to mask with.
			if (layer == null)
			{
				return;
			}

			if (!ReferenceEquals(_preparedFor, retarget)
				|| !ReferenceEquals(_cachedLayer, layer))
			{
				BuildCache(ctx, retarget, layer);
			}

			float weight = NumericsHelpers.Clamp01(Config.Weight)
				* NumericsHelpers.Clamp01(layer.Weight);

			if (weight <= 0f)
			{
				ctx.Metrics.Append(Name, "Affected", 0f);

				return;
			}

			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			BoneDefinition[] targetBones = target.Bones;

			int boneCount = targetBones.Length;

			bool useRest = Config.Reference == EReferenceSource.RestPose;

			if (!useRest)
			{
				// SourceTrack: snapshot the pose as it was at pass entry
				// BEFORE any blending (the blend then targets this frame's
				// incoming pose — an identity blend by construction).
				Array.Copy(targetPose.Local, _entrySnapshot, boneCount);
			}

			bool onlyLayer = Config.Mode == ELayerMode.OnlyLayer;

			int affected = 0;

			for (int i = 0; i < boneCount; i++)
			{
				bool isAffected = onlyLayer
					? !_inLayer[i]
					: _inLayer[i];

				if (!isAffected)
				{
					continue;
				}

				Vector3 referencePosition;
				Quaternion referenceRotation;
				Vector3 referenceScale;

				if (useRest)
				{
					BoneDefinition bone = targetBones[i];

					referencePosition = bone.RestLocalPosition;
					referenceRotation = bone.RestLocalRotation;
					referenceScale = bone.RestLocalScale;
				}
				else
				{
					BonePose entry = _entrySnapshot[i];

					referencePosition = entry.LocalPosition;
					referenceRotation = entry.LocalRotation;
					referenceScale = entry.LocalScale;
				}

				BonePose pose = targetPose.Local[i];

				pose.LocalRotation = Quaternion.Normalize(
					Quaternion.Slerp(
						Quaternion.Normalize(pose.LocalRotation),
						Quaternion.Normalize(referenceRotation),
						weight));

				pose.LocalScale = Vector3.Lerp(
					pose.LocalScale,
					referenceScale,
					weight);

				// Translation is blended on the hips only — the single
				// translation carrier of this pipeline (§6.3); every other
				// bone's local offset is structural.
				if (i == _hipsIndex)
				{
					pose.LocalPosition = Vector3.Lerp(
						pose.LocalPosition,
						referencePosition,
						weight);
				}

				targetPose.SetLocal(i, pose);

				affected++;
			}

			if (affected > 0)
			{
				// Keep the context's target scratch world arrays coherent
				// for downstream passes (IPass contract): a full FK
				// re-evaluation of the locals just written. The pose's own
				// world caches are authoritative here — the locals are the
				// only state this pass changed.
				targetPose.EvaluateWorld();

				Array.Copy(
					targetPose.WorldPositions,
					retarget.TargetWorldPositions,
					boneCount);

				Array.Copy(
					targetPose.WorldRotations,
					retarget.TargetWorldRotations,
					boneCount);
			}

			ctx.Metrics.Append(Name, "Affected", (float)affected);
		}

		// Resolves the layer against the target skeleton and caches the
		// membership mask, the hips index, and the entry-snapshot scratch.
		private void BuildCache(
			PassContext ctx,
			RetargetContext retarget,
			BoneLayer layer)
		{
			SkeletonModel target = retarget.Target;

			int boneCount = target.BoneCount;

			var unknownIds = new System.Collections.Generic.List<string>();

			_layerIndices = layer.ResolveIndices(target, unknownIds);

			for (int i = 0; i < unknownIds.Count; i++)
			{
				ctx.Metrics.Append(
					Name,
					"UnknownBone",
					unknownIds[i]);
			}

			_inLayer = new bool[boneCount];

			for (int i = 0; i < _layerIndices.Length; i++)
			{
				_inLayer[_layerIndices[i]] = true;
			}

			// -1 when no hips is bound (IndexOf(null) == -1): no bone
			// carries translation then.
			_hipsIndex = target.IndexOf(target.HipsBoneId);

			if (_entrySnapshot == null
				|| _entrySnapshot.Length != boneCount)
			{
				_entrySnapshot = new BonePose[boneCount];
			}

			_preparedFor = retarget;

			_cachedLayer = layer;
		}
	}
}
