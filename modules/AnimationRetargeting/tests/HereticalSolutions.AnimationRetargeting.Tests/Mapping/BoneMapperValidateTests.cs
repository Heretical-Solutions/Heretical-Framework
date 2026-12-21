using System;
using System.Linq;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Mapping
{
	[TestFixture]
	public class BoneMapperValidateTests
	{
		private BoneMapper _mapper;

		[SetUp]
		public void SetUp()
		{
			_mapper = new BoneMapper();
		}

		#region Coverage

		[Test]
		public void Validate_Coverage_ReflectsMappedFraction()
		{
			// Minimal custom rig: 5 bones ("root", "basin", "torso",
			// "skull", "weapon_socket"); mapping covers root + basin.
			SkeletonModel source = TestSkeletons.BuildMinimalCustomRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			var profile = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "root",
						TargetBoneId = "root",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "basin",
						TargetBoneId = "basin",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					}
				}
			};

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			Assert.AreEqual(40f, report.Coverage, 1e-3f);

			// "torso" and "skull" are unmapped retarget-enabled deforming
			// bones; "weapon_socket" is a locator and must not be listed.
			CollectionAssert.AreEquivalent(
				new[] { "torso", "skull" },
				report.UnmappedDeformingBones);

			Assert.IsTrue(report.HasWarnings);
			Assert.IsFalse(report.HasErrors);
		}

		[Test]
		public void Validate_CompleteProfile_NoErrorsNoWarnings()
		{
			SkeletonModel source = TestSkeletons.BuildMixamoRig();
			SkeletonModel target = TestSkeletons.BuildBipedRig();

			BoneMappingProfile profile = _mapper.AutoMap(source, target);

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			// 22/24: the bare-named calf segments stay unmapped per the
			// never-guess rule.
			Assert.AreEqual(100f * 22 / 24, report.Coverage, 1e-3f);
			Assert.IsFalse(report.HasErrors);
			Assert.AreEqual(0, report.CyclesOrHierarchyConflicts.Length);
			Assert.AreEqual(0, report.AmbiguousMatches.Length);

			CollectionAssert.AreEquivalent(
				new[] { "mixamorig:LeftLeg", "mixamorig:RightLeg" },
				report.UnmappedDeformingBones);
		}

		#endregion

		#region Hierarchy conflicts

		[Test]
		public void Validate_HierarchyConflict_Flagged()
		{
			SkeletonModel source = TestSkeletons.BuildConflictSourceRig();
			SkeletonModel target = TestSkeletons.BuildConflictTargetRig();

			var profile = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "hips",
						TargetBoneId = "pelvis",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "torso",
						TargetBoneId = "shoulder",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "limb",
						TargetBoneId = "chest",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					}
				}
			};

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			// The limb's target ("chest") does not descend from the torso's
			// target ("shoulder"): one clear contradiction.
			Assert.IsTrue(report.HasErrors);

			Assert.AreEqual(1, report.CyclesOrHierarchyConflicts.Length);

			StringAssert.Contains(
				"limb",
				report.CyclesOrHierarchyConflicts[0]);
		}

		[Test]
		public void Validate_ConsistentHierarchy_NoConflicts()
		{
			SkeletonModel source = TestSkeletons.BuildConflictSourceRig();
			SkeletonModel target = TestSkeletons.BuildConflictTargetRig();

			var profile = new BoneMappingProfile
			{
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "hips",
						TargetBoneId = "pelvis",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "torso",
						TargetBoneId = "chest",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "limb",
						TargetBoneId = "shoulder",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					}
				}
			};

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			Assert.IsFalse(report.HasErrors);
			Assert.AreEqual(100f, report.Coverage, 1e-3f);
		}

		#endregion

		#region Invalid references

		[Test]
		public void Validate_InvalidReferences_ReportedAsErrors()
		{
			SkeletonModel source = TestSkeletons.BuildMinimalCustomRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			var profile = new BoneMappingProfile
			{
				Entries = new[]
				{
					// Unknown source bone.
					new BoneMappingEntry
					{
						SourceBoneId = "ghost",
						TargetBoneId = "root",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					// Unknown target bone.
					new BoneMappingEntry
					{
						SourceBoneId = "root",
						TargetBoneId = "ghost",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					// Valid mapping (keeps the conflict scope at the three
					// reference errors below/above).
					new BoneMappingEntry
					{
						SourceBoneId = "root",
						TargetBoneId = "root",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					new BoneMappingEntry
					{
						SourceBoneId = "basin",
						TargetBoneId = "basin",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					},
					// Duplicated source id (first occurrence wins).
					new BoneMappingEntry
					{
						SourceBoneId = "root",
						TargetBoneId = "basin",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f
					}
				}
			};

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			// Exactly the three reference errors: unknown source, unknown
			// target, duplicated source id.
			Assert.IsTrue(report.HasErrors);
			Assert.AreEqual(3, report.CyclesOrHierarchyConflicts.Length);
		}

		[Test]
		public void Validate_NullArguments_Throw()
		{
			SkeletonModel rig = TestSkeletons.BuildMinimalCustomRig();

			var profile = new BoneMappingProfile();

			Assert.Throws<ArgumentNullException>(
				() => _mapper.Validate(null, rig, profile));

			Assert.Throws<ArgumentNullException>(
				() => _mapper.Validate(rig, null, profile));

			Assert.Throws<ArgumentNullException>(
				() => _mapper.Validate(rig, rig, null));
		}

		[Test]
		public void Validate_NullEntriesArray_TreatedAsEmpty()
		{
			SkeletonModel source = TestSkeletons.BuildMinimalCustomRig();
			SkeletonModel target = TestSkeletons.BuildMinimalCustomRig();

			var profile = new BoneMappingProfile { Entries = null };

			MappingValidationReport report = _mapper.Validate(source, target, profile);

			Assert.AreEqual(0f, report.Coverage, 1e-3f);

			// All retarget-enabled deforming bones are unmapped; the locator
			// is not listed.
			Assert.AreEqual(4, report.UnmappedDeformingBones.Length);

			Assert.IsFalse(report.UnmappedDeformingBones.Contains("weapon_socket"));
		}

		#endregion
	}
}
