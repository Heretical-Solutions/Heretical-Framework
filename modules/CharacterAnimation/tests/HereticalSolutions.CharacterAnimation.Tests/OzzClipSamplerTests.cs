using System;

using HereticalSolutions.Ozz.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// Headless tests for the Ozz-backed clip sampler's managed validation paths.
	/// The native sampling path (a real ozz animation) is exercised by the
	/// engine-side integration; here the argument-validation seams are covered
	/// without the ozz native library.
	/// </summary>
	[TestFixture]
	public sealed class OzzClipSamplerTests
	{
		[Test]
		public void Ctor_NullBridge_Throws()
		{
			Assert.That(
				() => new OzzClipSampler(default(OzzAnimationHandle), null),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void Ctor_ZeroFrameRate_Throws()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			Assert.That(
				() => new OzzClipSampler(default(OzzAnimationHandle), bridge, 0f),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void Ctor_NegativeFrameRate_Throws()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			Assert.That(
				() => new OzzClipSampler(default(OzzAnimationHandle), bridge, -1f),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void Ctor_InvalidAnimation_Throws()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			Assert.That(
				() => new OzzClipSampler(default(OzzAnimationHandle), bridge, 30f),
				Throws.TypeOf<ArgumentException>());
		}
	}
}