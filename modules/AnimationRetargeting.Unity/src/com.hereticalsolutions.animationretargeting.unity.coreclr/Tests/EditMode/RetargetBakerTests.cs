// EditMode tests for the AnimationRetargeting.Unity editor bake path
// (RetargetBaker) — hosted in the UPM adapter's EditMode test assembly.

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.Animation.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Unity;
using HereticalSolutions.AnimationRetargeting.Unity.EditorTools;

using NUnit.Framework;

using UnityEditor;

using UnityEngine;

using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	/// <summary>
	/// The end-to-end headless gate: two fixture rigs of different
	/// proportions (target = 2× source) and different bone names, a
	/// synthetic source clip (hips bob + spine swing), auto-mapping via
	/// <see cref="BoneMapper"/>, a full-pipeline bake through
	/// <see cref="RetargetBaker"/>, and world-trajectory assertions
	/// (proportion-scaled) on the baked <see cref="AnimationClipData"/> and
	/// on a persisted Unity clip resampled onto the target hierarchy.
	/// </summary>
	[TestFixture]
	public class RetargetBakerTests
	{
		private const float FRAME_RATE = 30f;

		private const float DURATION = 1f;

		private const int FRAME_COUNT = 31; // ceil(1 * 30) + 1

		private const float BAKED_TOLERANCE = 2e-3f;

		private const float RESAMPLED_TOLERANCE = 5e-3f;

		private static readonly string[] _sourceBones =
		{
			"Hips", "Spine", "Neck", "Head",
			"LeftArm", "LeftForeArm", "LeftHand"
		};

		private static readonly string[] _sourceParents =
		{
			null, "Hips", "Spine", "Neck",
			"Spine", "LeftArm", "LeftForeArm"
		};

		private static readonly Vector3[] _sourceOffsets =
		{
			new Vector3(0f, 1f, 0f),      // Hips
			new Vector3(0f, 0.3f, 0f),    // Spine
			new Vector3(0f, 0.2f, 0f),    // Neck
			new Vector3(0f, 0.15f, 0f),   // Head
			new Vector3(0.15f, 0.25f, 0f),// LeftArm
			new Vector3(0.25f, 0f, 0f),   // LeftForeArm
			new Vector3(0.25f, 0f, 0f)    // LeftHand
		};

		private static readonly string[] _targetBones =
		{
			"Pelvis", "Spine0", "Neck0", "Head",
			"L_UpperArm", "L_LowerArm", "L_Wrist"
		};

		private static readonly string[] _targetParents =
		{
			null, "Pelvis", "Spine0", "Neck0",
			"Spine0", "L_UpperArm", "L_LowerArm"
		};

		private GameObject _sourceRig;

		private GameObject _targetRig;

		private RetargetTrackComponent _sourceTrack;

		private RetargetSkeletonComponent _sourceSkeleton;

		private RetargetSkeletonComponent _targetSkeleton;

		[SetUp]
		public void SetUp()
		{
			_sourceRig = BuildRig("SourceRig", _sourceBones, _sourceParents, _sourceOffsets);

			_targetRig = BuildRig(
				"TargetRig",
				_targetBones,
				_targetParents,
				ScaledOffsets(2f)); // Target rig = 2× source proportions.

			_sourceRig.AddComponent<Animator>();

			_sourceTrack = _sourceRig.AddComponent<RetargetTrackComponent>();
			_sourceTrack.Clip = BuildSourceClip();

			_sourceSkeleton = _sourceRig.AddComponent<RetargetSkeletonComponent>();
			_sourceSkeleton.HipsBoneId = "Hips";

			_targetSkeleton = _targetRig.AddComponent<RetargetSkeletonComponent>();
			_targetSkeleton.HipsBoneId = "Pelvis";
		}

		[TearDown]
		public void TearDown()
		{
			if (_sourceRig != null)
			{
				UnityEngine.Object.DestroyImmediate(_sourceRig);
			}

			if (_targetRig != null)
			{
				UnityEngine.Object.DestroyImmediate(_targetRig);
			}
		}

		private static GameObject BuildRig(
			string rootName,
			string[] boneNames,
			string[] parentNames,
			Vector3[] localOffsets)
		{
			var root = new GameObject(rootName);

			var transforms = new System.Collections.Generic.Dictionary<string, Transform>();

			for (int i = 0; i < boneNames.Length; i++)
			{
				var bone = new GameObject(boneNames[i]);

				Transform parent = parentNames[i] != null
					? transforms[parentNames[i]]
					: root.transform;

				bone.transform.SetParent(parent, false);

				bone.transform.localPosition = localOffsets[i];

				transforms.Add(boneNames[i], bone.transform);
			}

			return root;
		}

		private static Vector3[] ScaledOffsets(float scale)
		{
			var result = new Vector3[_sourceOffsets.Length];

			for (int i = 0; i < _sourceOffsets.Length; i++)
			{
				result[i] = _sourceOffsets[i] * scale;
			}

			return result;
		}

		/// <summary>
		/// Synthetic source clip (1 s @ 30 fps): the hips bob +0.1 in Y and
		/// the spine swings 0 → 30° about Z (both linear).
		/// </summary>
		private static AnimationClip BuildSourceClip()
		{
			var clip = new AnimationClip { name = "Swing", frameRate = FRAME_RATE };

			clip.SetCurve(
				"Hips",
				typeof(Transform),
				"m_LocalPosition.y",
				new AnimationCurve(
					new Keyframe(0f, 1f, 0.1f, 0.1f),
					new Keyframe(1f, 1.1f, 0.1f, 0.1f)));

			clip.SetCurve(
				"Hips/Spine",
				typeof(Transform),
				"localEulerAnglesRaw.z",
				new AnimationCurve(
					new Keyframe(0f, 0f, 30f, 30f),
					new Keyframe(1f, 30f, 30f, 30f)));

			return clip;
		}

		private static float FrameTime(int frame)
		{
			return Mathf.Min(frame / FRAME_RATE, DURATION);
		}

		/// <summary>
		/// Records the source clip's world trajectory per frame (the
		/// expectation baseline: the target must reproduce it
		/// proportion-scaled).
		/// </summary>
		private NVector3[][] RecordSourceWorldTrajectory(SkeletonModel sourceModel)
		{
			var hips = new NVector3[FRAME_COUNT];
			var head = new NVector3[FRAME_COUNT];
			var hand = new NVector3[FRAME_COUNT];

			int hipsIndex = sourceModel.IndexOf("Hips");
			int headIndex = sourceModel.IndexOf("Hips/Spine/Neck/Head");
			int handIndex = sourceModel.IndexOf("Hips/Spine/LeftArm/LeftForeArm/LeftHand");

			using (var sampler = new TrackSamplerAdapter(_sourceTrack))
			{
				var pose = new PoseState(sourceModel);
				pose.CaptureRestFrom(sourceModel);

				for (int f = 0; f < FRAME_COUNT; f++)
				{
					sampler.Sample(FrameTime(f), sourceModel, pose);

					pose.EvaluateWorld();

					hips[f] = pose.WorldPositions[hipsIndex];
					head[f] = pose.WorldPositions[headIndex];
					hand[f] = pose.WorldPositions[handIndex];
				}
			}

			return new[] { hips, head, hand };
		}

		/// <summary>
		/// FK-evaluates the baked clip data on the target skeleton per
		/// frame and returns the hips/head/wrist world trajectories.
		/// </summary>
		private static NVector3[][] EvaluateClipOnTarget(
			AnimationClipData baked,
			SkeletonModel targetModel)
		{
			var hips = new NVector3[FRAME_COUNT];
			var head = new NVector3[FRAME_COUNT];
			var hand = new NVector3[FRAME_COUNT];

			int hipsIndex = targetModel.IndexOf("Pelvis");
			int headIndex = targetModel.IndexOf("Pelvis/Spine0/Neck0/Head");
			int handIndex = targetModel.IndexOf("Pelvis/Spine0/L_UpperArm/L_LowerArm/L_Wrist");

			SampledTrack track = SampledTrackConverter.FromClipData(
				baked,
				targetModel,
				FRAME_RATE);

			Assert.AreEqual(FRAME_COUNT, track.Frames.Length, "Baked frame count.");

			var pose = new PoseState(targetModel);

			for (int f = 0; f < FRAME_COUNT; f++)
			{
				for (int bone = 0; bone < targetModel.BoneCount; bone++)
				{
					pose.SetLocal(bone, track.Frames[f][bone]);
				}

				pose.EvaluateWorld();

				hips[f] = pose.WorldPositions[hipsIndex];
				head[f] = pose.WorldPositions[headIndex];
				hand[f] = pose.WorldPositions[handIndex];
			}

			return new[] { hips, head, hand };
		}

		private AnimationClipData BakeDefault(BoneMappingProfile profile)
		{
			using (var sampler = new TrackSamplerAdapter(_sourceTrack))
			{
				return RetargetBaker.Bake(
					_sourceSkeleton,
					sampler,
					_targetSkeleton,
					profile,
					settings: null,
					passes: null,
					frameRate: FRAME_RATE,
					clipName: "Baked");
			}
		}

		private static void AssertProportionScaled(
			NVector3[] sourceTrajectory,
			NVector3[] targetTrajectory,
			NVector3 sourceRestWorld,
			NVector3 targetRestWorld,
			float scale,
			float tolerance,
			string what)
		{
			for (int f = 0; f < FRAME_COUNT; f++)
			{
				NVector3 expected = targetRestWorld
					+ (sourceTrajectory[f] - sourceRestWorld) * scale;

				float error = NVector3.Distance(expected, targetTrajectory[f]);

				Assert.Less(
					error,
					tolerance,
					$"{what} world trajectory at frame {f} — expected " +
					$"{expected}, got {targetTrajectory[f]} (error {error}).");
			}
		}

		[Test]
		public void AutoMap_MapsAllBonesAcrossNames()
		{
			SkeletonModel sourceModel = _sourceSkeleton.BuildModel();
			SkeletonModel targetModel = _targetSkeleton.BuildModel();

			BoneMappingProfile profile =
				new BoneMapper().AutoMap(sourceModel, targetModel);

			AssertMapped(profile, "Hips", "Pelvis");
			AssertMapped(profile, "Hips/Spine", "Pelvis/Spine0");
			AssertMapped(profile, "Hips/Spine/Neck", "Pelvis/Spine0/Neck0");
			AssertMapped(profile, "Hips/Spine/Neck/Head", "Pelvis/Spine0/Neck0/Head");
			AssertMapped(profile, "Hips/Spine/LeftArm", "Pelvis/Spine0/L_UpperArm");
			AssertMapped(profile, "Hips/Spine/LeftArm/LeftForeArm", "Pelvis/Spine0/L_UpperArm/L_LowerArm");
			AssertMapped(profile, "Hips/Spine/LeftArm/LeftForeArm/LeftHand", "Pelvis/Spine0/L_UpperArm/L_LowerArm/L_Wrist");

			// The proportion scale is derived from the hips rest heights
			// (both models carry the hips binding from the components).
			Assert.AreEqual(1f, sourceModel.HipsRestHeight, 1e-4f, "Source hips rest height.");
			Assert.AreEqual(2f, targetModel.HipsRestHeight, 1e-4f, "Target hips rest height.");
		}

		private static void AssertMapped(
			BoneMappingProfile profile,
			string sourceBoneId,
			string expectedTargetBoneId)
		{
			foreach (BoneMappingEntry entry in profile.Entries)
			{
				if (entry.SourceBoneId == sourceBoneId)
				{
					Assert.AreEqual(
						expectedTargetBoneId,
						entry.TargetBoneId,
						$"Mapping of '{sourceBoneId}'.");

					return;
				}
			}

			Assert.Fail($"No mapping entry for source bone '{sourceBoneId}'.");
		}

		[Test]
		public void Bake_ThroughPipeline_ReproducesWorldMotion_ProportionScaled()
		{
			SkeletonModel sourceModel = _sourceSkeleton.BuildModel();
			SkeletonModel targetModel = _targetSkeleton.BuildModel();

			BoneMappingProfile profile =
				new BoneMapper().AutoMap(sourceModel, targetModel);

			// The expected world motion: the source clip sampled per frame.
			NVector3[][] sourceTrajectory = RecordSourceWorldTrajectory(sourceModel);

			AnimationClipData baked = BakeDefault(profile);

			Assert.AreEqual("Baked", baked.Name, "Clip name carried over.");
			Assert.AreEqual(DURATION, baked.Duration, 1e-4f, "Clip duration.");
			Assert.AreEqual(FRAME_RATE, baked.FrameRate, 1e-4f, "Clip frame rate.");

			NVector3[][] targetTrajectory = EvaluateClipOnTarget(baked, targetModel);

			float scale = targetModel.HipsRestHeight / sourceModel.HipsRestHeight;

			Assert.AreEqual(2f, scale, 1e-4f, "Proportion scale.");

			AssertProportionScaled(
				sourceTrajectory[0],
				targetTrajectory[0],
				sourceModel.RestWorldPositions[sourceModel.IndexOf("Hips")],
				targetModel.RestWorldPositions[targetModel.IndexOf("Pelvis")],
				scale,
				BAKED_TOLERANCE,
				"Hips");

			AssertProportionScaled(
				sourceTrajectory[1],
				targetTrajectory[1],
				sourceModel.RestWorldPositions[sourceModel.IndexOf("Hips/Spine/Neck/Head")],
				targetModel.RestWorldPositions[targetModel.IndexOf("Pelvis/Spine0/Neck0/Head")],
				scale,
				BAKED_TOLERANCE,
				"Head");

			AssertProportionScaled(
				sourceTrajectory[2],
				targetTrajectory[2],
				sourceModel.RestWorldPositions[sourceModel.IndexOf("Hips/Spine/LeftArm/LeftForeArm/LeftHand")],
				targetModel.RestWorldPositions[targetModel.IndexOf("Pelvis/Spine0/L_UpperArm/L_LowerArm/L_Wrist")],
				scale,
				BAKED_TOLERANCE,
				"Hand");
		}

		[Test]
		public void Bake_WithExplicitPasses_RunsThePipeline()
		{
			SkeletonModel sourceModel = _sourceSkeleton.BuildModel();
			SkeletonModel targetModel = _targetSkeleton.BuildModel();

			BoneMappingProfile profile =
				new BoneMapper().AutoMap(sourceModel, targetModel);

			var fkTransfer = new FkTransferPass();
			var curveBuild = new CurveBuildPass();

			AnimationClipData baked;

			using (var sampler = new TrackSamplerAdapter(_sourceTrack))
			{
				baked = RetargetBaker.Bake(
					_sourceSkeleton,
					sampler,
					_targetSkeleton,
					profile,
					settings: null,
					passes: new IPass[] { fkTransfer, curveBuild },
					frameRate: FRAME_RATE,
					clipName: "Explicit");
			}

			Assert.AreSame(baked, curveBuild.Result, "The caller-supplied CurveBuildPass owns the result.");

			SampledTrack track = SampledTrackConverter.FromClipData(
				baked,
				targetModel,
				FRAME_RATE);

			Assert.AreEqual(FRAME_COUNT, track.Frames.Length, "Frame count.");

			// The FK transfer ran: the pelvis carries the scaled hips bob
			// at the last frame (2.0 rest + 2 × 0.1).
			int pelvisIndex = targetModel.IndexOf("Pelvis");

			Assert.AreEqual(
				2.2f,
				track.Frames[FRAME_COUNT - 1][pelvisIndex].LocalPosition.Y,
				BAKED_TOLERANCE,
				"Pelvis local Y at the last frame carries the scaled bob.");
		}

		[Test]
		public void BakedClip_WrittenToAsset_ResamplesToSameTrajectory()
		{
			SkeletonModel sourceModel = _sourceSkeleton.BuildModel();
			SkeletonModel targetModel = _targetSkeleton.BuildModel();

			BoneMappingProfile profile =
				new BoneMapper().AutoMap(sourceModel, targetModel);

			AnimationClipData baked = BakeDefault(profile);

			NVector3[][] expected = EvaluateClipOnTarget(baked, targetModel);

			const string assetPath = "Assets/RetargetBakerTests_Temp.anim";

			try
			{
				AnimationClip clip = AnimationClipAssetWriter.Write(baked, assetPath);

				Assert.IsNotNull(clip, "Persisted clip.");

				var before = AnimationModeSampler.CaptureLocalTRS(_targetRig);

				bool wasInAnimationMode = AnimationMode.InAnimationMode();

				using (var sampler = new AnimationModeSampler(_targetRig, clip))
				{
					int hipsIndex = targetModel.IndexOf("Pelvis");
					int headIndex = targetModel.IndexOf("Pelvis/Spine0/Neck0/Head");
					int handIndex = targetModel.IndexOf("Pelvis/Spine0/L_UpperArm/L_LowerArm/L_Wrist");

					foreach (int frame in new[] { 0, 7, 15, 23, 30 })
					{
						sampler.Sample(FrameTime(frame));

						PoseState pose = _targetSkeleton.CapturePose();

						Assert.Less(
							NVector3.Distance(
								expected[0][frame],
								pose.WorldPositions[hipsIndex]),
							RESAMPLED_TOLERANCE,
							$"Resampled pelvis world position at frame {frame}.");

						Assert.Less(
							NVector3.Distance(
								expected[1][frame],
								pose.WorldPositions[headIndex]),
							RESAMPLED_TOLERANCE,
							$"Resampled head world position at frame {frame}.");

						Assert.Less(
							NVector3.Distance(
								expected[2][frame],
								pose.WorldPositions[handIndex]),
							RESAMPLED_TOLERANCE,
							$"Resampled wrist world position at frame {frame}.");
					}
				}

				Assert.AreEqual(
					wasInAnimationMode,
					AnimationMode.InAnimationMode(),
					"Animation mode released after resampling.");

				Assert.IsTrue(
					AnimationModeSampler.VerifyNoResidualState(before),
					"Resampling left residual transform state on the target rig.");
			}
			finally
			{
				AssetDatabase.DeleteAsset(assetPath);
			}
		}

		[Test]
		public void BakeToAsset_PersistsTheClip()
		{
			SkeletonModel sourceModel = _sourceSkeleton.BuildModel();
			SkeletonModel targetModel = _targetSkeleton.BuildModel();

			BoneMappingProfile profile =
				new BoneMapper().AutoMap(sourceModel, targetModel);

			const string assetPath = "Assets/RetargetBakerTests_BakeToAsset_Temp.anim";

			try
			{
				AnimationClip clip;

				using (var sampler = new TrackSamplerAdapter(_sourceTrack))
				{
					clip = RetargetBaker.BakeToAsset(
						_sourceSkeleton,
						sampler,
						_targetSkeleton,
						profile,
						settings: null,
						passes: null,
						frameRate: FRAME_RATE,
						assetPath: assetPath,
						clipName: "BakedToAsset");
				}

				Assert.IsNotNull(clip, "Baked clip.");
				Assert.IsTrue(
					AssetDatabase.Contains(clip),
					"The clip is persisted as an asset.");
			}
			finally
			{
				AssetDatabase.DeleteAsset(assetPath);
			}
		}
	}
}
