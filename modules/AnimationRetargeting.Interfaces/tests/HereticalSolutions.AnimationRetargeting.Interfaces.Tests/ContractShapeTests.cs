using System;
using System.Collections.Generic;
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
	/// Structural contract tests for the Animation retargeting interfaces
	/// package: the six retargeting seams (skeleton factory, bone mapper,
	/// pass, pass pipeline, locator resolver, animation sampler) that the
	/// implementation package, the DI binder, and the future Unity bridges
	/// bind to. These pin the contract shape (exported type set, namespaces,
	/// member presence, and signatures) so a rename or a removed member in
	/// a future revision fails here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

			Assert.That(
				method,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

			Assert.That(
				property,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return property;
		}

		private static FieldInfo RequireField(Type type, string name)
		{
			FieldInfo field = type.GetField(
				name,
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

			Assert.That(
				field,
				Is.Not.Null,
				$"'{type.Name}' must expose field '{name}'.");

			return field;
		}

		[Test]
		public void PackageExportsExactlyThePinnedTypeSurface()
		{
			Assembly package = typeof(ISkeletonFactory).Assembly;

			string[] exported = package.GetExportedTypes()
				.Select(type => type.FullName)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();

			string[] expected = new[]
			{
				"HereticalSolutions.AnimationRetargeting.Animation.IAnimationSampler",
				"HereticalSolutions.AnimationRetargeting.Animation.SampledTrack",
				"HereticalSolutions.AnimationRetargeting.Locators.ILocatorResolver",
				"HereticalSolutions.AnimationRetargeting.Locators.LocatorDefinition",
				"HereticalSolutions.AnimationRetargeting.Locators.LocatorTrack",
				"HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingEntry",
				"HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingProfile",
				"HereticalSolutions.AnimationRetargeting.Mapping.ChainMapping",
				"HereticalSolutions.AnimationRetargeting.Mapping.EChainSolver",
				"HereticalSolutions.AnimationRetargeting.Mapping.EMappingConfidence",
				"HereticalSolutions.AnimationRetargeting.Mapping.ERootMotionMode",
				"HereticalSolutions.AnimationRetargeting.Mapping.IBoneMapper",
				"HereticalSolutions.AnimationRetargeting.Mapping.MappingValidationReport",
				"HereticalSolutions.AnimationRetargeting.Mapping.RootMotionSettings",
				"HereticalSolutions.AnimationRetargeting.Passes.IPass",
				"HereticalSolutions.AnimationRetargeting.Passes.IPassPipeline",
				"HereticalSolutions.AnimationRetargeting.Passes.PassContext",
				"HereticalSolutions.AnimationRetargeting.Passes.PassMetric",
				"HereticalSolutions.AnimationRetargeting.Passes.PassMetrics",
				"HereticalSolutions.AnimationRetargeting.Retargeting.RetargetContext",
				"HereticalSolutions.AnimationRetargeting.Retargeting.RetargetSettings",
				"HereticalSolutions.AnimationRetargeting.Skeleton.BoneDefinition",
				"HereticalSolutions.AnimationRetargeting.Skeleton.BonePose",
				"HereticalSolutions.AnimationRetargeting.Skeleton.BoneRole",
				"HereticalSolutions.AnimationRetargeting.Skeleton.ISkeletonFactory",
				"HereticalSolutions.AnimationRetargeting.Skeleton.PoseState",
				"HereticalSolutions.AnimationRetargeting.Skeleton.SkeletonModel",
				"HereticalSolutions.AnimationRetargeting.Skeleton.SkeletonModel+AncestorWalker",
				"HereticalSolutions.AnimationRetargeting.Skeleton.SkeletonModel+DescendantWalker",
			}
			.OrderBy(name => name, StringComparer.Ordinal)
			.ToArray();

			Assert.That(exported, Is.EqualTo(expected));
		}

		[Test]
		public void SixContractsAreInterfacesInTheirCanonicalNamespaces()
		{
			Assert.That(typeof(ISkeletonFactory).IsInterface, Is.True);
			Assert.That(typeof(IBoneMapper).IsInterface, Is.True);
			Assert.That(typeof(IPass).IsInterface, Is.True);
			Assert.That(typeof(IPassPipeline).IsInterface, Is.True);
			Assert.That(typeof(ILocatorResolver).IsInterface, Is.True);
			Assert.That(typeof(IAnimationSampler).IsInterface, Is.True);

			Assert.That(typeof(ISkeletonFactory).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Skeleton"));
			Assert.That(typeof(IBoneMapper).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Mapping"));
			Assert.That(typeof(IPass).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Passes"));
			Assert.That(typeof(IPassPipeline).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Passes"));
			Assert.That(typeof(ILocatorResolver).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Locators"));
			Assert.That(typeof(IAnimationSampler).Namespace, Is.EqualTo("HereticalSolutions.AnimationRetargeting.Animation"));
		}

		[Test]
		public void ISkeletonFactorySignatureIsPinned()
		{
			MethodInfo create = RequireMethod(typeof(ISkeletonFactory), "Create");

			Assert.That(create.ReturnType, Is.EqualTo(typeof(SkeletonModel)));
			Assert.That(
				create.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(IReadOnlyList<BoneDefinition>), typeof(string) }));
		}

		[Test]
		public void IBoneMapperSignaturesArePinned()
		{
			MethodInfo autoMap = RequireMethod(typeof(IBoneMapper), "AutoMap");

			Assert.That(autoMap.ReturnType, Is.EqualTo(typeof(BoneMappingProfile)));
			Assert.That(
				autoMap.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(SkeletonModel), typeof(SkeletonModel), typeof(BoneMappingProfile) }));
			Assert.That(autoMap.GetParameters()[2].IsOptional, Is.True);
			Assert.That(autoMap.GetParameters()[2].DefaultValue, Is.Null);

			MethodInfo validate = RequireMethod(typeof(IBoneMapper), "Validate");

			Assert.That(validate.ReturnType, Is.EqualTo(typeof(MappingValidationReport)));
			Assert.That(
				validate.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(SkeletonModel), typeof(SkeletonModel), typeof(BoneMappingProfile) }));
		}

		[Test]
		public void IPassSignatureIsPinned()
		{
			Assert.That(RequireProperty(typeof(IPass), "Name").PropertyType, Is.EqualTo(typeof(string)));
			Assert.That(RequireProperty(typeof(IPass), "Enabled").PropertyType, Is.EqualTo(typeof(bool)));
			Assert.That(RequireProperty(typeof(IPass), "Enabled").CanWrite, Is.True);
			Assert.That(RequireProperty(typeof(IPass), "Order").PropertyType, Is.EqualTo(typeof(int)));

			MethodInfo apply = RequireMethod(typeof(IPass), "Apply");

			Assert.That(apply.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				apply.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(PassContext) }));
		}

		[Test]
		public void IPassPipelineSignatureIsPinned()
		{
			Assert.That(RequireProperty(typeof(IPassPipeline), "Context").PropertyType, Is.EqualTo(typeof(PassContext)));
			Assert.That(RequireProperty(typeof(IPassPipeline), "Passes").PropertyType, Is.EqualTo(typeof(IReadOnlyList<IPass>)));

			MethodInfo add = RequireMethod(typeof(IPassPipeline), "Add");

			Assert.That(add.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				add.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(IPass) }));

			MethodInfo remove = RequireMethod(typeof(IPassPipeline), "Remove");

			Assert.That(remove.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				remove.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(IPass) }));

			MethodInfo applyFrame = RequireMethod(typeof(IPassPipeline), "ApplyFrame");

			Assert.That(applyFrame.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(applyFrame.GetParameters(), Is.Empty);

			MethodInfo applyTrack = RequireMethod(typeof(IPassPipeline), "ApplyTrack");

			Assert.That(applyTrack.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				applyTrack.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(SampledTrack) }));
		}

		[Test]
		public void ILocatorResolverSignaturesArePinned()
		{
			MethodInfo bake = RequireMethod(typeof(ILocatorResolver), "Bake");

			Assert.That(bake.ReturnType, Is.EqualTo(typeof(LocatorTrack)));
			Assert.That(
				bake.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(LocatorDefinition), typeof(SkeletonModel), typeof(SampledTrack) }));

			MethodInfo evaluate = RequireMethod(typeof(ILocatorResolver), "Evaluate");

			Assert.That(evaluate.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				evaluate.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(LocatorDefinition), typeof(SkeletonModel), typeof(PoseState), typeof(int), typeof(System.Numerics.Vector3).MakeByRefType(), typeof(System.Numerics.Quaternion).MakeByRefType() }));
			Assert.That(evaluate.GetParameters()[4].IsOut, Is.True);
			Assert.That(evaluate.GetParameters()[5].IsOut, Is.True);
		}

		[Test]
		public void IAnimationSamplerSignatureIsPinned()
		{
			Assert.That(typeof(IAnimationSampler).GetInterfaces(), Is.EqualTo(new[] { typeof(IDisposable) }));
			Assert.That(RequireProperty(typeof(IAnimationSampler), "Duration").PropertyType, Is.EqualTo(typeof(float)));
			Assert.That(RequireProperty(typeof(IAnimationSampler), "FrameRate").PropertyType, Is.EqualTo(typeof(float)));

			MethodInfo sample = RequireMethod(typeof(IAnimationSampler), "Sample");

			Assert.That(sample.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(
				sample.GetParameters().Select(p => p.ParameterType).ToArray(),
				Is.EqualTo(new[] { typeof(float), typeof(SkeletonModel), typeof(PoseState) }));
		}

		[Test]
		public void DataModelTypesArePublicValueOrReferenceTypesAsDeclared()
		{
			Assert.That(typeof(SkeletonModel).IsClass, Is.True);
			Assert.That(typeof(PoseState).IsClass, Is.True);
			Assert.That(typeof(SampledTrack).IsClass, Is.True);
			Assert.That(typeof(BoneDefinition).IsClass, Is.True);
			Assert.That(typeof(BonePose).IsValueType, Is.True);
			Assert.That(typeof(BoneRole).IsEnum, Is.True);
			Assert.That(typeof(BoneMappingProfile).IsClass, Is.True);
			Assert.That(typeof(BoneMappingEntry).IsValueType, Is.True);
			Assert.That(typeof(ChainMapping).IsClass, Is.True);
			Assert.That(typeof(MappingValidationReport).IsClass, Is.True);
			Assert.That(typeof(RootMotionSettings).IsClass, Is.True);
			Assert.That(typeof(PassContext).IsClass, Is.True);
			Assert.That(typeof(PassMetric).IsValueType, Is.True);
			Assert.That(typeof(PassMetrics).IsClass, Is.True);
			Assert.That(typeof(RetargetContext).IsClass, Is.True);
			Assert.That(typeof(RetargetSettings).IsClass, Is.True);
			Assert.That(typeof(LocatorDefinition).IsClass, Is.True);
			Assert.That(typeof(LocatorTrack).IsClass, Is.True);
		}
	}
}