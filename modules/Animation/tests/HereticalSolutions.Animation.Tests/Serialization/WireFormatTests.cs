using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Serialization;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Serialization
{
	/// <summary>
	/// Text wire format round-trips via <see cref="IAnimationSerializer"/>
	/// (the instance facade registered by the Animation module binder).
	/// </summary>
	[TestFixture]
	public class WireFormatTests
	{
		private readonly IAnimationSerializer _serializer = new AnimationSerializer();

		#region JSON

		[Test]
		public void Json_Clip_RoundTrips()
		{
			AnimationClipData clip =
				DtoRoundTripTests.BuildClipWithAllCurveKinds();

			string json = _serializer.Serialize(clip, EWireFormat.Json);

			bool succeeded = _serializer.TryDeserialize(
				json,
				EWireFormat.Json,
				out AnimationClipData roundTripped);

			Assert.IsTrue(succeeded);

			DtoRoundTripTests.AssertClipEquals(clip, roundTripped);
		}

		[Test]
		public void Json_Timeline_RoundTrips()
		{
			TimelineData timeline = DtoRoundTripTests.BuildTimeline();

			string json = _serializer.Serialize(timeline, EWireFormat.Json);

			bool succeeded = _serializer.TryDeserialize(
				json,
				EWireFormat.Json,
				out TimelineData roundTripped);

			Assert.IsTrue(succeeded);

			DtoRoundTripTests.AssertTimelineEquals(timeline, roundTripped);
		}

		[Test]
		public void Json_MalformedClip_TryDeserializeReturnsFalse()
		{
			Assert.IsFalse(_serializer.TryDeserialize(
				"{ \"Name\": \"broken\"",
				EWireFormat.Json,
				out AnimationClipData clip));

			Assert.IsNull(clip);
		}

		[Test]
		public void Json_MalformedTimeline_TryDeserializeReturnsFalse()
		{
			Assert.IsFalse(_serializer.TryDeserialize(
				"{ not json at all",
				EWireFormat.Json,
				out TimelineData timeline));

			Assert.IsNull(timeline);
		}

		[Test]
		public void Json_UnknownEnumTag_TryDeserializeReturnsFalse()
		{
			Assert.IsFalse(_serializer.TryDeserialize(
				"{ \"Wrap\": \"PingPong\" }",
				EWireFormat.Json,
				out AnimationClipData clip));

			Assert.IsNull(clip);
		}

		[Test]
		public void Json_CurveWithBadStride_TryDeserializeReturnsFalse()
		{
			// "Float" curves pack 5 floats per key; 4 is malformed.
			Assert.IsFalse(_serializer.TryDeserialize(
				"{ \"Channels\": [{ \"TargetId\": \"root\", \"Property\": \"Custom\", \"CustomProperty\": \"opacity\", \"Enabled\": true, \"Float\": { \"Kind\": \"Float\", \"Wrap\": \"Clamp\", \"Data\": [0, 1, 2, 3] } }] }",
				EWireFormat.Json,
				out AnimationClipData clip));

			Assert.IsNull(clip);
		}

		#endregion

		#region YAML

		[Test]
		public void Yaml_Clip_RoundTrips()
		{
			AnimationClipData clip =
				DtoRoundTripTests.BuildClipWithAllCurveKinds();

			string yaml = _serializer.Serialize(clip, EWireFormat.Yaml);

			bool succeeded = _serializer.TryDeserialize(
				yaml,
				EWireFormat.Yaml,
				out AnimationClipData roundTripped);

			Assert.IsTrue(succeeded);

			DtoRoundTripTests.AssertClipEquals(clip, roundTripped);
		}

		[Test]
		public void Yaml_Timeline_RoundTrips()
		{
			TimelineData timeline = DtoRoundTripTests.BuildTimeline();

			string yaml = _serializer.Serialize(timeline, EWireFormat.Yaml);

			bool succeeded = _serializer.TryDeserialize(
				yaml,
				EWireFormat.Yaml,
				out TimelineData roundTripped);

			Assert.IsTrue(succeeded);

			DtoRoundTripTests.AssertTimelineEquals(timeline, roundTripped);
		}

		#endregion
	}
}
