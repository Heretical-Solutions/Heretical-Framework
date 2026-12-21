using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Interfaces.Tests
{
	/// <summary>
	/// Enum order pins for the Animation retargeting interfaces package.
	/// The retargeting serializer's wire format stores enum values as
	/// ordinals, so the declaration order of these enums is part of the
	/// wire contract: reordering or inserting a member would silently
	/// reinterpret existing payloads. These tests fail on any reorder.
	/// </summary>
	[TestFixture]
	public sealed class EnumContractTests
	{
		private static void AssertDeclaredOrder(Type enumType, params string[] names)
		{
			string[] declared = enumType.GetFields(BindingFlags.Public | BindingFlags.Static)
				.Where(field => field.IsLiteral)
				.OrderBy(field => field.GetRawConstantValue())
				.Select(field => field.Name)
				.ToArray();

			Assert.That(declared, Is.EqualTo(names));

			for (int i = 0; i < names.Length; i++)
			{
				Assert.That(
					(int)Enum.ToObject(enumType, i),
					Is.EqualTo(i),
					$"'{enumType.Name}.{names[i]}' must keep ordinal {i}.");
			}
		}

		[Test]
		public void BoneRoleOrderIsPinned()
		{
			AssertDeclaredOrder(typeof(BoneRole), "Deforming", "Locator", "IkTarget", "Helper");
		}

		[Test]
		public void EChainSolverOrderIsPinned()
		{
			AssertDeclaredOrder(
				typeof(EChainSolver),
				"Auto", "TwoBone", "Fabrik", "Dls", "Ccd", "GradientDescent");
		}

		[Test]
		public void EMappingConfidenceOrderIsPinned()
		{
			AssertDeclaredOrder(
				typeof(EMappingConfidence),
				"Manual", "High", "Medium", "Low", "Unmapped");
		}

		[Test]
		public void ERootMotionModeOrderIsPinned()
		{
			AssertDeclaredOrder(
				typeof(ERootMotionMode),
				"Keep", "InPlace", "ExtractToRoot");
		}
	}
}