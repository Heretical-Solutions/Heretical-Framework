using HereticalSolutions.Animation.Channels;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Channels
{
	[TestFixture]
	public class ChannelBindingTests
	{
		[Test]
		public void Equality_SameFields_AreEqual()
		{
			var a = new ChannelBinding(
				"spine",
				EChannelProperty.Custom,
				"material.color");

			var b = new ChannelBinding(
				"spine",
				EChannelProperty.Custom,
				"material.color");

			Assert.IsTrue(a == b);
			Assert.IsFalse(a != b);
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
		}

		[Test]
		public void Equality_DifferentTargetId_NotEqual()
		{
			var a = new ChannelBinding("spine", EChannelProperty.LocalPosition);
			var b = new ChannelBinding("hips", EChannelProperty.LocalPosition);

			Assert.IsFalse(a == b);
			Assert.IsTrue(a != b);
		}

		[Test]
		public void Equality_DifferentProperty_NotEqual()
		{
			var a = new ChannelBinding("spine", EChannelProperty.LocalPosition);
			var b = new ChannelBinding("spine", EChannelProperty.LocalScale);

			Assert.IsTrue(a != b);
		}

		[Test]
		public void Equality_DifferentCustomProperty_NotEqual()
		{
			var a = new ChannelBinding("spine", EChannelProperty.Custom, "blendShape.a");
			var b = new ChannelBinding("spine", EChannelProperty.Custom, "blendShape.b");

			Assert.IsTrue(a != b);
		}

		[Test]
		public void Equality_NullCustomProperty_MatchesNullOnly()
		{
			var a = new ChannelBinding("spine", EChannelProperty.LocalPosition, null);
			var b = new ChannelBinding("spine", EChannelProperty.LocalPosition, null);
			var c = new ChannelBinding("spine", EChannelProperty.LocalPosition, "x");

			Assert.IsTrue(a == b);
			Assert.IsTrue(a != c);
		}
	}

	[TestFixture]
	public class ChannelMaskTests
	{
		[Test]
		public void Matches_NullFilters_MatchEverything()
		{
			var mask = new ChannelMask();

			Assert.IsTrue(mask.Matches(
				new ChannelBinding("any", EChannelProperty.LocalPosition)));
			Assert.IsTrue(mask.Matches(
				new ChannelBinding("other", EChannelProperty.Custom, "material.color")));
		}

		[Test]
		public void Matches_EmptyTargetSet_MatchesNothing()
		{
			var mask = new ChannelMask
			{
				TargetIds = new System.Collections.Generic.HashSet<string>(),
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalPosition)));
		}

		[Test]
		public void Matches_TargetIdInSet_Passes()
		{
			var mask = new ChannelMask
			{
				TargetIds = new System.Collections.Generic.HashSet<string> { "spine" },
			};

			Assert.IsTrue(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalPosition)));
		}

		[Test]
		public void Matches_TargetIdNotInSet_Fails()
		{
			var mask = new ChannelMask
			{
				TargetIds = new System.Collections.Generic.HashSet<string> { "spine" },
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("hips", EChannelProperty.LocalPosition)));
		}

		[Test]
		public void Matches_PropertyInSet_Passes()
		{
			var mask = new ChannelMask
			{
				Properties = new System.Collections.Generic.HashSet<EChannelProperty>
				{
					EChannelProperty.LocalRotation,
				},
			};

			Assert.IsTrue(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalRotation)));
		}

		[Test]
		public void Matches_PropertyNotInSet_Fails()
		{
			var mask = new ChannelMask
			{
				Properties = new System.Collections.Generic.HashSet<EChannelProperty>
				{
					EChannelProperty.LocalRotation,
				},
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalPosition)));
		}

		[Test]
		public void Matches_CustomSubstringMatches_Passes()
		{
			var mask = new ChannelMask
			{
				CustomPropertyContains = "color",
			};

			Assert.IsTrue(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.Custom, "material.color.r")));
		}

		[Test]
		public void Matches_CustomSubstringMisses_Fails()
		{
			var mask = new ChannelMask
			{
				CustomPropertyContains = "color",
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.Custom, "blendShape.x")));
		}

		[Test]
		public void Matches_CustomSubstringIgnored_ForNonCustomBindings()
		{
			// The substring filter only applies to Custom bindings; a
			// non-custom binding passes regardless.
			var mask = new ChannelMask
			{
				CustomPropertyContains = "color",
			};

			Assert.IsTrue(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalPosition)));
		}

		[Test]
		public void Matches_CustomBindingWithNullCustomProperty_Fails()
		{
			var mask = new ChannelMask
			{
				CustomPropertyContains = "color",
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.Custom, null)));
		}

		[Test]
		public void Matches_AndSemantics_AllFiltersMustPass()
		{
			var mask = new ChannelMask
			{
				TargetIds = new System.Collections.Generic.HashSet<string> { "mat" },
				Properties = new System.Collections.Generic.HashSet<EChannelProperty>
				{
					EChannelProperty.Custom,
				},
				CustomPropertyContains = "color",
			};

			// All pass.
			Assert.IsTrue(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.Custom, "material.color")));

			// Target id fails.
			Assert.IsFalse(mask.Matches(
				new ChannelBinding("other", EChannelProperty.Custom, "material.color")));

			// Property fails.
			Assert.IsFalse(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.LocalPosition, null)));

			// Substring fails.
			Assert.IsFalse(mask.Matches(
				new ChannelBinding("mat", EChannelProperty.Custom, "blendShape.x")));
		}

		[Test]
		public void Matches_CaseSensitive()
		{
			var mask = new ChannelMask
			{
				TargetIds = new System.Collections.Generic.HashSet<string> { "Spine" },
			};

			Assert.IsFalse(mask.Matches(
				new ChannelBinding("spine", EChannelProperty.LocalPosition)));
		}
	}
}
