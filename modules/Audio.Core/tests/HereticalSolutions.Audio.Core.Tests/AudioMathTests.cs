using System;
using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>Behavioral tests for the engine's distance/Doppler/alignment math helpers.</summary>
	[TestFixture]
	public class AudioMathTests
	{
		[Test]
		public void InverseSquare_FullsAtMinDistanceAndFallsAsOneOverD()
		{
			Assert.That(AudioMath.InverseSquare(0.5f, 1f), Is.EqualTo(1f), "below min distance");
			Assert.That(AudioMath.InverseSquare(1f, 1f), Is.EqualTo(1f), "at min distance");
			Assert.That(AudioMath.InverseSquare(2f, 1f), Is.EqualTo(0.5f));
			Assert.That(AudioMath.InverseSquare(4f, 2f), Is.EqualTo(0.5f));
		}

		[Test]
		public void Linear_RampsOneToZeroAcrossTheRange()
		{
			Assert.That(AudioMath.Linear(0.5f, 1f, 3f), Is.EqualTo(1f));
			Assert.That(AudioMath.Linear(1f, 1f, 3f), Is.EqualTo(1f));
			Assert.That(AudioMath.Linear(2f, 1f, 3f), Is.EqualTo(0.5f));
			Assert.That(AudioMath.Linear(3f, 1f, 3f), Is.EqualTo(0f));
			Assert.That(AudioMath.Linear(10f, 1f, 3f), Is.EqualTo(0f));
		}

		[Test]
		public void Exponential_FallsAsPowerOfOneAndAHalf()
		{
			Assert.That(AudioMath.Exponential(0.5f, 1f), Is.EqualTo(1f));
			Assert.That(AudioMath.Exponential(1f, 1f), Is.EqualTo(1f));
			Assert.That(AudioMath.Exponential(2f, 1f), Is.EqualTo(Math.Pow(0.5, 1.5)).Within(1e-6));
		}

		[Test]
		public void Doppler_FollowsTheClassicalFactor()
		{
			Assert.That(AudioMath.Doppler(0f, 343f), Is.EqualTo(1f));
			Assert.That(AudioMath.Doppler(170f, 343f), Is.EqualTo(343f / 173f).Within(1e-6));
			Assert.That(AudioMath.Doppler(-100f, 343f), Is.EqualTo(343f / 443f).Within(1e-6));
			Assert.That(AudioMath.ComputeDoppler(170f, 343f), Is.EqualTo(AudioMath.Doppler(170f, 343f)));
		}

		[Test]
		public void DistanceToAttenuation_DispatchesOnModel()
		{
			Assert.That(AudioMath.DistanceToAttenuation(5f, 1f, 10f, DistanceModel.None, 1f), Is.EqualTo(1f));
			Assert.That(AudioMath.DistanceToAttenuation(2f, 1f, 10f, DistanceModel.Inverse, 1f), Is.EqualTo(0.5f));
			Assert.That(AudioMath.DistanceToAttenuation(5.5f, 1f, 10f, DistanceModel.Linear, 1f), Is.EqualTo(0.5f));
			Assert.That(
				AudioMath.DistanceToAttenuation(2f, 1f, 10f, DistanceModel.Exponential, 1f),
				Is.EqualTo(Math.Pow(0.5, 1.5)).Within(1e-6));
		}

		[Test]
		public void DistanceToAttenuation_UnknownModelFallsBackToUnity()
		{
			Assert.That(AudioMath.DistanceToAttenuation(5f, 1f, 10f, (DistanceModel)99, 1f), Is.EqualTo(1f));
		}

		[Test]
		public void ApplyRolloff_ClampsToUnitInterval()
		{
			Assert.That(AudioMath.ApplyRolloff(0.5f, 0.5f), Is.EqualTo(0.25f));
			Assert.That(AudioMath.ApplyRolloff(2f, 1f), Is.EqualTo(1f));
			Assert.That(AudioMath.ApplyRolloff(-1f, 1f), Is.EqualTo(0f));
			Assert.That(AudioMath.ApplyRolloff(1f, 3f), Is.EqualTo(1f));
		}

		[Test]
		public void ComputeAlignment_ReturnsClampedCosineSimilarity()
		{
			Assert.That(AudioMath.ComputeAlignment(new Vector3(1, 0, 0), new Vector3(2, 0, 0)), Is.EqualTo(1f));
			Assert.That(AudioMath.ComputeAlignment(new Vector3(1, 0, 0), new Vector3(-3, 0, 0)), Is.EqualTo(-1f));
			Assert.That(AudioMath.ComputeAlignment(new Vector3(1, 0, 0), new Vector3(0, 5, 0)), Is.EqualTo(0f));
			Assert.That(AudioMath.ComputeAlignment(new Vector3(0, 0, 0), new Vector3(1, 0, 0)), Is.EqualTo(0f));
			Assert.That(AudioMath.ComputeAlignment(new Vector3(1, 0, 0), new Vector3(0, 0, 0)), Is.EqualTo(0f));
		}
	}
}