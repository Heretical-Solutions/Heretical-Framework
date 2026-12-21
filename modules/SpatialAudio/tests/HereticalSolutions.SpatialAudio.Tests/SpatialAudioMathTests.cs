using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.Tests
{
	[TestFixture]
	public class SpatialAudioMathTests
	{
		private static SpatialSettings Settings(DistanceModel model, float minDistance = 1f, float maxDistance = 10f, float rolloff = 1f)
		{
			return new SpatialSettings
			{
				MinDistance = minDistance,
				MaxDistance = maxDistance,
				DistanceModel = model,
				RolloffFactor = rolloff
			};
		}

		[Test]
		public void Attenuation_NoneModel_ReturnsOne()
		{
			Assert.AreEqual(1f, SpatialAudioMath.Attenuation(5f, Settings(DistanceModel.None)));
		}

		[Test]
		public void Attenuation_InverseModel_FollowsInverseSquare()
		{
			// minDistance / distance = 2 / 10 = 0.2
			Assert.AreEqual(0.2f, SpatialAudioMath.Attenuation(10f, Settings(DistanceModel.Inverse, minDistance: 2f)), 1e-6f);
		}

		[Test]
		public void Attenuation_InverseModel_WithinMinDistance_ReturnsOne()
		{
			Assert.AreEqual(1f, SpatialAudioMath.Attenuation(1f, Settings(DistanceModel.Inverse, minDistance: 2f)), 1e-6f);
		}

		[Test]
		public void Attenuation_LinearModel_InterpolatesAndClamps()
		{
			// 1 - (6 - 2) / (10 - 2) = 0.5
			Assert.AreEqual(0.5f, SpatialAudioMath.Attenuation(6f, Settings(DistanceModel.Linear, 2f, 10f)), 1e-6f);
			Assert.AreEqual(1f, SpatialAudioMath.Attenuation(2f, Settings(DistanceModel.Linear, 2f, 10f)), 1e-6f);
			Assert.AreEqual(0f, SpatialAudioMath.Attenuation(50f, Settings(DistanceModel.Linear, 2f, 10f)), 1e-6f);
		}

		[Test]
		public void Attenuation_ExponentialModel_FollowsPowerCurve()
		{
			float expected = (float)Math.Pow(2f / 4f, 1.5f);
			Assert.AreEqual(expected, SpatialAudioMath.Attenuation(4f, Settings(DistanceModel.Exponential, minDistance: 2f)), 1e-6f);
			Assert.AreEqual(1f, SpatialAudioMath.Attenuation(1f, Settings(DistanceModel.Exponential, minDistance: 2f)), 1e-6f);
		}

		[Test]
		public void Attenuation_RolloffFactor_ScalesAndClamps()
		{
			// base 0.2 (inverse, d=10, min=2): rolloff 0.5 -> 0.1; rolloff 10 -> clamped to 1; rolloff 0 -> 0
			Assert.AreEqual(0.1f, SpatialAudioMath.Attenuation(10f, Settings(DistanceModel.Inverse, 2f, 10f, rolloff: 0.5f)), 1e-6f);
			Assert.AreEqual(1f, SpatialAudioMath.Attenuation(10f, Settings(DistanceModel.Inverse, 2f, 10f, rolloff: 10f)), 1e-6f);
			Assert.AreEqual(0f, SpatialAudioMath.Attenuation(10f, Settings(DistanceModel.Inverse, 2f, 10f, rolloff: 0f)), 1e-6f);
		}

		[Test]
		public void Attenuation_PositionOverload_UsesListenerDistance()
		{
			var listener = new StubListener { Position = new Vector3(3f, 0f, 4f) };
			var sourcePosition = Vector3.Zero;

			// distance = 5; inverse with min 1 -> 1/5 = 0.2
			Assert.AreEqual(0.2f, SpatialAudioMath.Attenuation(sourcePosition, listener, Settings(DistanceModel.Inverse, minDistance: 1f)), 1e-6f);
		}

		[Test]
		public void DopplerFactor_ApproachingSpeeds_RaisePitch()
		{
			// (c + v_listener) / (c + v_source), c = 343
			Assert.AreEqual(1f, SpatialAudioMath.DopplerFactor(0f, 0f, 343f), 1e-6f);
			Assert.AreEqual(353f / 343f, SpatialAudioMath.DopplerFactor(0f, 10f, 343f), 1e-6f);
			Assert.AreEqual(343f / 353f, SpatialAudioMath.DopplerFactor(10f, 0f, 343f), 1e-6f);
		}

		[Test]
		public void DopplerFactor_ClampsSpeedOfSoundFloor()
		{
			// c clamped to 0.01 when the given speed of sound is zero or negative
			Assert.AreEqual(1f, SpatialAudioMath.DopplerFactor(0f, 0f, 0f), 1e-6f);
			Assert.AreEqual((0.01f + 10f) / (0.01f + 0f), SpatialAudioMath.DopplerFactor(0f, 10f, 0f), 1e-3f);
		}

		[Test]
		public void Attenuation_MatchesLandedAudioMathSemantics()
		{
			// The façade composes AudioMath.DistanceToAttenuation + AudioMath.ApplyRolloff;
			// pin the composition for the inverse model at rolloff 1.
			float distance = 8f;
			var settings = Settings(DistanceModel.Inverse, minDistance: 2f);
			float expected = AudioMath.ApplyRolloff(
				AudioMath.DistanceToAttenuation(distance, settings.MinDistance, settings.MaxDistance, settings.DistanceModel, settings.RolloffFactor),
				settings.RolloffFactor);

			Assert.AreEqual(expected, SpatialAudioMath.Attenuation(distance, settings), 1e-6f);
			Assert.AreEqual(0.25f, expected, 1e-6f); // 2 / 8 = 0.25
		}
	}
}