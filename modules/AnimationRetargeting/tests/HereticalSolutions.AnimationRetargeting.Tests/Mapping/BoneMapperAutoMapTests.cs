using System;
using System.Linq;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Mapping
{
	[TestFixture]
	public class BoneMapperAutoMapTests
	{
		private BoneMapper _mapper;

		[SetUp]
		public void SetUp()
		{
			_mapper = new BoneMapper();
		}

		#region Helpers

		private static BoneMappingEntry EntryFor(
			BoneMappingProfile profile,
			string sourceBoneId)
		{
			foreach (BoneMappingEntry entry in profile.Entries)
			{
				if (entry.SourceBoneId == sourceBoneId)
				{
					return entry;
				}
			}

			Assert.Fail($"No mapping entry for source bone '{sourceBoneId}'.");

			return default;
		}

		private static void AssertMapping(
			BoneMappingProfile profile,
			string sourceBoneId,
			string expectedTargetBoneId,
			EMappingConfidence expectedConfidence,
			float? expectedWeight = 1f)
		{
			BoneMappingEntry entry = EntryFor(profile, sourceBoneId);

			Assert.AreEqual(
				expectedTargetBoneId,
				entry.TargetBoneId,
				$"Target of '{sourceBoneId}'.");

			Assert.AreEqual(
				expectedConfidence,
				entry.Confidence,
				$"Confidence of '{sourceBoneId}'.");

			if (expectedWeight.HasValue)
			{
				Assert.AreEqual(
					expectedWeight.Value,
					entry.Weight,
					$"Weight of '{sourceBoneId}'.");
			}
		}

		#endregion

		#region Mixamo → Biped

		[Test]
		public void AutoMap_MixamoToBiped_AxialBones_MappedViaSynonyms()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"mixamorig:Hips",
				"Bip01 Pelvis",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"mixamorig:Spine",
				"Bip01 Spine",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"mixamorig:Spine1",
				"Bip01 Spine1",
				EMappingConfidence.High);

			// "mixamorig:Spine2" and "Bip01 Spine2" normalize identically
			// (prefixes/separators stripped), so the normalized rule claims
			// the pair at High before the synonym table runs.
			AssertMapping(
				profile,
				"mixamorig:Spine2",
				"Bip01 Spine2",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"mixamorig:Neck",
				"Bip01 Neck",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"mixamorig:Head",
				"Bip01 Head",
				EMappingConfidence.High);
		}

		[Test]
		public void AutoMap_MixamoToBiped_Arms_MappedViaSynonyms()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"mixamorig:LeftShoulder",
				"Bip01 L Clavicle",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"mixamorig:LeftArm",
				"Bip01 L UpperArm",
				EMappingConfidence.Medium);

			// "leftforearm" and "l forearm" normalize identically.
			AssertMapping(
				profile,
				"mixamorig:LeftForeArm",
				"Bip01 L Forearm",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"mixamorig:LeftHand",
				"Bip01 L Hand",
				EMappingConfidence.High);

			// Mixamo "LeftHandThumb1" (named finger, level 0) ≡ Biped
			// "L Finger0" (generic finger, level 0).
			AssertMapping(
				profile,
				"mixamorig:LeftHandThumb1",
				"Bip01 L Finger0",
				EMappingConfidence.Medium);
		}

		[Test]
		public void AutoMap_MixamoToBiped_Legs_MappedViaSynonyms()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"mixamorig:LeftUpLeg",
				"Bip01 L Thigh",
				EMappingConfidence.Medium);

			// The bare "leg" token is deliberately not a calf synonym
			// (unguessable segments stay unmapped per the never-guess rule).
			BoneMappingEntry leftLeg = EntryFor(profile, "mixamorig:LeftLeg");

			Assert.IsNull(leftLeg.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.Unmapped, leftLeg.Confidence);

			AssertMapping(
				profile,
				"mixamorig:LeftFoot",
				"Bip01 L Foot",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"mixamorig:LeftToeBase",
				"Bip01 L Toe0",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"mixamorig:RightToeBase",
				"Bip01 R Toe0",
				EMappingConfidence.Medium);
		}

		[Test]
		public void AutoMap_MixamoToBiped_ProfileMetadata_AndFullCoverage()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			Assert.AreEqual(
				source.BoneCount,
				profile.Entries.Length,
				"One entry per source bone.");

			// Every bone except the bare-named "LeftLeg"/"RightLeg" calf
			// segments maps (bare limb segments stay unmapped per the
			// never-guess rule).
			Assert.AreEqual(
				source.BoneCount - 2,
				profile.Entries.Count(e => e.TargetBoneId != null));

			Assert.AreEqual(
				BoneMappingProfile.ComputeFingerprint(source),
				profile.SourceSkeletonFingerprint);

			Assert.AreEqual(
				BoneMappingProfile.ComputeFingerprint(target),
				profile.TargetSkeletonFingerprint);

			// HipTranslationScale stays at the default: the mapper never
			// binds skeleton hips ids (HipsBoneId is set by
			// mapping/calibration, per SkeletonModel's docs), so the
			// ratio-based auto scale is deferred to the hips-binding stage
			// (documented deviation; the OverrideHipScale flag drives the
			// manual path).
			Assert.AreEqual(1f, profile.HipTranslationScale, 1e-5f);

			Assert.IsFalse(profile.OverrideHipScale);

			Assert.IsNotNull(profile.RootMotion);
			Assert.AreEqual(ERootMotionMode.Keep, profile.RootMotion.Mode);

			Assert.IsNotNull(profile.ChainMappings);
			Assert.AreEqual(0, profile.ChainMappings.Length);
		}

		[Test]
		public void AutoMap_MixamoToBiped_Validate_Clean()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			// 22/24: the bare-named "LeftLeg"/"RightLeg" calf segments stay
			// unmapped per the never-guess rule.
			Assert.AreEqual(100f * 22 / 24, report.Coverage, 1e-3f);
			Assert.IsFalse(report.HasErrors);

			CollectionAssert.AreEquivalent(
				new[] { "mixamorig:LeftLeg", "mixamorig:RightLeg" },
				report.UnmappedDeformingBones);
		}

		#endregion

		#region Biped → Mixamo

		[Test]
		public void AutoMap_BipedToMixamo_AxialBones_MappedViaSynonyms()
		{
			SkeletonModel source = TestSkeletons.BuildBipedRig();
			SkeletonModel target = TestSkeletons.BuildMixamoRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"Bip01 Pelvis",
				"mixamorig:Hips",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"Bip01 Spine",
				"mixamorig:Spine",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 Spine2",
				"mixamorig:Spine2",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 Neck",
				"mixamorig:Neck",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 Head",
				"mixamorig:Head",
				EMappingConfidence.High);
		}

		[Test]
		public void AutoMap_BipedToMixamo_Limbs_MappedViaSynonyms()
		{
			SkeletonModel source = TestSkeletons.BuildBipedRig();
			SkeletonModel target = TestSkeletons.BuildMixamoRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"Bip01 L Clavicle",
				"mixamorig:LeftShoulder",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"Bip01 L UpperArm",
				"mixamorig:LeftArm",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"Bip01 L Forearm",
				"mixamorig:LeftForeArm",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 L Hand",
				"mixamorig:LeftHand",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 L Finger0",
				"mixamorig:LeftHandThumb1",
				EMappingConfidence.Medium);

			AssertMapping(
				profile,
				"Bip01 L Thigh",
				"mixamorig:LeftUpLeg",
				EMappingConfidence.Medium);

			// The bare "leg" token is not a calf synonym (never-guess rule).
			BoneMappingEntry calf = EntryFor(profile, "Bip01 L Calf");

			Assert.IsNull(calf.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.Unmapped, calf.Confidence);

			AssertMapping(
				profile,
				"Bip01 L Foot",
				"mixamorig:LeftFoot",
				EMappingConfidence.High);

			AssertMapping(
				profile,
				"Bip01 L Toe0",
				"mixamorig:LeftToeBase",
				EMappingConfidence.Medium);
		}

		[Test]
		public void AutoMap_BipedToMixamo_Validate_Clean()
		{
			SkeletonModel source = TestSkeletons.BuildBipedRig();
			SkeletonModel target = TestSkeletons.BuildMixamoRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			// 22/24: the bare-named calf segments stay unmapped per the
			// never-guess rule.
			Assert.AreEqual(100f * 22 / 24, report.Coverage, 1e-3f);
			Assert.IsFalse(report.HasErrors);

			CollectionAssert.AreEquivalent(
				new[] { "Bip01 L Calf", "Bip01 R Calf" },
				report.UnmappedDeformingBones);
		}

		#endregion

		#region Preset seed

		[Test]
		public void AutoMap_PresetEntry_CopiedWithConfidencePreserved()
		{
			SkeletonModel source = TestSkeletons.BuildMinimalCustomRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			var preset = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "basin",
						TargetBoneId = "torso",
						Confidence = EMappingConfidence.Manual,
						Weight = 0.5f
					}
				}
			};

			BoneMappingProfile profile = _mapper.AutoMap(source, target, preset);

			AssertMapping(
				profile,
				"basin",
				"torso",
				EMappingConfidence.Manual,
				expectedWeight: 0.5f);
		}

		[Test]
		public void AutoMap_PresetEntryWithUnknownBones_Dropped()
		{
			SkeletonModel source = TestSkeletons.BuildMinimalCustomRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			var preset = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "ghost_source",
						TargetBoneId = "torso",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "basin",
						TargetBoneId = "ghost_target",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					}
				}
			};

			BoneMappingProfile profile = _mapper.AutoMap(source, target, preset);

			// Only one entry per source bone; nothing references ghosts.
			Assert.AreEqual(source.BoneCount, profile.Entries.Length);

			Assert.IsTrue(
				profile.Entries.All(e => e.SourceBoneId != "ghost_source"));

			Assert.IsTrue(
				profile.Entries.All(e => e.TargetBoneId != "ghost_target"));

			// The stale-target entry falls through to the heuristics; the
			// rigs are identical, so "basin" still maps — by exact name.
			AssertMapping(
				profile,
				"basin",
				"basin",
				EMappingConfidence.High);
		}

		#endregion

		#region Shoulder ambiguity

		[Test]
		public void AutoMap_ShoulderAmbiguity_TopologyRuleApplied()
		{
			SkeletonModel source = TestSkeletons.BuildShoulderAmbiguousRig();
			SkeletonModel target = TestSkeletons.BuildShoulderAmbiguousTargetRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			// The clavicle-sense shoulder hangs off the spine chain.
			AssertMapping(
				profile,
				"mixamorig:LeftShoulder",
				"Bip01 L Clavicle",
				EMappingConfidence.Medium);

			// The arm-sense "Shoulder" hangs off the clavicle sense and has
			// a forearm child: topology resolves it to the upperarm sense at
			// Medium (only the hint-free prefer-clavicle fallback is Low).
			AssertMapping(
				profile,
				"Shoulder",
				"Bip01 L UpperArm",
				EMappingConfidence.Medium);

			MappingValidationReport report =
				_mapper.Validate(source, target, profile);

			// Fully disambiguated: nothing ambiguous remains.
			Assert.IsFalse(report.HasWarnings);
			Assert.IsFalse(report.HasErrors);
		}

		[Test]
		public void AutoMap_ShoulderAmbiguity_NoTopology_PrefersClavicleAtLow()
		{
			SkeletonModel source = TestSkeletons.BuildShoulderNoTopologyRig();
			SkeletonModel target = TestSkeletons.BuildShoulderNoTopologyTargetRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(
				profile,
				"mixamorig:LeftShoulder",
				"Bip01 L Clavicle",
				EMappingConfidence.Low);

			MappingValidationReport report =
				_mapper.Validate(source, target, profile);

			Assert.IsTrue(report.HasWarnings);

			Assert.IsTrue(
				report.AmbiguousMatches.Any(n => n.Contains("shoulder")),
				"An ambiguity note explains the prefer-clavicle fallback.");
		}

		#endregion

		#region Duplicate target collision

		[Test]
		public void AutoMap_DuplicateTargetCollision_HigherConfidenceWins()
		{
			SkeletonModel source = TestSkeletons.BuildNormalizedCollisionRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			// Two preset entries claim the same target bone at different
			// confidences; the higher-confidence one must win.
			var preset = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "Bip01 Pelvis",
						TargetBoneId = "torso",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "Bip01 Spine1",
						TargetBoneId = "torso",
						Confidence = EMappingConfidence.Low,
						Weight = 1f
					}
				}
			};

			BoneMappingProfile profile = _mapper.AutoMap(source, target, preset);

			AssertMapping(
				profile,
				"Bip01 Pelvis",
				"torso",
				EMappingConfidence.Manual);

			// The lower-confidence challenger loses and stays unmapped.
			BoneMappingEntry loser = EntryFor(profile, "Bip01 Spine1");

			Assert.IsNull(loser.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.Unmapped, loser.Confidence);

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			Assert.IsTrue(
				report.AmbiguousMatches.Any(n => n.Contains("collision")),
				"The lost collision is recorded.");
		}

		[Test]
		public void AutoMap_DuplicateTargetCollision_EqualConfidence_EarlierBoneWins()
		{
			SkeletonModel source = TestSkeletons.BuildNormalizedCollisionRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			// "Bip01 Spine1" and "Bip01 Spine 1" both normalize to "spine1";
			// the target has exactly one "spine1" bone.
			SkeletonModel spineTarget = TestSkeletons.Build(
				("root", null, Vector3.Zero),
				("pelvis", "root", new Vector3(0f, 1f, 0f)),
				("spine1", "pelvis", new Vector3(0f, 0.10f, 0f)));

			BoneMappingProfile profile = _mapper.AutoMap(source, spineTarget);

			int mappedCount = profile.Entries.Count(e => e.TargetBoneId == "spine1");

			Assert.AreEqual(1, mappedCount, "Exactly one winner owns the target.");

			BoneMappingEntry first = EntryFor(profile, "Bip01 Spine1");
			BoneMappingEntry second = EntryFor(profile, "Bip01 Spine 1");

			Assert.AreEqual("spine1", first.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.High, first.Confidence);

			Assert.IsNull(second.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.Unmapped, second.Confidence);

			MappingValidationReport report = _mapper.Validate(source, spineTarget, profile);

			Assert.IsTrue(
				report.AmbiguousMatches.Any(n => n.Contains("collision")),
				"The lost collision is recorded.");
		}

		#endregion

		#region Structural matching

		[Test]
		public void AutoMap_Structural_SingleChildChainsMapInOrder()
		{
			SkeletonModel source = TestSkeletons.BuildStructuralSourceRig();
			SkeletonModel target = TestSkeletons.BuildStructuralTargetRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			// Endpoints map via synonyms/exact; the fillers are structural.
			AssertMapping(profile, "hips", "pelvis", EMappingConfidence.Medium);
			AssertMapping(profile, "spine", "spine", EMappingConfidence.High);
			AssertMapping(profile, "neck", "neck", EMappingConfidence.High);
			AssertMapping(profile, "head", "head", EMappingConfidence.High);

			AssertMapping(
				profile,
				"link_x",
				"spine_extra_a",
				EMappingConfidence.Low);

			AssertMapping(
				profile,
				"link_y",
				"spine_extra_b",
				EMappingConfidence.Low);
		}

		[Test]
		public void AutoMap_Structural_BranchOnTargetChain_StaysUnmapped()
		{
			SkeletonModel source = TestSkeletons.BuildStructuralBranchSourceRig();
			SkeletonModel target = TestSkeletons.BuildStructuralBranchTargetRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			AssertMapping(profile, "hips", "pelvis", EMappingConfidence.Medium);
			AssertMapping(profile, "spine", "spine", EMappingConfidence.High);
			AssertMapping(profile, "neck", "neck", EMappingConfidence.High);

			// The target interior bone branches ("neck_side"), so the strict
			// single-child requirement fails and the source filler stays
			// unmapped.
			BoneMappingEntry filler = EntryFor(profile, "link_a");

			Assert.IsNull(filler.TargetBoneId);
			Assert.AreEqual(EMappingConfidence.Unmapped, filler.Confidence);
		}

		#endregion

		#region Argument validation

		[Test]
		public void AutoMap_NullArguments_Throw()
		{
			SkeletonModel rig = TestSkeletons.BuildMinimalCustomRig();

			Assert.Throws<ArgumentNullException>(
				() => _mapper.AutoMap(null, rig));

			Assert.Throws<ArgumentNullException>(
				() => _mapper.AutoMap(rig, null));
		}

		#endregion
	}
}
