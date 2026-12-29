using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.IK.DI;

using NUnit.Framework;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// Headless integration tests for the unified character pipeline: the
	/// composition of the skeletal leg (a stand-in clip sampler), the constraint
	/// leg (a recording pass over a seeded retarget context), and the runtime IK
	/// leg (a real <see cref="HereticalSolutions.IK.DI.DefaultIKSolverFactory"/>
	/// solver planting a foot at a world goal) into one final pose. No GPU and no
	/// ozz native library are required.
	/// </summary>
	[TestFixture]
	public sealed class CharacterAnimatorTests
	{
		private static readonly Vector3 FootGoal = new Vector3(0.2f, -0.1f, 0f);

		private static readonly Vector3 FootRest = new Vector3(0f, -0.2f, 0f);

		private SkeletonModel _skeleton;

		private TestClipSampler _sampler;

		private DefaultIKSolverFactory _factory;

		[SetUp]
		public void SetUp()
		{
			_skeleton = TestSkeletons.CreateLegSkeleton().Skeleton;

			_sampler = new TestClipSampler();

			_factory = new DefaultIKSolverFactory();
		}

		private CharacterAnimator CreateAnimator(IPass[] passes = null)
		{
			return new CharacterAnimator(_skeleton, _sampler, passes, _factory);
		}

		private static CharacterIkTarget FootTarget(Vector3 goal, float weight = 1f)
		{
			return new CharacterIkTarget
			{
				Label = "leftFoot",
				ChainBoneIds = new[] { "thigh", "shin", "foot" },
				GoalPosition = goal,
				Solver = EChainSolver.Auto,
				Weight = weight
			};
		}

		[Test]
		public void Ctor_NullArguments_Throw()
		{
			Assert.That(
				() => new CharacterAnimator(null, _sampler, null, _factory),
				Throws.TypeOf<ArgumentNullException>());

			Assert.That(
				() => new CharacterAnimator(_skeleton, null, null, _factory),
				Throws.TypeOf<ArgumentNullException>());

			Assert.That(
				() => new CharacterAnimator(_skeleton, _sampler, null, null),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void Properties_ExposeSkeletonClipAndPose()
		{
			CharacterAnimator animator = CreateAnimator();

			Assert.That(animator.Skeleton, Is.SameAs(_skeleton));
			Assert.That(animator.ClipSource, Is.SameAs(_sampler));
			Assert.That(animator.Pose, Is.Not.Null);
			Assert.That(animator.Pose.Skeleton, Is.SameAs(_skeleton));
			Assert.That(animator.IkTargets, Is.Empty);
		}

		[Test]
		public void Evaluate_SamplesTheClipSource()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.Evaluate(0.5f);

			Assert.That(_sampler.SampleCount, Is.EqualTo(1));
			Assert.That(_sampler.LastTime, Is.EqualTo(0.5f));
		}

		[Test]
		public void Evaluate_PlantsFootAtIkGoal()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(FootGoal));

			animator.Evaluate(0f);

			int foot = _skeleton.IndexOf("foot");

			Assert.That(
				Vector3.Distance(animator.Pose.WorldPositions[foot], FootGoal),
				Is.LessThan(0.01f));
		}

		[Test]
		public void Evaluate_WeightZero_LeavesFootAtRest()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(FootGoal, weight: 0f));

			animator.Evaluate(0f);

			int foot = _skeleton.IndexOf("foot");

			Assert.That(
				Vector3.Distance(animator.Pose.WorldPositions[foot], FootRest),
				Is.LessThan(0.01f));
		}

		[Test]
		public void Evaluate_WeightOne_ReachesGoalExactly()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(FootGoal, weight: 1f));

			animator.Evaluate(0f);

			int foot = _skeleton.IndexOf("foot");

			Assert.That(
				Vector3.Distance(animator.Pose.WorldPositions[foot], FootGoal),
				Is.LessThan(0.005f));
		}

		[Test]
		public void ConstraintPass_RunsAndMarkerSurvivesToFinalPose()
		{
			RecordingConstraintPass pass = new RecordingConstraintPass
			{
				MarkerRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.1f)
			};

			CharacterAnimator animator = CreateAnimator(new[] { pass });

			animator.Evaluate(0f);

			Assert.That(pass.ApplyCount, Is.EqualTo(1));

			int hip = _skeleton.IndexOf("hip");

			Assert.That(
				animator.Pose.Local[hip].LocalRotation,
				Is.EqualTo(pass.MarkerRotation));
		}

		[Test]
		public void ConstraintPass_SeesSeededPosesAndFreshWorldScratch()
		{
			RecordingConstraintPass pass = new RecordingConstraintPass();

			CharacterAnimator animator = CreateAnimator(new[] { pass });

			animator.Evaluate(0f);

			Assert.That(pass.SourcePoseSeeded, Is.True);
			Assert.That(pass.TargetPoseSeeded, Is.True);
			Assert.That(pass.WorldScratchFresh, Is.True);
		}

		[Test]
		public void FullComposition_SkeletalConstraintIk_AllLegsApply()
		{
			RecordingConstraintPass pass = new RecordingConstraintPass
			{
				MarkerRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.05f)
			};

			CharacterAnimator animator = CreateAnimator(new[] { pass });

			animator.SetIkTarget(FootTarget(FootGoal));

			animator.Evaluate(0f);

			int foot = _skeleton.IndexOf("foot");
			int hip = _skeleton.IndexOf("hip");

			Assert.That(pass.ApplyCount, Is.EqualTo(1));

			Assert.That(
				Vector3.Distance(animator.Pose.WorldPositions[foot], FootGoal),
				Is.LessThan(0.02f));

			Assert.That(
				animator.Pose.Local[hip].LocalRotation,
				Is.EqualTo(pass.MarkerRotation));
		}

		[Test]
		public void SetIkTarget_UnknownBoneInChain_Throws()
		{
			CharacterAnimator animator = CreateAnimator();

			Assert.That(
				() => animator.SetIkTarget(new CharacterIkTarget
				{
					Label = "leftFoot",
					ChainBoneIds = new[] { "thigh", "nope", "foot" }
				}),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void SetIkTarget_NonContiguousChain_Throws()
		{
			CharacterAnimator animator = CreateAnimator();

			Assert.That(
				() => animator.SetIkTarget(new CharacterIkTarget
				{
					Label = "leftFoot",
					ChainBoneIds = new[] { "hip", "foot" }
				}),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void SetIkTarget_ShortChainOrEmptyLabel_Throws()
		{
			CharacterAnimator animator = CreateAnimator();

			Assert.That(
				() => animator.SetIkTarget(new CharacterIkTarget
				{
					Label = "leftFoot",
					ChainBoneIds = new[] { "thigh" }
				}),
				Throws.TypeOf<ArgumentException>());

			Assert.That(
				() => animator.SetIkTarget(new CharacterIkTarget
				{
					Label = "",
					ChainBoneIds = new[] { "thigh", "shin", "foot" }
				}),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void SetIkTarget_ReplacesByLabel()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(new Vector3(0.2f, -0.1f, 0f)));
			animator.SetIkTarget(FootTarget(new Vector3(0.1f, 0f, 0f)));

			Assert.That(animator.IkTargets, Has.Count.EqualTo(1));
		}

		[Test]
		public void RemoveIkTarget_RemovesAndReports()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(FootGoal));

			Assert.That(animator.RemoveIkTarget("leftFoot"), Is.True);
			Assert.That(animator.RemoveIkTarget("leftFoot"), Is.False);
			Assert.That(animator.IkTargets, Is.Empty);
		}

		[Test]
		public void IkTargets_ReflectsRegistrations()
		{
			CharacterAnimator animator = CreateAnimator();

			animator.SetIkTarget(FootTarget(FootGoal));

			animator.SetIkTarget(new CharacterIkTarget
			{
				Label = "rightFoot",
				ChainBoneIds = new[] { "thigh", "shin", "foot" },
				GoalPosition = new Vector3(-0.2f, -0.1f, 0f)
			});

			Assert.That(animator.IkTargets, Has.Count.EqualTo(2));
		}
	}
}