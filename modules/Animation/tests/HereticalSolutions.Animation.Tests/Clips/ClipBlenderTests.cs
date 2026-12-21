using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Clips
{
	[TestFixture]
	public class ClipBlenderTests
	{
		private ClipBlender _blender;

		[SetUp]
		public void SetUp()
		{
			_blender = new ClipBlender();
		}

		[Test]
		public void Blend_NoLayers_WritesBasePose()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			var sink = new RecordingSink();

			_blender.Blend(baseClip, 0.5f, new BlendLayer[0], sink);

			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_OverrideLayerWeightHalf_BlendsTowardLayerValue()
		{
			// Base: 0 → 4 over [0,1]; at t=0.5 base = 2.
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			// Layer: constant 10.
			AnimationClipData layerClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) });

			var sink = new RecordingSink();

			_blender.Blend(
				baseClip,
				0.5f,
				new[] { new BlendLayer(layerClip, 0f, 0.5f) },
				sink);

			// 2 + (10 − 2) × 0.5 = 6.
			SinkAssert.Vec3(new Vector3(6f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_OverrideLayerWeightOne_ReplacesBase()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			AnimationClipData layerClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) });

			var sink = new RecordingSink();

			_blender.Blend(
				baseClip,
				0.5f,
				new[] { new BlendLayer(layerClip, 0f, 1f) },
				sink);

			SinkAssert.Vec3(new Vector3(10f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_MaskedOverride_AffectsOnlyMaskedChannels()
		{
			// Base has position for "a" and "b".
			var baseClip = new AnimationClipData
			{
				Name = "base",
				Duration = 1f,
				Channels = new[]
				{
					ClipTestFixtures.MakePositionClip(
						"a", new[] { 0f }, new[] { new Vector3(1f, 0f, 0f) }).Channels[0],
					ClipTestFixtures.MakePositionClip(
						"b", new[] { 0f }, new[] { new Vector3(2f, 0f, 0f) }).Channels[0],
				},
			};

			// Layer moves both to x=100, but the mask only lets "a" pass.
			var layerClip = new AnimationClipData
			{
				Name = "layer",
				Duration = 1f,
				Channels = new[]
				{
					ClipTestFixtures.MakePositionClip(
						"a", new[] { 0f }, new[] { new Vector3(100f, 0f, 0f) }).Channels[0],
					ClipTestFixtures.MakePositionClip(
						"b", new[] { 0f }, new[] { new Vector3(100f, 0f, 0f) }).Channels[0],
				},
			};

			var mask = new ChannelMask
			{
				TargetIds = new HashSet<string> { "a" },
			};

			var sink = new RecordingSink();

			_blender.Blend(
				baseClip,
				0f,
				new[] { new BlendLayer(layerClip, 0f, 1f, false, mask) },
				sink);

			SinkAssert.Vec3(new Vector3(100f, 0f, 0f), sink.GetPosition("a"));
			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("b"));
		}

		[Test]
		public void Blend_AdditiveLayer_ComposesOverBase_HandComputed()
		{
			// Base: position x=1 constant.
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) });

			// Additive layer clip (raw values): x=2 at t=0, x=4 at t=1.
			// Reference time 0 → reference value 2. Deltas: 0 at t=0,
			// +2 at t=1. Baked with MakeAdditive so IsAdditive is set.
			AnimationClipData raw = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f) });

			AnimationClipData additiveClip = ClipOps.MakeAdditive(raw, 0f);

			var sink = new RecordingSink();

			// At layer t=1 the delta is +2; weight 1 → base + 2 = 3.
			_blender.Blend(
				baseClip,
				0f,
				new[] { new BlendLayer(additiveClip, 1f, 1f, additive: true) },
				sink);

			SinkAssert.Vec3(new Vector3(3f, 0f, 0f), sink.GetPosition("bone"));

			// Weight 0.5 → base + 2 × 0.5 = 2.
			sink = new RecordingSink();

			_blender.Blend(
				baseClip,
				0f,
				new[] { new BlendLayer(additiveClip, 1f, 0.5f, additive: true) },
				sink);

			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_AdditiveRotation_ComposesOverBase()
		{
			// Base rotation: 30° about X.
			AnimationClipData baseClip = ClipTestFixtures.MakeRotationClip(
				"bone",
				new[] { 0f },
				new[] { (Vector3.UnitX, 30f) });

			// Raw clip: identity at reference t=0, 90° about X at t=1.
			AnimationClipData raw = ClipTestFixtures.MakeRotationClip(
				"bone",
				new[] { 0f, 1f },
				new[] { (Vector3.UnitX, 0f), (Vector3.UnitX, 90f) });

			AnimationClipData additiveClip = ClipOps.MakeAdditive(raw, 0f);

			var sink = new RecordingSink();

			// Delta at t=1 is 90°; composed over 30° → 120° about X.
			_blender.Blend(
				baseClip,
				0f,
				new[] { new BlendLayer(additiveClip, 1f, 1f, additive: true) },
				sink);

			SinkAssert.Quat(
				Quaternion.CreateFromAxisAngle(Vector3.UnitX, 120f * (MathF.PI / 180f)),
				sink.GetRotation("bone"));
		}

		[Test]
		public void Blend_AdditiveFlagFalse_SkipsLayer()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) });

			// Same shape as the additive fixture but IsAdditive is false.
			AnimationClipData raw = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f) });

			var sink = new RecordingSink();

			_blender.Blend(
				baseClip,
				0f,
				new[] { new BlendLayer(raw, 1f, 1f, additive: true) },
				sink);

			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_AdditiveIdentity_MakeAdditiveOverReference_ReturnsOriginal()
		{
			// The round-trip: base pose sampled from the original clip at
			// the reference time, plus the baked additive clip at full
			// weight, reproduces the original clip's values.
			AnimationClipData original = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 2f, 6f });

			AnimationClipData originalPos = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f) });

			var combined = new AnimationClipData
			{
				Name = "original",
				Duration = 1f,
				Channels = new[] { original.Channels[0], originalPos.Channels[0] },
			};

			AnimationClipData additive = ClipOps.MakeAdditive(combined, 0f);

			// Base clip = reference pose (constant clip holding the
			// original values at t=0).
			var reference = new AnimationClipData
			{
				Name = "reference",
				Duration = 1f,
				Channels = new[]
				{
					ClipTestFixtures.MakeCustomFloatClip(
						"mat", "p", new[] { 0f }, new[] { 2f }).Channels[0],
					ClipTestFixtures.MakePositionClip(
						"bone", new[] { 0f }, new[] { new Vector3(1f, 2f, 3f) }).Channels[0],
				},
			};

			var sink = new RecordingSink();

			_blender.Blend(
				reference,
				0f,
				new[] { new BlendLayer(additive, 1f, 1f, additive: true) },
				sink);

			// Original at t=1: float 6, position (4,5,6).
			Assert.AreEqual(6f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
			SinkAssert.Vec3(new Vector3(4f, 5f, 6f), sink.GetPosition("bone"));
		}

		[Test]
		public void Blend_RepeatedCalls_AreDeterministic()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			AnimationClipData layerClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) });

			var sinkA = new RecordingSink();
			var sinkB = new RecordingSink();

			var layers = new[] { new BlendLayer(layerClip, 0f, 0.5f) };

			_blender.Blend(baseClip, 0.5f, layers, sinkA);
			_blender.Blend(baseClip, 0.5f, layers, sinkB);

			SinkAssert.Vec3(sinkA.GetPosition("bone"), sinkB.GetPosition("bone"));
		}
	}
}
