using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Passes
{
	/// <summary>
	/// <see cref="LayerMaskPass"/> masking semantics over a scripted
	/// fixture: an arm-only layer on a fully mapped, identically
	/// proportioned source→target pair driven by the FK pass.
	/// </summary>
	[TestFixture]
	public class LayerMaskPassTests
	{
		// Source: root (hips, +Y 1)
		// ├─ spine (+Y 1)
		// │   └─ arm (+Y 1)
		// └─ upleg (-Y 0.5)
		//     └─ lowleg (-Y 0.5)
		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"arm", 1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"upleg", 0, new Vector3(0f, -0.5f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"lowleg", 3, new Vector3(0f, -0.5f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		// Target mirrors the source (identical proportions → the transfer
		// is delta-exact).
		private static SkeletonModel BuildTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"shoulder", 1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"thigh", 0, new Vector3(0f, -0.5f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"shin", 3, new Vector3(0f, -0.5f, 0f), Quaternion.Identity));

			model.HipsBoneId = "pelvis";

			return model;
		}

		private static BoneMappingProfile BuildProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"),
				RetargetTestRigs.Map("arm", "shoulder"),
				RetargetTestRigs.Map("upleg", "thigh"),
				RetargetTestRigs.Map("lowleg", "shin"));
		}

		private static void AnimateSourcePose(PoseState pose, SkeletonModel source)
		{
			RetargetTestRigs.SetLocalRotation(
				pose, source, "spine", RetargetTestRigs.RotX(30f));
			RetargetTestRigs.SetLocalRotation(
				pose, source, "arm", RetargetTestRigs.RotY(40f));
			RetargetTestRigs.SetLocalRotation(
				pose, source, "upleg", RetargetTestRigs.RotX(-20f));
			RetargetTestRigs.SetLocalRotation(
				pose, source, "lowleg", RetargetTestRigs.RotZ(15f));
		}

		private sealed class Run
		{
			public SkeletonModel Target;

			public PoseState TargetPose;

			public PassMetrics Metrics;
		}

		private static BoneLayer ArmLayer()
		{
			return new BoneLayer
			{
				Name = "arm",
				BoneIds = new[] { "shoulder" }
			};
		}

		private static LayerMaskPass MaskPass(
			BoneLayer layer,
			ELayerMode mode,
			float weight,
			EReferenceSource reference = EReferenceSource.RestPose)
		{
			var pass = new LayerMaskPass();

			pass.Config.Layer = layer;
			pass.Config.Mode = mode;
			pass.Config.Weight = weight;
			pass.Config.Reference = reference;

			return pass;
		}

		// FK pass (order 10) + optional mask pass (order 70), one frame.
		private static Run RunPipeline(
			LayerMaskPass maskPass,
			Vector3 rootPosition)
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);

			AnimateSourcePose(sourcePose, source);

			RetargetTestRigs.SetLocalPosition(
				sourcePose, source, "root", rootPosition);

			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var passContext = new PassContext(retarget, null);

			var pipeline = new PassPipeline(passContext);

			pipeline.Add(new FkTransferPass());

			if (maskPass != null)
			{
				pipeline.Add(maskPass);
			}

			pipeline.ApplyFrame();

			return new Run
			{
				Target = target,
				TargetPose = targetPose,
				Metrics = passContext.Metrics
			};
		}

		private static float LastAffected(PassMetrics metrics)
		{
			for (int i = metrics.Entries.Count - 1; i >= 0; i--)
			{
				PassMetric entry = metrics.Entries[i];

				if (entry.PassName == "Layer Mask"
					&& entry.Label == "Affected")
				{
					return entry.Value;
				}
			}

			Assert.Fail("No 'Layer Mask / Affected' metric recorded.");

			return -1f;
		}

		[Test]
		public void OnlyLayer_Weight1_LayerKeepsMotion_OthersReturnToRest()
		{
			Vector3 rootPosition = new Vector3(0f, 1f, 0f);

			Run masked = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 1f),
				rootPosition);

			Run fkOnly = RunPipeline(null, rootPosition);

			SkeletonModel target = masked.Target;

			int shoulder = target.IndexOf("shoulder");

			for (int i = 0; i < target.BoneCount; i++)
			{
				if (i == shoulder)
				{
					// The layer bone keeps the retargeted pose exactly.
					RetargetTestRigs.AssertRotation(
						fkOnly.TargetPose.Local[i].LocalRotation,
						masked.TargetPose.Local[i].LocalRotation,
						"Layer bone keeps FK rotation");

					continue;
				}

				// Every non-layer bone is fully replaced with rest.
				RetargetTestRigs.AssertRotation(
					target.Bones[i].RestLocalRotation,
					masked.TargetPose.Local[i].LocalRotation,
					$"Non-layer bone '{target.Bones[i].Id}' at rest");
			}

			// Sanity: motion actually happened on the layer bone.
			Assert.Greater(
				RetargetTestRigs.AngleFromIdentity(
					masked.TargetPose.Local[shoulder].LocalRotation),
				0.5f,
				"Shoulder carries the retargeted rotation");
		}

		[Test]
		public void OnlyLayer_Weight0_5_BlendsHalfwayTowardRest()
		{
			Vector3 rootPosition = new Vector3(0f, 1f, 0f);

			Run masked = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 0.5f),
				rootPosition);

			Run fkOnly = RunPipeline(null, rootPosition);

			SkeletonModel target = masked.Target;

			int chest = target.IndexOf("chest");
			int shoulder = target.IndexOf("shoulder");

			Quaternion fkLocal = Quaternion.Normalize(
				fkOnly.TargetPose.Local[chest].LocalRotation);

			Quaternion restLocal = Quaternion.Normalize(
				target.Bones[chest].RestLocalRotation);

			Quaternion halfway = Quaternion.Normalize(
				Quaternion.Slerp(fkLocal, restLocal, 0.5f));

			RetargetTestRigs.AssertRotation(
				halfway,
				masked.TargetPose.Local[chest].LocalRotation,
				"Chest blended halfway");

			float fullAngle = RetargetTestRigs.AngleBetween(fkLocal, restLocal);

			float blendedAngle = RetargetTestRigs.AngleBetween(
				masked.TargetPose.Local[chest].LocalRotation,
				restLocal);

			Assert.AreEqual(
				0.5f * fullAngle,
				blendedAngle,
				1e-3f,
				"Blended angle is half the FK displacement");

			// The layer bone is untouched at any weight.
			RetargetTestRigs.AssertRotation(
				fkOnly.TargetPose.Local[shoulder].LocalRotation,
				masked.TargetPose.Local[shoulder].LocalRotation,
				"Layer bone keeps FK rotation at weight 0.5");
		}

		[Test]
		public void ExcludeLayer_Weight1_LayerReturnsToRest_OthersKeepMotion()
		{
			Vector3 rootPosition = new Vector3(0f, 1f, 0f);

			Run masked = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.ExcludeLayer, 1f),
				rootPosition);

			Run fkOnly = RunPipeline(null, rootPosition);

			SkeletonModel target = masked.Target;

			int shoulder = target.IndexOf("shoulder");

			for (int i = 0; i < target.BoneCount; i++)
			{
				if (i == shoulder)
				{
					// The excluded (masked) bone returns to rest.
					RetargetTestRigs.AssertRotation(
						target.Bones[i].RestLocalRotation,
						masked.TargetPose.Local[i].LocalRotation,
						"Masked bone at rest");

					continue;
				}

				RetargetTestRigs.AssertRotation(
					fkOnly.TargetPose.Local[i].LocalRotation,
					masked.TargetPose.Local[i].LocalRotation,
					$"Unmasked bone '{target.Bones[i].Id}' keeps FK rotation");
			}
		}

		[Test]
		public void SourceTrack_AloneInPipeline_IsIdentityNoOp()
		{
			// Why the no-op is the sane semantic: the SourceTrack reference
			// is "the pose as the preceding passes left it this frame".
			// With no preceding pass, that reference IS the current pose,
			// so blending toward it is an identity operation — the mask can
			// never destroy pose data when there is nothing upstream to
			// mask against.
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			// Pre-pose the target away from rest (standing in for an
			// upstream result).
			RetargetTestRigs.SetLocalRotation(
				targetPose, target, "chest", RetargetTestRigs.RotX(20f));
			RetargetTestRigs.SetLocalRotation(
				targetPose, target, "thigh", RetargetTestRigs.RotZ(-10f));
			RetargetTestRigs.SetLocalPosition(
				targetPose, target, "pelvis", new Vector3(0.1f, 1.1f, 0f));

			// Snapshot the pre-pass locals.
			var before = new BonePose[target.BoneCount];

			System.Array.Copy(targetPose.Local, before, target.BoneCount);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var pipeline = new PassPipeline(new PassContext(retarget, null));

			pipeline.Add(
				MaskPass(
					ArmLayer(),
					ELayerMode.OnlyLayer,
					1f,
					EReferenceSource.SourceTrack));

			pipeline.ApplyFrame();

			for (int i = 0; i < target.BoneCount; i++)
			{
				RetargetTestRigs.AssertRotation(
					before[i].LocalRotation,
					targetPose.Local[i].LocalRotation,
					$"Rotation of '{target.Bones[i].Id}' unchanged");

				RetargetTestRigs.AssertVector(
					before[i].LocalPosition,
					targetPose.Local[i].LocalPosition,
					$"Position of '{target.Bones[i].Id}' unchanged");

				RetargetTestRigs.AssertVector(
					before[i].LocalScale,
					targetPose.Local[i].LocalScale,
					$"Scale of '{target.Bones[i].Id}' unchanged");
			}
		}

		[Test]
		public void HipsTranslation_BlendsOnlyOnTheHipsBone()
		{
			// Animated hips translation: source root lifted/shifted off its
			// rest (the FK pass carries it onto the pelvis 1:1 — identical
			// proportions).
			Vector3 rootPosition = new Vector3(0.3f, 1.2f, 0.1f);

			Run fkOnly = RunPipeline(null, rootPosition);

			int pelvis = fkOnly.Target.IndexOf("pelvis");

			Vector3 fkPelvisPosition =
				fkOnly.TargetPose.Local[pelvis].LocalPosition;

			// Sanity: the hips translation actually transferred.
			Assert.Greater(
				Vector3.Distance(
					fkPelvisPosition,
					fkOnly.Target.Bones[pelvis].RestLocalPosition),
				0.1f,
				"FK pass moved the pelvis");

			// Full weight: the pelvis (not in the arm layer) returns to
			// rest INCLUDING its translation.
			Run full = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 1f),
				rootPosition);

			RetargetTestRigs.AssertVector(
				full.Target.Bones[pelvis].RestLocalPosition,
				full.TargetPose.Local[pelvis].LocalPosition,
				"Pelvis position fully restored to rest");

			// Half weight: halfway lerp between the FK hips position and
			// rest.
			Run half = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 0.5f),
				rootPosition);

			RetargetTestRigs.AssertVector(
				Vector3.Lerp(
					fkPelvisPosition,
					half.Target.Bones[pelvis].RestLocalPosition,
					0.5f),
				half.TargetPose.Local[pelvis].LocalPosition,
				"Pelvis position blended halfway");

			// A non-hips bone NEVER blends translation, even when its
			// rotation does: pre-pose the chest off its rest offset and run
			// the mask alone — rotation blends to rest, position stays.
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			Vector3 chestOffset = new Vector3(0.5f, 1f, 0f);

			RetargetTestRigs.SetLocalRotation(
				targetPose, target, "chest", RetargetTestRigs.RotX(20f));
			RetargetTestRigs.SetLocalPosition(
				targetPose, target, "chest", chestOffset);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			LayerMaskPass pass = MaskPass(
				ArmLayer(),
				ELayerMode.OnlyLayer,
				1f);

			pass.Apply(new PassContext(retarget, null));

			int chest = target.IndexOf("chest");

			RetargetTestRigs.AssertRotation(
				target.Bones[chest].RestLocalRotation,
				targetPose.Local[chest].LocalRotation,
				"Chest rotation blended to rest");

			RetargetTestRigs.AssertVector(
				chestOffset,
				targetPose.Local[chest].LocalPosition,
				"Chest position untouched (non-hips bones never blend translation)");
		}

		[Test]
		public void AffectedMetric_CountsBlendedBones()
		{
			Vector3 rootPosition = new Vector3(0f, 1f, 0f);

			Run onlyLayer = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 1f),
				rootPosition);

			// 5-bone target, 1 layer bone → 4 blended.
			Assert.AreEqual(4f, LastAffected(onlyLayer.Metrics));

			Run excludeLayer = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.ExcludeLayer, 1f),
				rootPosition);

			Assert.AreEqual(1f, LastAffected(excludeLayer.Metrics));
		}

		[Test]
		public void Weight0_IsNoOp()
		{
			Vector3 rootPosition = new Vector3(0f, 1f, 0f);

			Run masked = RunPipeline(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 0f),
				rootPosition);

			Run fkOnly = RunPipeline(null, rootPosition);

			for (int i = 0; i < masked.Target.BoneCount; i++)
			{
				RetargetTestRigs.AssertRotation(
					fkOnly.TargetPose.Local[i].LocalRotation,
					masked.TargetPose.Local[i].LocalRotation,
					$"Rotation of '{masked.Target.Bones[i].Id}' untouched");

				RetargetTestRigs.AssertVector(
					fkOnly.TargetPose.Local[i].LocalPosition,
					masked.TargetPose.Local[i].LocalPosition,
					$"Position of '{masked.Target.Bones[i].Id}' untouched");
			}

			Assert.AreEqual(0f, LastAffected(masked.Metrics));
		}

		[Test]
		public void UnknownBoneIds_AreSkippedWithMetric()
		{
			var layer = new BoneLayer
			{
				Name = "partial",
				BoneIds = new[] { "shoulder", "no-such-bone" }
			};

			Run masked = RunPipeline(
				MaskPass(layer, ELayerMode.ExcludeLayer, 1f),
				new Vector3(0f, 1f, 0f));

			// The known bone still resolves and is masked to rest.
			int shoulder = masked.Target.IndexOf("shoulder");

			RetargetTestRigs.AssertRotation(
				masked.Target.Bones[shoulder].RestLocalRotation,
				masked.TargetPose.Local[shoulder].LocalRotation,
				"Known layer bone masked despite unknown sibling id");

			bool reported = false;

			for (int i = 0; i < masked.Metrics.Entries.Count; i++)
			{
				PassMetric entry = masked.Metrics.Entries[i];

				if (entry.PassName == "Layer Mask"
					&& entry.Label == "UnknownBone"
					&& entry.Text == "no-such-bone")
				{
					reported = true;
				}
			}

			Assert.IsTrue(reported, "Unknown bone id reported as metric");
		}

		[Test]
		public void Apply_LayerMutatedInPlace_UsesCacheUntilInvalidated()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);

			AnimateSourcePose(sourcePose, source);

			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var passContext = new PassContext(retarget, null);

			var pipeline = new PassPipeline(passContext);

			pipeline.Add(new FkTransferPass());

			BoneLayer layer = ArmLayer();

			LayerMaskPass maskPass = MaskPass(
				layer,
				ELayerMode.OnlyLayer,
				1f);

			pipeline.Add(maskPass);

			int thigh = target.IndexOf("thigh");

			pipeline.ApplyFrame();

			// thigh is NOT in the layer: blended to rest.
			RetargetTestRigs.AssertRotation(
				target.Bones[thigh].RestLocalRotation,
				targetPose.Local[thigh].LocalRotation,
				"Thigh masked before mutation");

			// In-place mutation is NOT observed (the cached resolution is
			// kept, mirroring the ChainFillPass chain-mappings contract).
			layer.BoneIds = new[] { "shoulder", "thigh" };

			pipeline.ApplyFrame();

			RetargetTestRigs.AssertRotation(
				target.Bones[thigh].RestLocalRotation,
				targetPose.Local[thigh].LocalRotation,
				"In-place layer mutation not observed before InvalidateCache");

			maskPass.InvalidateCache();

			pipeline.ApplyFrame();

			// After invalidation the layer re-resolves: thigh is now in
			// the layer and keeps its retargeted motion (non-rest).
			Assert.Greater(
				RetargetTestRigs.AngleFromIdentity(
					targetPose.Local[thigh].LocalRotation),
				0.2f,
				"Thigh keeps retargeted motion after InvalidateCache");

			Assert.AreEqual(3f, LastAffected(passContext.Metrics));
		}

		[Test]
		public void Determinism_TwoTrackRuns_ProduceIdenticalPoses()
		{
			BonePose[] first = RunTrackOnce();
			BonePose[] second = RunTrackOnce();

			Assert.AreEqual(first.Length, second.Length);

			for (int i = 0; i < first.Length; i++)
			{
				Assert.AreEqual(
					first[i].LocalRotation.W, second[i].LocalRotation.W,
					$"Bone {i} rotation W bitwise identical");

				Assert.AreEqual(
					first[i].LocalRotation.X, second[i].LocalRotation.X,
					$"Bone {i} rotation X bitwise identical");

				Assert.AreEqual(
					first[i].LocalPosition.X, second[i].LocalPosition.X,
					$"Bone {i} position X bitwise identical");

				Assert.AreEqual(
					first[i].LocalPosition.Y, second[i].LocalPosition.Y,
					$"Bone {i} position Y bitwise identical");

				Assert.AreEqual(
					first[i].LocalScale.X, second[i].LocalScale.X,
					$"Bone {i} scale bitwise identical");
			}
		}

		// Runs FK + mask over a scripted 2-frame track and returns the
		// final target locals.
		private static BonePose[] RunTrackOnce()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var pipeline = new PassPipeline(new PassContext(retarget, null));

			pipeline.Add(new FkTransferPass());

			pipeline.Add(
				MaskPass(ArmLayer(), ELayerMode.OnlyLayer, 0.75f));

			pipeline.ApplyTrack(BuildTwoFrameTrack(source));

			var result = new BonePose[target.BoneCount];

			System.Array.Copy(targetPose.Local, result, target.BoneCount);

			return result;
		}

		private static SampledTrack BuildTwoFrameTrack(SkeletonModel source)
		{
			BonePose[] rest = RetargetTestRigs.RestPose(source).Local;

			int spine = source.IndexOf("spine");
			int arm = source.IndexOf("arm");
			int upleg = source.IndexOf("upleg");
			int lowleg = source.IndexOf("lowleg");

			const int frameCount = 2;

			var frames = new BonePose[frameCount][];

			for (int f = 0; f < frameCount; f++)
			{
				var row = new BonePose[source.BoneCount];

				System.Array.Copy(rest, row, source.BoneCount);

				row[spine].LocalRotation = RetargetTestRigs.RotX(30f + 10f * f);
				row[arm].LocalRotation = RetargetTestRigs.RotY(40f - 5f * f);
				row[upleg].LocalRotation = RetargetTestRigs.RotX(-20f - 3f * f);
				row[lowleg].LocalRotation = RetargetTestRigs.RotZ(15f + 2f * f);

				frames[f] = row;
			}

			return new SampledTrack
			{
				FrameRate = 30f,
				Duration = (frameCount - 1) / 30f,
				Frames = frames
			};
		}
	}
}
