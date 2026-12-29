using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.CharacterAnimation;

using NUnit.Framework;

namespace HereticalSolutions.CharacterAnimation.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the unified character-animation contract:
	/// the <see cref="ICharacterAnimator"/> per-frame seam and the
	/// <see cref="CharacterIkTarget"/> runtime target carrier. These pin the
	/// contract shape (exported type set, namespaces, member presence, and
	/// signatures) so a rename or a removed member in a future revision fails
	/// here before any consumer breaks.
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
		public void CharacterAnimator_IsInterface_InContractNamespace()
		{
			Type type = typeof(ICharacterAnimator);

			Assert.That(type.IsInterface, Is.True);
			Assert.That(type.Namespace, Is.EqualTo("HereticalSolutions.CharacterAnimation"));
			Assert.That(
				type.Assembly.GetName().Name,
				Is.EqualTo("HereticalSolutions.CharacterAnimation.Interfaces"));
		}

		[Test]
		public void CharacterAnimator_ExposesUnifiedPipelineMembers()
		{
			Type type = typeof(ICharacterAnimator);

			// The skeleton/clip/pose/target seams.
			Assert.That(
				RequireProperty(type, nameof(ICharacterAnimator.Skeleton)).PropertyType,
				Is.EqualTo(typeof(SkeletonModel)));
			Assert.That(
				RequireProperty(type, nameof(ICharacterAnimator.ClipSource)).PropertyType,
				Is.EqualTo(typeof(IAnimationSampler)));
			Assert.That(
				RequireProperty(type, nameof(ICharacterAnimator.Pose)).PropertyType,
				Is.EqualTo(typeof(PoseState)));
			Assert.That(
				RequireProperty(type, nameof(ICharacterAnimator.IkTargets)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyList<CharacterIkTarget>)));

			// Target management + the per-frame evaluate seam.
			MethodInfo setTarget = RequireMethod(type, nameof(ICharacterAnimator.SetIkTarget));
			Assert.That(setTarget.GetParameters(), Has.Length.EqualTo(1));
			Assert.That(
				setTarget.GetParameters()[0].ParameterType,
				Is.EqualTo(typeof(CharacterIkTarget)));

			MethodInfo removeTarget = RequireMethod(type, nameof(ICharacterAnimator.RemoveIkTarget));
			Assert.That(removeTarget.GetParameters(), Has.Length.EqualTo(1));
			Assert.That(
				removeTarget.GetParameters()[0].ParameterType,
				Is.EqualTo(typeof(string)));
			Assert.That(removeTarget.ReturnType, Is.EqualTo(typeof(bool)));

			MethodInfo evaluate = RequireMethod(type, nameof(ICharacterAnimator.Evaluate));
			Assert.That(evaluate.GetParameters(), Has.Length.EqualTo(1));
			Assert.That(
				evaluate.GetParameters()[0].ParameterType,
				Is.EqualTo(typeof(float)));
			Assert.That(evaluate.ReturnType, Is.EqualTo(typeof(void)));
		}

		[Test]
		public void CharacterIkTarget_IsSealedClass_InContractNamespace()
		{
			Type type = typeof(CharacterIkTarget);

			Assert.That(type.IsClass, Is.True);
			Assert.That(type.IsSealed, Is.True);
			Assert.That(type.Namespace, Is.EqualTo("HereticalSolutions.CharacterAnimation"));
		}

		[Test]
		public void CharacterIkTarget_ExposesRuntimeTargetFields()
		{
			Type type = typeof(CharacterIkTarget);

			Assert.That(RequireField(type, nameof(CharacterIkTarget.Label)).FieldType, Is.EqualTo(typeof(string)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.ChainBoneIds)).FieldType,
				Is.EqualTo(typeof(string[])));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.GoalPosition)).FieldType,
				Is.EqualTo(typeof(Vector3)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.HasRotationGoal)).FieldType,
				Is.EqualTo(typeof(bool)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.GoalRotation)).FieldType,
				Is.EqualTo(typeof(Quaternion)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.RotationGoalWeight)).FieldType,
				Is.EqualTo(typeof(float)));
			Assert.That(RequireField(type, nameof(CharacterIkTarget.HasPole)).FieldType, Is.EqualTo(typeof(bool)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.PolePosition)).FieldType,
				Is.EqualTo(typeof(Vector3)));
			Assert.That(
				RequireField(type, nameof(CharacterIkTarget.Solver)).FieldType,
				Is.EqualTo(typeof(EChainSolver)));
			Assert.That(RequireField(type, nameof(CharacterIkTarget.Weight)).FieldType, Is.EqualTo(typeof(float)));
			Assert.That(RequireField(type, nameof(CharacterIkTarget.Enabled)).FieldType, Is.EqualTo(typeof(bool)));
		}

		[Test]
		public void CharacterIkTarget_Defaults_AreSane()
		{
			var target = new CharacterIkTarget();

			Assert.That(target.Solver, Is.EqualTo(EChainSolver.Auto));
			Assert.That(target.Weight, Is.EqualTo(1f));
			Assert.That(target.Enabled, Is.True);
			Assert.That(target.RotationGoalWeight, Is.EqualTo(1f));
			Assert.That(target.HasRotationGoal, Is.False);
			Assert.That(target.HasPole, Is.False);
		}

		[Test]
		public void ContractPackage_DependsOnlyOnRetargetingInterfaces()
		{
			// The contract assembly must not reference the implementation
			// assemblies (Ozz/AnimationRetargeting/IK impl): it is the contracts
			// rung. Its only first-party reference is AnimationRetargeting.Interfaces.
			Assembly assembly = typeof(ICharacterAnimator).Assembly;

			string[] referenced = assembly.GetReferencedAssemblies()
				.Select(reference => reference.Name)
				.Where(name => name != null && name.StartsWith("HereticalSolutions", StringComparison.Ordinal))
				.ToArray();

			Assert.That(
				referenced,
				Is.EquivalentTo(new[] { "HereticalSolutions.AnimationRetargeting.Interfaces" }));
		}
	}
}