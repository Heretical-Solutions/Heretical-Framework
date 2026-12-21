using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Serialization;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Serialization
{
	[TestFixture]
	public class GoldenFileTests
	{
		// Pinned serializer output: catches accidental format drift (field
		// renames, re-ordering, float formatting changes).
		private const string EXPECTED_JSON =
			"{\"Name\":\"golden\",\"FrameRate\":30,\"Duration\":1,\"Wrap\":\"Clamp\",\"Channels\":[{\"TargetId\":\"root\",\"Property\":\"Custom\",\"CustomProperty\":\"opacity\",\"Enabled\":true,\"Vec3\":null,\"Quat\":null,\"Float\":{\"Kind\":\"Float\",\"Wrap\":\"Clamp\",\"Data\":[0,1,0,0,0]}}],\"Events\":[],\"IsAdditive\":false,\"AdditiveReferenceTime\":0}";

		[Test]
		public void SmallClip_Json_MatchesGoldenString()
		{
			var floatCurve = new FloatCurveT();

			floatCurve.AddKey(new FloatKey(
				0f, 1f, 0f, 0f, ETangentMode.Free));

			var clip = new AnimationClipData
			{
				Name = "golden",
				Duration = 1f,
				Wrap = ECurveWrap.Clamp,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"root", EChannelProperty.Custom, "opacity"),
						Float = floatCurve,
					},
				},
			};

			string json = new AnimationSerializer()
				.Serialize(clip, EWireFormat.Json);

			Assert.AreEqual(EXPECTED_JSON, json);
		}
	}
}
