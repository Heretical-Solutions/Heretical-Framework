using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Serialization;

using HereticalSolutions.DI;

namespace HereticalSolutions.Animation.DI
{
	/// <summary>
	/// DIV2 binder for the Animation module. Registers the clip library
	/// and the clip/timeline text serializer.
	/// </summary>
	[Binder(
		priority: 15,
		bindTargets: new[]
		{
			typeof(IAnimationClipLibrary),
			typeof(IAnimationSerializer)
		},
		module: "Animation")]
	public class AnimationBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<IAnimationClipLibrary, AnimationClipLibrary>();

			container.RegisterSingleton<IAnimationSerializer, AnimationSerializer>();
		}
	}
}
