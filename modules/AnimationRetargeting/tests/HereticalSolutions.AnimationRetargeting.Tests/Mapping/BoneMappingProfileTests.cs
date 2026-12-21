using System.Linq;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Mapping
{
	[TestFixture]
	public class BoneMappingProfileTests
	{
		#region Fingerprint

		[Test]
		public void Fingerprint_StableAcrossBoneOrdering()
		{
			SkeletonModel forward = TestSkeletons.BuildMixamoRig();

			// Same bone set, definitions in reverse order with parent
			// indices remapped (the factory re-sorts topologically; the
			// fingerprint hashes the name SET).
			BoneDefinition[] original = forward.Bones;

			var remapped = new BoneDefinition[original.Length];

			for (int i = 0; i < original.Length; i++)
			{
				BoneDefinition b = original[i];

				remapped[original.Length - 1 - i] = new BoneDefinition
				{
					Id = b.Id,
					Name = b.Name,
					ParentIndex = b.ParentIndex,
					RestLocalPosition = b.RestLocalPosition,
					RestLocalRotation = b.RestLocalRotation,
					RestLocalScale = b.RestLocalScale,
					Role = b.Role,
					RetargetEnabled = b.RetargetEnabled
				};
			}

			foreach (BoneDefinition b in remapped)
			{
				b.ParentIndex = b.ParentIndex < 0
					? -1
					: original.Length - 1 - b.ParentIndex;
			}

			var factory = new SkeletonFactory();

			SkeletonModel reversed = factory.Create(remapped, forward.RootBoneId);

			Assert.AreEqual(
				BoneMappingProfile.ComputeFingerprint(forward),
				BoneMappingProfile.ComputeFingerprint(reversed));
		}

		[Test]
		public void Fingerprint_DiffersBetweenRigs()
		{
			SkeletonModel mixamo = TestSkeletons.BuildMixamoRig();
			SkeletonModel biped = TestSkeletons.BuildBipedRig();
			SkeletonModel minimal = TestSkeletons.BuildMinimalCustomRig();

			string mixamoFingerprint = BoneMappingProfile.ComputeFingerprint(mixamo);
			string bipedFingerprint = BoneMappingProfile.ComputeFingerprint(biped);
			string minimalFingerprint = BoneMappingProfile.ComputeFingerprint(minimal);

			Assert.AreNotEqual(mixamoFingerprint, bipedFingerprint);
			Assert.AreNotEqual(mixamoFingerprint, minimalFingerprint);
			Assert.AreNotEqual(bipedFingerprint, minimalFingerprint);

			// 16 lowercase hex characters (64-bit FNV-1a).
			StringAssert.IsMatch("^[0-9a-f]{16}$", mixamoFingerprint);
		}

		#endregion

		#region Plain data round-trips

		[Test]
		public void RootMotionSettings_RoundTripsPlainData()
		{
			var settings = new RootMotionSettings
			{
				Mode = ERootMotionMode.ExtractToRoot,
				HorizontalScale = 0.75f,
				VerticalScale = 1.5f
			};

			Assert.AreEqual(ERootMotionMode.ExtractToRoot, settings.Mode);
			Assert.AreEqual(0.75f, settings.HorizontalScale);
			Assert.AreEqual(1.5f, settings.VerticalScale);

			// Defaults per spec.
			var defaults = new RootMotionSettings();

			Assert.AreEqual(ERootMotionMode.Keep, defaults.Mode);
			Assert.AreEqual(1f, defaults.HorizontalScale);
			Assert.AreEqual(1f, defaults.VerticalScale);
		}

		[Test]
		public void ChainMapping_RoundTripsPlainData()
		{
			var chain = new ChainMapping
			{
				SourceChainBoneIds = new[] { "neck", "head" },
				TargetChainBoneIds = new[] { "neck1", "neck2", "neck3", "head" },
				IntermediateWeights = new[] { 0.25f, 0.35f, 0.4f },
				Solver = EChainSolver.Dls
			};

			CollectionAssert.AreEqual(
				new[] { "neck", "head" },
				chain.SourceChainBoneIds);

			CollectionAssert.AreEqual(
				new[] { "neck1", "neck2", "neck3", "head" },
				chain.TargetChainBoneIds);

			CollectionAssert.AreEqual(
				new[] { 0.25f, 0.35f, 0.4f },
				chain.IntermediateWeights);

			Assert.AreEqual(EChainSolver.Dls, chain.Solver);

			// Defaults: uniform weights (null), automatic solver selection.
			var defaults = new ChainMapping();

			Assert.IsNull(defaults.IntermediateWeights);
			Assert.AreEqual(EChainSolver.Auto, defaults.Solver);
		}

		[Test]
		public void BoneMappingProfile_Defaults_AndAlignmentStorage()
		{
			var profile = new BoneMappingProfile
			{
				Name = "test",
				HipTranslationScale = 0.8f,
				OverrideHipScale = true
			};

			Assert.AreEqual("test", profile.Name);
			Assert.AreEqual(0.8f, profile.HipTranslationScale);
			Assert.IsTrue(profile.OverrideHipScale);

			// Calibration storage starts empty and is keyed by bone id.
			Assert.IsNotNull(profile.SourceAlignmentRotations);
			Assert.IsNotNull(profile.TargetAlignmentRotations);
			Assert.AreEqual(0, profile.SourceAlignmentRotations.Count);

			Quaternion alignment = Quaternion.CreateFromYawPitchRoll(0.1f, 0.2f, 0.3f);

			profile.SourceAlignmentRotations["hips"] = alignment;
			profile.TargetAlignmentRotations["pelvis"] = alignment;

			Assert.AreEqual(alignment, profile.SourceAlignmentRotations["hips"]);
			Assert.AreEqual(alignment, profile.TargetAlignmentRotations["pelvis"]);
		}

		#endregion
	}
}
