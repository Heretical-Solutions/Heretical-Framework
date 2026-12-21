using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Interfaces.Tests
{
	/// <summary>
	/// Public member pins for the data model that ships with the Animation
	/// retargeting contracts. The DI binder, the implementation package,
	/// the serializer DTOs, and the future Unity bridges construct these
	/// types by member; a removed or retyped member fails here before any
	/// consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class DataModelContractTests
	{
		private static FieldInfo RequireField(Type type, string name)
		{
			FieldInfo field = type.GetField(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

		Assert.That(field, Is.Not.Null, $"'{type.Name}' must expose field '{name}'.");

			return field;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

		Assert.That(property, Is.Not.Null, $"'{type.Name}' must expose property '{name}'.");

			return property;
		}

		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

		Assert.That(method, Is.Not.Null, $"'{type.Name}' must expose method '{name}'.");

			return method;
		}

		[Test]
		public void BoneDefinitionFieldSurfaceIsPinned()
		{
		RequireField(typeof(BoneDefinition), "Id");
		RequireField(typeof(BoneDefinition), "Name");
		RequireField(typeof(BoneDefinition), "ParentIndex");
		RequireField(typeof(BoneDefinition), "RestLocalPosition");
		RequireField(typeof(BoneDefinition), "RestLocalRotation");
		RequireField(typeof(BoneDefinition), "RestLocalScale");
		RequireField(typeof(BoneDefinition), "Role");
		RequireField(typeof(BoneDefinition), "RetargetEnabled");
		}

		[Test]
		public void BonePoseFieldSurfaceIsPinned()
		{
		RequireField(typeof(BonePose), "LocalPosition");
		RequireField(typeof(BonePose), "LocalRotation");
		RequireField(typeof(BonePose), "LocalScale");
		RequireProperty(typeof(BonePose), "Default");
		}

		[Test]
		public void SkeletonModelSurfaceIsPinned()
		{
		RequireProperty(typeof(SkeletonModel), "Bones");
		RequireProperty(typeof(SkeletonModel), "BoneCount");
		RequireProperty(typeof(SkeletonModel), "RootBoneId");
		RequireProperty(typeof(SkeletonModel), "HipsBoneId");
		RequireProperty(typeof(SkeletonModel), "HipsRestHeight");
		RequireProperty(typeof(SkeletonModel), "RestWorldPositions");
		RequireProperty(typeof(SkeletonModel), "RestWorldRotations");
		RequireMethod(typeof(SkeletonModel), "IndexOf");
		RequireMethod(typeof(SkeletonModel), "Ancestors");
		RequireMethod(typeof(SkeletonModel), "Descendants");
		RequireMethod(typeof(SkeletonModel), "IsDescendantOf");
		}

		[Test]
		public void PoseStateSurfaceIsPinned()
		{
		RequireProperty(typeof(PoseState), "Skeleton");
		RequireProperty(typeof(PoseState), "Local");
		RequireProperty(typeof(PoseState), "WorldPositions");
		RequireProperty(typeof(PoseState), "WorldRotations");
		RequireProperty(typeof(PoseState), "IsDirty");
		RequireMethod(typeof(PoseState), "SetLocal");
		RequireMethod(typeof(PoseState), "EvaluateWorld");
		RequireMethod(typeof(PoseState), "CaptureRestFrom");
		RequireMethod(typeof(PoseState), "Clone");
		}

		[Test]
		public void SampledTrackSurfaceIsPinned()
		{
		RequireField(typeof(SampledTrack), "FrameRate");
		RequireField(typeof(SampledTrack), "Duration");
		RequireField(typeof(SampledTrack), "Frames");
		RequireMethod(typeof(SampledTrack), "Record");
		}

		[Test]
		public void MappingSurfaceIsPinned()
		{
		RequireField(typeof(BoneMappingEntry), "SourceBoneId");
		RequireField(typeof(BoneMappingEntry), "TargetBoneId");
		RequireField(typeof(BoneMappingEntry), "Confidence");
		RequireField(typeof(BoneMappingEntry), "Weight");

		RequireField(typeof(BoneMappingProfile), "Name");
		RequireField(typeof(BoneMappingProfile), "SourceSkeletonFingerprint");
		RequireField(typeof(BoneMappingProfile), "TargetSkeletonFingerprint");
		RequireField(typeof(BoneMappingProfile), "Entries");
		RequireField(typeof(BoneMappingProfile), "RootMotion");
		RequireField(typeof(BoneMappingProfile), "HipTranslationScale");
		RequireField(typeof(BoneMappingProfile), "OverrideHipScale");
		RequireField(typeof(BoneMappingProfile), "ChainMappings");
		RequireField(typeof(BoneMappingProfile), "SourceAlignmentRotations");
		RequireField(typeof(BoneMappingProfile), "TargetAlignmentRotations");
		RequireMethod(typeof(BoneMappingProfile), "ComputeFingerprint");

		RequireField(typeof(ChainMapping), "SourceChainBoneIds");
		RequireField(typeof(ChainMapping), "TargetChainBoneIds");
		RequireField(typeof(ChainMapping), "IntermediateWeights");
		RequireField(typeof(ChainMapping), "Solver");

		RequireField(typeof(RootMotionSettings), "Mode");
		RequireField(typeof(RootMotionSettings), "HorizontalScale");
		RequireField(typeof(RootMotionSettings), "VerticalScale");

		RequireField(typeof(MappingValidationReport), "Coverage");
		RequireField(typeof(MappingValidationReport), "UnmappedDeformingBones");
		RequireField(typeof(MappingValidationReport), "AmbiguousMatches");
		RequireField(typeof(MappingValidationReport), "CyclesOrHierarchyConflicts");
		RequireProperty(typeof(MappingValidationReport), "HasErrors");
		RequireProperty(typeof(MappingValidationReport), "HasWarnings");
		}

		[Test]
		public void RetargetingSurfaceIsPinned()
		{
		RequireField(typeof(RetargetContext), "Source");
		RequireField(typeof(RetargetContext), "SourcePose");
		RequireField(typeof(RetargetContext), "Target");
		RequireField(typeof(RetargetContext), "TargetPose");
		RequireField(typeof(RetargetContext), "Mapping");
		RequireField(typeof(RetargetContext), "Settings");
		RequireProperty(typeof(RetargetContext), "MappingEntryByTargetBone");
		RequireProperty(typeof(RetargetContext), "SourceBoneByTargetBone");
		RequireProperty(typeof(RetargetContext), "TargetWorldPositions");
		RequireProperty(typeof(RetargetContext), "TargetWorldRotations");
		RequireProperty(typeof(RetargetContext), "IsPrepared");
		RequireMethod(typeof(RetargetContext), "Prepare");
		RequireMethod(typeof(RetargetContext), "Invalidate");

		RequireField(typeof(RetargetSettings), "IncludeUnmappedAsRest");
		RequireField(typeof(RetargetSettings), "HelperFollowWeight");
		RequireField(typeof(RetargetSettings), "DefaultTolerance");
		}

		[Test]
		public void PassSurfaceIsPinned()
		{
		RequireProperty(typeof(PassContext), "Retarget");
		RequireProperty(typeof(PassContext), "SolverFactory");
		RequireProperty(typeof(PassContext), "Track");
		RequireProperty(typeof(PassContext), "FrameIndex");
		RequireProperty(typeof(PassContext), "FrameTime");
		RequireProperty(typeof(PassContext), "Metrics");
		RequireMethod(typeof(PassContext), "GetVectorScratch");
		RequireMethod(typeof(PassContext), "GetQuaternionScratch");
		RequireMethod(typeof(PassContext), "GetFloatScratch");

		RequireField(typeof(PassMetric), "PassName");
		RequireField(typeof(PassMetric), "Label");
		RequireField(typeof(PassMetric), "Text");
		RequireField(typeof(PassMetric), "Value");

		 RequireProperty(typeof(PassMetrics), "Entries");
		 int appendOverloads = typeof(PassMetrics)
			 .GetMethods(BindingFlags.Public | BindingFlags.Instance)
			 .Count(method => method.Name == "Append");
		 Assert.That(appendOverloads, Is.EqualTo(2));
		 RequireMethod(typeof(PassMetrics), "Clear");
		}

		[Test]
		public void LocatorSurfaceIsPinned()
		{
		RequireField(typeof(LocatorDefinition), "Id");
		RequireField(typeof(LocatorDefinition), "BoneId");
		RequireField(typeof(LocatorDefinition), "LocalOffset");
		RequireField(typeof(LocatorDefinition), "LocalRotationOffset");
		RequireField(typeof(LocatorDefinition), "IsDynamic");

		RequireField(typeof(LocatorTrack), "LocatorId");
		RequireField(typeof(LocatorTrack), "Positions");
		RequireField(typeof(LocatorTrack), "Rotations");
		RequireField(typeof(LocatorTrack), "FrameRate");
		}
	}
}
