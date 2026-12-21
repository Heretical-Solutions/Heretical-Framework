using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Serialization;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Serialization
{
	[TestFixture]
	public class DtoRoundTripTests
	{
		private const float TOLERANCE = 1e-6f;

		#region Clip

		[Test]
		public void Clip_AllCurveKindsEventsAndAdditive_RoundTrips()
		{
			var clip = BuildClipWithAllCurveKinds();

			ClipDto dto = AnimationSerializer.ToDto(clip);

			AnimationClipData roundTripped = AnimationSerializer.FromDto(dto);

			AssertClipEquals(clip, roundTripped);
		}

		[Test]
		public void ClipDto_PacksCurveKeysInDocumentedLayouts()
		{
			// Spot-check the flat key layouts declared on CurveDto.

			var floatCurve = new FloatCurveT { Wrap = ECurveWrap.Loop };

			floatCurve.AddKey(new FloatKey(
				0.25f, 1.5f, 0.125f, 0.75f, ETangentMode.Free));

			CurveDto floatDto = AnimationSerializer.ToDto(floatCurve);

			Assert.AreEqual("Float", floatDto.Kind);
			Assert.AreEqual("Loop", floatDto.Wrap);
			Assert.AreEqual(
				new float[] { 0.25f, 1.5f, 0.125f, 0.75f, (float)(int)ETangentMode.Free },
				floatDto.Data);

			var quatCurve = new QuatCurve();

			quatCurve.AddKey(new QuatKey(
				0.5f,
				new Quaternion(0.25f, -0.5f, 0.75f, -0.125f),
				ETangentMode.Free));

			CurveDto quatDto = AnimationSerializer.ToDto(quatCurve);

			Assert.AreEqual("Quat", quatDto.Kind);
			Assert.AreEqual(
				new float[] { 0.5f, 0.25f, -0.5f, 0.75f, -0.125f, (float)(int)ETangentMode.Free },
				quatDto.Data);
		}

		[Test]
		public void Vec2AndVec4Curves_RoundTripThroughDto()
		{
			// AnimationChannel exposes Vec3/Quat/Float slots only, so the
			// remaining two curve kinds are exercised directly.

			var uvCurve = new Vec2Curve { Wrap = ECurveWrap.Loop };

			uvCurve.AddKey(new Vec2Key(
				0f,
				new Vector2(0.25f, 0.75f),
				new Vector2(0.0625f, 0.125f),
				new Vector2(0.5f, 1f),
				ETangentMode.Free));

			uvCurve.AddKey(Vec2Key.Auto(0.25f, new Vector2(1f, 2f)));

			var weightCurve = new Vec4Curve();

			weightCurve.AddKey(new Vec4Key(
				0f,
				new Vector4(1f, 0.5f, 0.25f, 0.125f),
				Vector4.Zero,
				new Vector4(4f, 2f, 1f, 0.5f),
				ETangentMode.Free));

			Vec2Curve uvRoundTripped =
				AnimationSerializer.Vec2FromDto(AnimationSerializer.ToDto(uvCurve));

			Vec4Curve weightRoundTripped =
				AnimationSerializer.Vec4FromDto(AnimationSerializer.ToDto(weightCurve));

			AssertCurveEquals(uvCurve, uvRoundTripped, "Vec2");
			AssertCurveEquals(weightCurve, weightRoundTripped, "Vec4");
		}

		[Test]
		public void Clip_EmptyChannelsAndEvents_RoundTrips()
		{
			var clip = new AnimationClipData
			{
				Name = "empty",
				FrameRate = 60f,
				Duration = 0f,
				Wrap = ECurveWrap.Clamp,
			};

			AnimationClipData roundTripped =
				AnimationSerializer.FromDto(AnimationSerializer.ToDto(clip));

			AssertClipEquals(clip, roundTripped);
		}

		#endregion

		#region Channel / mask

		[Test]
		public void ChannelMask_NullFilters_StayNull()
		{
			var mask = new ChannelMask();

			ChannelMaskDto dto = AnimationSerializer.ToDto(mask);

			Assert.IsNull(dto.TargetIds);
			Assert.IsNull(dto.Properties);
			Assert.IsNull(dto.CustomPropertyContains);

			ChannelMask roundTripped = AnimationSerializer.FromDto(dto);

			Assert.IsNull(roundTripped.TargetIds);
			Assert.IsNull(roundTripped.Properties);
			Assert.IsNull(roundTripped.CustomPropertyContains);
		}

		[Test]
		public void ChannelMask_PopulatedFilters_RoundTrip()
		{
			var mask = new ChannelMask(
				new HashSet<string>(StringComparer.Ordinal) { "hips", "spine" },
				new HashSet<EChannelProperty>
				{
					EChannelProperty.LocalPosition,
					EChannelProperty.Custom,
				},
				"smile");

			ChannelMask roundTripped =
				AnimationSerializer.FromDto(AnimationSerializer.ToDto(mask));

			AssertMaskEquals(mask, roundTripped);
		}

		#endregion

		#region Timeline

		[Test]
		public void Timeline_RefsMarkersMasksAndEaseFields_RoundTrip()
		{
			var timeline = BuildTimeline();

			TimelineDto dto = AnimationSerializer.ToDto(timeline);

			TimelineData roundTripped = AnimationSerializer.FromDto(dto);

			AssertTimelineEquals(timeline, roundTripped);
		}

		[Test]
		public void Timeline_EmptyTracksAndMarkers_RoundTrip()
		{
			var timeline = new TimelineData
			{
				Name = "empty",
				Duration = 1f,
				Wrap = ECurveWrap.Clamp,
			};

			TimelineData roundTripped =
				AnimationSerializer.FromDto(AnimationSerializer.ToDto(timeline));

			AssertTimelineEquals(timeline, roundTripped);
		}

		#endregion

		#region Fixtures

		internal static AnimationClipData BuildClipWithAllCurveKinds()
		{
			// Position: Vec3 with a Flat key (tangents force-zeroed by the
			// solver) and a Free key with verbatim tangents.
			var positionCurve = new Vec3Curve { Wrap = ECurveWrap.Loop };

			positionCurve.AddKey(new Vec3Key(
				0f,
				new Vector3(0f, 1f, 2f),
				Vector3.Zero,
				Vector3.Zero,
				ETangentMode.Flat));

			positionCurve.AddKey(new Vec3Key(
				0.5f,
				new Vector3(3f, 4f, 5f),
				new Vector3(0.125f, 0.25f, 0.5f),
				new Vector3(1f, 2f, 4f),
				ETangentMode.Free));

			// Rotation: quats with deliberately alternating signs to pin
			// sign-exact preservation (no hemisphere enforcement on read).
			var rotationCurve = new QuatCurve();

			rotationCurve.AddKey(new QuatKey(
				0f,
				new Quaternion(0f, 0f, 0f, 1f),
				ETangentMode.Free));

			rotationCurve.AddKey(new QuatKey(
				1f,
				new Quaternion(0f, -0.70710678f, 0f, -0.70710678f),
				ETangentMode.Auto));

			// Scale: single-key Vec3.
			var scaleCurve = new Vec3Curve();

			scaleCurve.AddKey(Vec3Key.Auto(0f, Vector3.One));

			// Custom scalar: Float with Linear mode.
			var opacityCurve = new FloatCurveT { Wrap = ECurveWrap.Loop };

			opacityCurve.AddKey(new FloatKey(
				0f, 0f, 0f, 0f, ETangentMode.Linear));

			opacityCurve.AddKey(new FloatKey(
				0.5f, 1f, 0f, 0f, ETangentMode.Free));

			return new AnimationClipData
			{
				Name = "all-kinds",
				FrameRate = 24f,
				Duration = 1.5f,
				Wrap = ECurveWrap.Loop,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"root", EChannelProperty.LocalPosition),
						Vec3 = positionCurve,
					},
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"hips", EChannelProperty.LocalRotation),
						Enabled = false,
						Quat = rotationCurve,
					},
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"hips", EChannelProperty.LocalScale),
						Vec3 = scaleCurve,
					},
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"material", EChannelProperty.Custom, "opacity"),
						Float = opacityCurve,
					},
				},
				Events = new[]
				{
					new ClipEvent(0.25f, "hit", 2f, "fx"),
					new ClipEvent(1f, "footstep"),
				},
				IsAdditive = true,
				AdditiveReferenceTime = 0.125f,
			};
		}

		internal static TimelineData BuildTimeline()
		{
			var embedded = new AnimationClipData
			{
				Name = "embedded",
				FrameRate = 30f,
				Duration = 0.75f,
				Wrap = ECurveWrap.Clamp,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"root", EChannelProperty.LocalPosition),
						Vec3 = new Vec3Curve(),
					},
				},
				Events = new[] { new ClipEvent(0.5f, "ping", 1f, "s") },
			};

			return new TimelineData
			{
				Name = "cutscene",
				Duration = 8f,
				Wrap = ECurveWrap.Loop,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Name = "base",
						Clips = new[]
						{
							new TimelineClipRef
							{
								ClipId = "walk",
								Start = 0.25f,
								Offset = 0.125f,
								Speed = 1.5f,
								Weight = 0.75f,
								Additive = false,
								Mask = new ChannelMask(
									new HashSet<string>(StringComparer.Ordinal)
									{
										"hips",
									},
									new HashSet<EChannelProperty>
									{
										EChannelProperty.LocalPosition,
										EChannelProperty.Custom,
									},
									"smile"),
								EaseIn = 0.25f,
								EaseOut = 0.5f,
							},
							new TimelineClipRef
							{
								Embedded = embedded,
								Start = 2f,
								Speed = 2f,
								Weight = 0.5f,
								Additive = true,
							},
						},
					},
					new TimelineTrack
					{
						Name = "overlay",
						Muted = true,
						Clips = new[]
						{
							new TimelineClipRef
							{
								ClipId = null,
								Start = 1f,
							},
						},
					},
				},
				Markers = new[]
				{
					new MarkerTrack
					{
						Name = "cues",
						Markers = new[]
						{
							new ClipEvent(0.5f, "door-open", 3f, "loud"),
							new ClipEvent(4f, "cut"),
						},
					},
				},
			};
		}

		#endregion

		#region Equality

		internal static void AssertClipEquals(
			AnimationClipData expected,
			AnimationClipData actual)
		{
			Assert.AreEqual(expected.Name, actual.Name, "Name");
			Assert.AreEqual(expected.FrameRate, actual.FrameRate, TOLERANCE, "FrameRate");
			Assert.AreEqual(expected.Duration, actual.Duration, TOLERANCE, "Duration");
			Assert.AreEqual(expected.Wrap, actual.Wrap, "Wrap");
			Assert.AreEqual(expected.IsAdditive, actual.IsAdditive, "IsAdditive");
			Assert.AreEqual(
				expected.AdditiveReferenceTime,
				actual.AdditiveReferenceTime,
				TOLERANCE,
				"AdditiveReferenceTime");

			Assert.AreEqual(expected.Channels.Length, actual.Channels.Length, "Channels.Length");

			for (int i = 0; i < expected.Channels.Length; i++)
			{
				AssertChannelEquals(
					expected.Channels[i],
					actual.Channels[i],
					$"Channels[{i}]");
			}

			Assert.AreEqual(expected.Events.Length, actual.Events.Length, "Events.Length");

			for (int i = 0; i < expected.Events.Length; i++)
			{
				AssertEventEquals(
					expected.Events[i],
					actual.Events[i],
					$"Events[{i}]");
			}
		}

		internal static void AssertTimelineEquals(
			TimelineData expected,
			TimelineData actual)
		{
			Assert.AreEqual(expected.Name, actual.Name, "Name");
			Assert.AreEqual(expected.Duration, actual.Duration, TOLERANCE, "Duration");
			Assert.AreEqual(expected.Wrap, actual.Wrap, "Wrap");

			Assert.AreEqual(expected.Tracks.Length, actual.Tracks.Length, "Tracks.Length");

			for (int i = 0; i < expected.Tracks.Length; i++)
			{
				TimelineTrack expectedTrack = expected.Tracks[i];
				TimelineTrack actualTrack = actual.Tracks[i];
				string context = $"Tracks[{i}]";

				Assert.AreEqual(expectedTrack.Name, actualTrack.Name, context + ".Name");
				Assert.AreEqual(expectedTrack.Muted, actualTrack.Muted, context + ".Muted");
				Assert.AreEqual(
					expectedTrack.Clips.Length,
					actualTrack.Clips.Length,
					context + ".Clips.Length");

				for (int j = 0; j < expectedTrack.Clips.Length; j++)
				{
					AssertClipRefEquals(
						expectedTrack.Clips[j],
						actualTrack.Clips[j],
						$"{context}.Clips[{j}]");
				}
			}

			Assert.AreEqual(expected.Markers.Length, actual.Markers.Length, "Markers.Length");

			for (int i = 0; i < expected.Markers.Length; i++)
			{
				MarkerTrack expectedMarkers = expected.Markers[i];
				MarkerTrack actualMarkers = actual.Markers[i];
				string context = $"Markers[{i}]";

				Assert.AreEqual(expectedMarkers.Name, actualMarkers.Name, context + ".Name");
				Assert.AreEqual(
					expectedMarkers.Markers.Length,
					actualMarkers.Markers.Length,
					context + ".Markers.Length");

				for (int j = 0; j < expectedMarkers.Markers.Length; j++)
				{
					AssertEventEquals(
						expectedMarkers.Markers[j],
						actualMarkers.Markers[j],
						$"{context}.Markers[{j}]");
				}
			}
		}

		private static void AssertClipRefEquals(
			TimelineClipRef expected,
			TimelineClipRef actual,
			string context)
		{
			Assert.AreEqual(expected.ClipId, actual.ClipId, context + ".ClipId");
			Assert.AreEqual(expected.Start, actual.Start, TOLERANCE, context + ".Start");
			Assert.AreEqual(expected.Offset, actual.Offset, TOLERANCE, context + ".Offset");
			Assert.AreEqual(expected.Speed, actual.Speed, TOLERANCE, context + ".Speed");
			Assert.AreEqual(expected.Weight, actual.Weight, TOLERANCE, context + ".Weight");
			Assert.AreEqual(expected.Additive, actual.Additive, context + ".Additive");
			Assert.AreEqual(expected.EaseIn, actual.EaseIn, TOLERANCE, context + ".EaseIn");
			Assert.AreEqual(expected.EaseOut, actual.EaseOut, TOLERANCE, context + ".EaseOut");

			if (expected.Embedded == null)
			{
				Assert.IsNull(actual.Embedded, context + ".Embedded");
			}
			else
			{
				Assert.IsNotNull(actual.Embedded, context + ".Embedded");
				AssertClipEquals(expected.Embedded, actual.Embedded);
			}

			if (expected.Mask == null)
			{
				Assert.IsNull(actual.Mask, context + ".Mask");
			}
			else
			{
				Assert.IsNotNull(actual.Mask, context + ".Mask");
				AssertMaskEquals(expected.Mask, actual.Mask);
			}
		}

		private static void AssertChannelEquals(
			AnimationChannel expected,
			AnimationChannel actual,
			string context)
		{
			Assert.AreEqual(
				expected.Binding.TargetId,
				actual.Binding.TargetId,
				context + ".Binding.TargetId");
			Assert.AreEqual(
				expected.Binding.Property,
				actual.Binding.Property,
				context + ".Binding.Property");
			Assert.AreEqual(
				expected.Binding.CustomProperty,
				actual.Binding.CustomProperty,
				context + ".Binding.CustomProperty");
			Assert.AreEqual(expected.Enabled, actual.Enabled, context + ".Enabled");

			AssertCurveEquals(expected.Vec3, actual.Vec3, context + ".Vec3");
			AssertCurveEquals(expected.Quat, actual.Quat, context + ".Quat");
			AssertCurveEquals(expected.Float, actual.Float, context + ".Float");
		}

		private static void AssertCurveEquals(
			ICurve expected,
			ICurve actual,
			string context)
		{
			if (expected == null)
			{
				Assert.IsNull(actual, context);
				return;
			}

			Assert.IsNotNull(actual, context);
			Assert.AreEqual(expected.GetType(), actual.GetType(), context + ".Type");
			Assert.AreEqual(expected.Wrap, actual.Wrap, context + ".Wrap");
			Assert.AreEqual(expected.KeyCount, actual.KeyCount, context + ".KeyCount");

			switch (expected)
			{
				case FloatCurveT expectedFloat:
				{
					var actualFloat = (FloatCurveT)actual;

					for (int i = 0; i < expectedFloat.KeyCount; i++)
					{
						FloatKey e = expectedFloat.GetKey(i);
						FloatKey a = actualFloat.GetKey(i);
						string keyContext = $"{context}[{i}]";

						Assert.AreEqual(e.Time, a.Time, TOLERANCE, keyContext + ".Time");
						Assert.AreEqual(e.Value, a.Value, TOLERANCE, keyContext + ".Value");
						Assert.AreEqual(e.InTangent, a.InTangent, TOLERANCE, keyContext + ".InTangent");
						Assert.AreEqual(e.OutTangent, a.OutTangent, TOLERANCE, keyContext + ".OutTangent");
						Assert.AreEqual(e.Mode, a.Mode, keyContext + ".Mode");
					}

					break;
				}

				case Vec2Curve expectedVec2:
				{
					var actualVec2 = (Vec2Curve)actual;

					for (int i = 0; i < expectedVec2.KeyCount; i++)
					{
						Vec2Key e = expectedVec2.GetKey(i);
						Vec2Key a = actualVec2.GetKey(i);
						string keyContext = $"{context}[{i}]";

						AssertVectorEquals(e.Value, a.Value, keyContext + ".Value");
						AssertVectorEquals(e.InTangent, a.InTangent, keyContext + ".InTangent");
						AssertVectorEquals(e.OutTangent, a.OutTangent, keyContext + ".OutTangent");
						Assert.AreEqual(e.Time, a.Time, TOLERANCE, keyContext + ".Time");
						Assert.AreEqual(e.Mode, a.Mode, keyContext + ".Mode");
					}

					break;
				}

				case Vec3Curve expectedVec3:
				{
					var actualVec3 = (Vec3Curve)actual;

					for (int i = 0; i < expectedVec3.KeyCount; i++)
					{
						Vec3Key e = expectedVec3.GetKey(i);
						Vec3Key a = actualVec3.GetKey(i);
						string keyContext = $"{context}[{i}]";

						Assert.AreEqual(e.Time, a.Time, TOLERANCE, keyContext + ".Time");
						Assert.AreEqual(e.Mode, a.Mode, keyContext + ".Mode");
						Assert.AreEqual(e.Value.X, a.Value.X, TOLERANCE, keyContext + ".Value.X");
						Assert.AreEqual(e.Value.Y, a.Value.Y, TOLERANCE, keyContext + ".Value.Y");
						Assert.AreEqual(e.Value.Z, a.Value.Z, TOLERANCE, keyContext + ".Value.Z");
						Assert.AreEqual(e.InTangent.X, a.InTangent.X, TOLERANCE, keyContext + ".InTangent.X");
						Assert.AreEqual(e.InTangent.Y, a.InTangent.Y, TOLERANCE, keyContext + ".InTangent.Y");
						Assert.AreEqual(e.InTangent.Z, a.InTangent.Z, TOLERANCE, keyContext + ".InTangent.Z");
						Assert.AreEqual(e.OutTangent.X, a.OutTangent.X, TOLERANCE, keyContext + ".OutTangent.X");
						Assert.AreEqual(e.OutTangent.Y, a.OutTangent.Y, TOLERANCE, keyContext + ".OutTangent.Y");
						Assert.AreEqual(e.OutTangent.Z, a.OutTangent.Z, TOLERANCE, keyContext + ".OutTangent.Z");
					}

					break;
				}

				case Vec4Curve expectedVec4:
				{
					var actualVec4 = (Vec4Curve)actual;

					for (int i = 0; i < expectedVec4.KeyCount; i++)
					{
						Vec4Key e = expectedVec4.GetKey(i);
						Vec4Key a = actualVec4.GetKey(i);
						string keyContext = $"{context}[{i}]";

						Assert.AreEqual(e.Time, a.Time, TOLERANCE, keyContext + ".Time");
						Assert.AreEqual(e.Mode, a.Mode, keyContext + ".Mode");
						Assert.AreEqual(e.Value.X, a.Value.X, TOLERANCE, keyContext + ".Value.X");
						Assert.AreEqual(e.Value.Y, a.Value.Y, TOLERANCE, keyContext + ".Value.Y");
						Assert.AreEqual(e.Value.Z, a.Value.Z, TOLERANCE, keyContext + ".Value.Z");
						Assert.AreEqual(e.Value.W, a.Value.W, TOLERANCE, keyContext + ".Value.W");
						Assert.AreEqual(e.InTangent.X, a.InTangent.X, TOLERANCE, keyContext + ".InTangent.X");
						Assert.AreEqual(e.InTangent.Y, a.InTangent.Y, TOLERANCE, keyContext + ".InTangent.Y");
						Assert.AreEqual(e.InTangent.Z, a.InTangent.Z, TOLERANCE, keyContext + ".InTangent.Z");
						Assert.AreEqual(e.InTangent.W, a.InTangent.W, TOLERANCE, keyContext + ".InTangent.W");
						Assert.AreEqual(e.OutTangent.X, a.OutTangent.X, TOLERANCE, keyContext + ".OutTangent.X");
						Assert.AreEqual(e.OutTangent.Y, a.OutTangent.Y, TOLERANCE, keyContext + ".OutTangent.Y");
						Assert.AreEqual(e.OutTangent.Z, a.OutTangent.Z, TOLERANCE, keyContext + ".OutTangent.Z");
						Assert.AreEqual(e.OutTangent.W, a.OutTangent.W, TOLERANCE, keyContext + ".OutTangent.W");
					}

					break;
				}

				case QuatCurve expectedQuat:
				{
					var actualQuat = (QuatCurve)actual;

					for (int i = 0; i < expectedQuat.KeyCount; i++)
					{
						QuatKey e = expectedQuat.GetKey(i);
						QuatKey a = actualQuat.GetKey(i);
						string keyContext = $"{context}[{i}]";

						Assert.AreEqual(e.Time, a.Time, TOLERANCE, keyContext + ".Time");
						Assert.AreEqual(e.Mode, a.Mode, keyContext + ".Mode");

						// Sign-exact: no tolerance, no hemisphere normalizing.
						Assert.AreEqual(e.Value.X, a.Value.X, keyContext + ".Value.X");
						Assert.AreEqual(e.Value.Y, a.Value.Y, keyContext + ".Value.Y");
						Assert.AreEqual(e.Value.Z, a.Value.Z, keyContext + ".Value.Z");
						Assert.AreEqual(e.Value.W, a.Value.W, keyContext + ".Value.W");
					}

					break;
				}

				default:
					Assert.Fail($"Unhandled curve type {expected.GetType()} at {context}.");
					break;
			}
		}

		private static void AssertEventEquals(
			ClipEvent expected,
			ClipEvent actual,
			string context)
		{
			Assert.AreEqual(expected.Time, actual.Time, TOLERANCE, context + ".Time");
			Assert.AreEqual(expected.Id, actual.Id, context + ".Id");
			Assert.AreEqual(expected.FloatParam, actual.FloatParam, TOLERANCE, context + ".FloatParam");
			Assert.AreEqual(expected.StringParam, actual.StringParam, context + ".StringParam");
		}

		private static void AssertMaskEquals(
			ChannelMask expected,
			ChannelMask actual)
		{
			if (expected.TargetIds == null)
			{
				Assert.IsNull(actual.TargetIds, "Mask.TargetIds");
			}
			else
			{
				Assert.IsNotNull(actual.TargetIds, "Mask.TargetIds");
				Assert.IsTrue(
					expected.TargetIds.SetEquals(actual.TargetIds),
					"Mask.TargetIds set equality");
			}

			if (expected.Properties == null)
			{
				Assert.IsNull(actual.Properties, "Mask.Properties");
			}
			else
			{
				Assert.IsNotNull(actual.Properties, "Mask.Properties");
				Assert.IsTrue(
					expected.Properties.SetEquals(actual.Properties),
					"Mask.Properties set equality");
			}

			Assert.AreEqual(
				expected.CustomPropertyContains,
				actual.CustomPropertyContains,
				"Mask.CustomPropertyContains");
		}

		private static void AssertVectorEquals(
			Vector2 expected,
			Vector2 actual,
			string context)
		{
			Assert.AreEqual(expected.X, actual.X, TOLERANCE, context + ".X");
			Assert.AreEqual(expected.Y, actual.Y, TOLERANCE, context + ".Y");
		}

		#endregion
	}
}
