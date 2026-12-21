using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Animation;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Passes
{
	/// <summary>
	/// Pass pipeline mechanics: insertion sorts ascending by
	/// <see cref="IPass.Order"/>, disabled passes are skipped, per-frame
	/// execution counts, and pass-appended metrics land on the context.
	/// </summary>
	[TestFixture]
	public class PassPipelineTests
	{
		/// <summary>Minimal recording pass.</summary>
		private sealed class FakePass : IPass
		{
			public FakePass(string name, int order)
			{
				Name = name;
				Order = order;
			}

			public string Name { get; }

			public bool Enabled { get; set; } = true;

			public int Order { get; }

			public int ApplyCount;

			public System.Collections.Generic.List<int> ApplySequence;

			public float MetricValue;

			public void Apply(PassContext ctx)
			{
				ApplyCount++;

				ApplySequence?.Add(Order);

				if (MetricValue != 0f)
				{
					ctx.Metrics.Append(Name, "Value", MetricValue);
				}
			}
		}

		private static SkeletonModel BuildRig(string rootId)
		{
			return RetargetTestRigs.CreateRig(
				rootId,
				RetargetTestRigs.Bone(
					rootId, -1, Vector3.Zero, Quaternion.Identity));
		}

		private static PassContext CreateContext(SkeletonModel rig)
		{
			PoseState pose = RetargetTestRigs.RestPose(rig);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				rig, pose, rig, pose, RetargetTestRigs.CreateProfile());

			return new PassContext(retarget, null);
		}

		[Test]
		public void Add_SortsPassesAscendingByOrder()
		{
			SkeletonModel rig = BuildRig("root");

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(new FakePass("c", 30));
			pipeline.Add(new FakePass("a", 10));
			pipeline.Add(new FakePass("b", 20));

			Assert.AreEqual(3, pipeline.Passes.Count);
			Assert.AreEqual("a", pipeline.Passes[0].Name);
			Assert.AreEqual("b", pipeline.Passes[1].Name);
			Assert.AreEqual("c", pipeline.Passes[2].Name);
		}

		[Test]
		public void Add_EqualOrdersKeepInsertionOrder()
		{
			SkeletonModel rig = BuildRig("root");

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(new FakePass("first", 20));
			pipeline.Add(new FakePass("second", 20));

			Assert.AreEqual("first", pipeline.Passes[0].Name);
			Assert.AreEqual("second", pipeline.Passes[1].Name);
		}

		[Test]
		public void ApplyFrame_RunsPassesInOrder()
		{
			SkeletonModel rig = BuildRig("root");

			var sequence = new System.Collections.Generic.List<int>();

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(new FakePass("late", 90)
			{
				ApplySequence = sequence
			});
			pipeline.Add(new FakePass("early", 10)
			{
				ApplySequence = sequence
			});

			pipeline.ApplyFrame();

			Assert.AreEqual(2, sequence.Count);
			Assert.AreEqual(10, sequence[0]);
			Assert.AreEqual(90, sequence[1]);
		}

		[Test]
		public void ApplyFrame_SkipsDisabledPasses()
		{
			SkeletonModel rig = BuildRig("root");

			var enabled = new FakePass("enabled", 10);
			var disabled = new FakePass("disabled", 20) { Enabled = false };

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(enabled);
			pipeline.Add(disabled);

			pipeline.ApplyFrame();

			Assert.AreEqual(1, enabled.ApplyCount);
			Assert.AreEqual(0, disabled.ApplyCount);
		}

		[Test]
		public void ApplyTrack_RunsEnabledPassesOncePerFrame()
		{
			SkeletonModel rig = BuildRig("root");

			PoseState pose = RetargetTestRigs.RestPose(rig);

			BonePose[] rest = pose.Local;

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 2f / 30f,
				Frames = new[]
				{
					new[] { rest[0] },
					new[] { rest[0] },
					new[] { rest[0] }
				}
			};

			var counting = new FakePass("counting", 10);
			var disabled = new FakePass("disabled", 20) { Enabled = false };

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(counting);
			pipeline.Add(disabled);

			pipeline.ApplyTrack(track);

			Assert.AreEqual(3, counting.ApplyCount,
				"One Apply per source frame.");
			Assert.AreEqual(0, disabled.ApplyCount);
		}

		[Test]
		public void ApplyTrack_PublishesFrameCoordinates()
		{
			SkeletonModel rig = BuildRig("root");

			PoseState pose = RetargetTestRigs.RestPose(rig);

			BonePose[] rest = pose.Local;

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 1f / 30f,
				Frames = new[]
				{
					new[] { rest[0] },
					new[] { rest[0] }
				}
			};

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.ApplyTrack(track);

			Assert.AreEqual(1, pipeline.Context.FrameIndex);
			Assert.AreEqual(1f / 30f, pipeline.Context.FrameTime,
				RetargetTestRigs.TOLERANCE);
		}

		[Test]
		public void Apply_AppendedMetricsAreRecorded()
		{
			SkeletonModel rig = BuildRig("root");

			var pipeline = new PassPipeline(CreateContext(rig));

			pipeline.Add(new FakePass("metric pass", 10) { MetricValue = 42f });

			pipeline.ApplyFrame();

			Assert.AreEqual(1, pipeline.Context.Metrics.Entries.Count);
			Assert.AreEqual("metric pass",
				pipeline.Context.Metrics.Entries[0].PassName);
			Assert.AreEqual("Value",
				pipeline.Context.Metrics.Entries[0].Label);
			Assert.AreEqual(42f,
				pipeline.Context.Metrics.Entries[0].Value,
				RetargetTestRigs.TOLERANCE);
		}
	}
}
