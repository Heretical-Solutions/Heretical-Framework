using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Clips
{
	[TestFixture]
	public class ClipOpsTests
	{
		#region MakeAdditive

		[Test]
		public void MakeAdditive_FloatKeys_SubtractReferenceValue()
		{
			// Linear 2 → 6 over [0,1]; reference at t=0.5 → 4.
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 2f, 6f });

			AnimationClipData additive = ClipOps.MakeAdditive(clip, 0.5f);

			Assert.IsTrue(additive.IsAdditive);
			Assert.AreEqual(0.5f, additive.AdditiveReferenceTime);

			// Key values: 2−4 = −2 at t=0, 6−4 = 2 at t=1.
			Assert.AreEqual(-2f, additive.Channels[0].Float.GetKey(0).Value,
				SinkAssert.TOLERANCE);
			Assert.AreEqual(2f, additive.Channels[0].Float.GetKey(1).Value,
				SinkAssert.TOLERANCE);

			// The original clip is untouched.
			Assert.AreEqual(2f, clip.Channels[0].Float.GetKey(0).Value,
				SinkAssert.TOLERANCE);
		}

		[Test]
		public void MakeAdditive_QuatKeys_AreRelativeToReference()
		{
			AnimationClipData clip = ClipTestFixtures.MakeRotationClip(
				"bone",
				new[] { 0f, 1f },
				new[] { (Vector3.UnitX, 90f), (Vector3.UnitX, 180f) });

			AnimationClipData additive = ClipOps.MakeAdditive(clip, 0f);

			// Key at t=0 (the reference) is identity; key at t=1 is
			// q(t=1) · q(t=0)⁻¹ = 180°−90° = 90° about X.
			Quaternion key0 = additive.Channels[0].Quat.GetKey(0).Value;
			Quaternion key1 = additive.Channels[0].Quat.GetKey(1).Value;

			SinkAssert.Quat(Quaternion.Identity, key0);
			SinkAssert.Quat(
				Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f),
				key1);
		}

		[Test]
		public void MakeAdditive_EnforcesQuaternionContinuity()
		{
			// Keys straddling the hemisphere boundary: q0 = identity,
			// q1 = −identity (same rotation, opposite sign). After baking
			// relative to t=0 the signs must be in one hemisphere.
			var curve = new QuatCurve();

			curve.AddKey(QuatKey.Auto(0f, Quaternion.Identity));
			curve.AddKey(QuatKey.Auto(1f,
				new Quaternion(-0f, -0f, -0f, -1f)));

			var clip = new AnimationClipData
			{
				Name = "flip",
				Duration = 1f,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding("bone", EChannelProperty.LocalRotation),
						Quat = curve,
					},
				},
			};

			AnimationClipData additive = ClipOps.MakeAdditive(clip, 0f);

			Quaternion key0 = additive.Channels[0].Quat.GetKey(0).Value;
			Quaternion key1 = additive.Channels[0].Quat.GetKey(1).Value;

			Assert.GreaterOrEqual(Quaternion.Dot(key0, key1), 0f,
				"Adjacent keys must share a hemisphere after baking.");
		}

		#endregion

		#region ExtractRange

		[Test]
		public void ExtractRange_BoundaryKeys_HoldEvaluatedEdgeValues()
		{
			// Linear 0 → 10 over [0, 2]; extract [0.5, 1.5].
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 2f },
				new[] { 0f, 10f });

			AnimationClipData extracted = ClipOps.ExtractRange(clip, 0.5f, 1.5f, "cut");

			Assert.AreEqual("cut", extracted.Name);
			Assert.AreEqual(1f, extracted.Duration, SinkAssert.TOLERANCE);

			FloatCurveT curve = extracted.Channels[0].Float;

			Assert.AreEqual(2, curve.KeyCount);

			// Boundary values are the evaluated edges: 2.5 and 7.5.
			Assert.AreEqual(0f, curve.GetKey(0).Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(2.5f, curve.GetKey(0).Value, SinkAssert.TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(7.5f, curve.GetKey(1).Value, SinkAssert.TOLERANCE);
		}

		[Test]
		public void ExtractRange_InteriorKeys_AreShiftedToZero()
		{
			// Keys at 0, 1, 2, 3; extract [1, 3] → keys at 0, 1, 2.
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f, 2f, 3f },
				new[] { 0f, 10f, 20f, 30f });

			AnimationClipData extracted = ClipOps.ExtractRange(clip, 1f, 3f, "cut");

			FloatCurveT curve = extracted.Channels[0].Float;

			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(0f, curve.GetKey(0).Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(10f, curve.GetKey(0).Value, SinkAssert.TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(20f, curve.GetKey(1).Value, SinkAssert.TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(2).Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(30f, curve.GetKey(2).Value, SinkAssert.TOLERANCE);
		}

		[Test]
		public void ExtractRange_MidSegment_PreservesInteriorInterpolation()
		{
			// Keys at 0 → 0 and 4 → 40; extract [1, 3] (source evaluates
			// 10 at t=1, 20 at t=2, 30 at t=3). The extracted curve must
			// reproduce those values at extracted times 0, 1, 2.
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 4f },
				new[] { 0f, 40f });

			AnimationClipData extracted = ClipOps.ExtractRange(clip, 1f, 3f, "cut");

			FloatCurveT curve = extracted.Channels[0].Float;

			Assert.AreEqual(10f,
				CurveEvaluator.Evaluate(curve, 0f), SinkAssert.TOLERANCE);
			Assert.AreEqual(20f,
				CurveEvaluator.Evaluate(curve, 1f), SinkAssert.TOLERANCE);
			Assert.AreEqual(30f,
				CurveEvaluator.Evaluate(curve, 2f), SinkAssert.TOLERANCE);
		}

		[Test]
		public void ExtractRange_Events_AreShiftedAndFiltered()
		{
			var clip = new AnimationClipData
			{
				Name = "events",
				Duration = 3f,
				Events = new[]
				{
					new ClipEvent(0.5f, "before"),
					new ClipEvent(1f, "edge"),
					new ClipEvent(2f, "inside"),
					new ClipEvent(2.5f, "after"),
				},
			};

			AnimationClipData extracted = ClipOps.ExtractRange(clip, 1f, 2f, "cut");

			Assert.AreEqual(2, extracted.Events.Length);
			Assert.AreEqual("edge", extracted.Events[0].Id);
			Assert.AreEqual(0f, extracted.Events[0].Time, SinkAssert.TOLERANCE);
			Assert.AreEqual("inside", extracted.Events[1].Id);
			Assert.AreEqual(1f, extracted.Events[1].Time, SinkAssert.TOLERANCE);
		}

		[Test]
		public void ExtractRange_InvertedRange_Throws()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 1f });

			Assert.Throws<System.ArgumentException>(
				() => ClipOps.ExtractRange(clip, 1f, 0.5f, "cut"));
		}

		#endregion
	}

	[TestFixture]
	public class AnimationClipLibraryTests
	{
		[Test]
		public void Register_TryGet_ReturnsRegisteredClip()
		{
			var library = new AnimationClipLibrary();

			var clip = new AnimationClipData { Name = "walk" };

			library.Register("walk", clip);

			Assert.IsTrue(library.TryGet("walk", out AnimationClipData resolved));
			Assert.AreSame(clip, resolved);
		}

		[Test]
		public void TryGet_MissingId_ReturnsFalse()
		{
			var library = new AnimationClipLibrary();

			Assert.IsFalse(library.TryGet("missing", out AnimationClipData resolved));
			Assert.IsNull(resolved);
		}

		[Test]
		public void Register_SameId_Overwrites()
		{
			var library = new AnimationClipLibrary();

			var first = new AnimationClipData { Name = "first" };
			var second = new AnimationClipData { Name = "second" };

			library.Register("clip", first);
			library.Register("clip", second);

			Assert.IsTrue(library.TryGet("clip", out AnimationClipData resolved));
			Assert.AreSame(second, resolved);
		}

		[Test]
		public void Unregister_Registered_ReturnsTrue_AndRemoves()
		{
			var library = new AnimationClipLibrary();

			library.Register("clip", new AnimationClipData());

			Assert.IsTrue(library.Unregister("clip"));
			Assert.IsFalse(library.TryGet("clip", out _));
		}

		[Test]
		public void Unregister_Missing_ReturnsFalse()
		{
			var library = new AnimationClipLibrary();

			Assert.IsFalse(library.Unregister("missing"));
		}
	}
}
