using HereticalSolutions.Animation.DI;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.DI;

using HereticalSolutions.IK;
using HereticalSolutions.IK.DI;

namespace HereticalSolutions.AnimationRetargeting.DI
{
	/// <summary>
	/// DI binder for the AnimationRetargeting module.
	/// </summary>
	[Binder(
		priority: 20,
		bindTargets: new[]
		{
			typeof(ISkeletonFactory),
			typeof(IBoneMapper),
			typeof(IPassPipeline),
			typeof(ILocatorResolver),
		},
		dependencies: new[] { typeof(IKBinder), typeof(AnimationBinder) },
		module: "AnimationRetargeting")]
	public class AnimationRetargetingBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<ISkeletonFactory, SkeletonFactory>();

			container.RegisterSingleton<IBoneMapper, BoneMapper>();

			// Locators: a factory — each resolution builds a fresh
			// pose-driven resolver whose DynamicLocatorTrackProvider the
			// resolving host wires to its own dynamic locator data (the
			// delegate is per-run state, unsuitable for a singleton).
			container.RegisterFactory<ILocatorResolver>(
				ctx => new PoseDrivenLocatorResolver());

			// Pass pipeline: a factory — each resolution builds a
			// fresh pipeline around a fresh PassContext whose IK solver
			// factory comes from the IK binder. The PassContext's
			// RetargetContext is host-supplied data (skeletons, poses,
			// mapping), so hosts fill it in after resolution; hosts that
			// need a pipeline over an already-existing context construct
			// PassPipeline directly instead.
			container.RegisterFactory<IPassPipeline>(
				ctx => new PassPipeline(
					new PassContext(
						new Retargeting.RetargetContext(),
						ctx.Resolve<IKSolverFactory>())));

			// Clip serialization comes from the Animation family
			// (IAnimationSerializer); clip asset writing is Unity-side
			// (AnimationClipAssetWriter, Animation.Unity.Editor).
		}
	}
}
