using System.Numerics;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// One tracked target's identity and current world position for a tracking update.
	/// </summary>
	/// <typeparam name="TTarget">Consumer-defined target identity type.</typeparam>
	public readonly struct VolumeTargetSample<TTarget>
	{
		/// <summary>Consumer-defined target identity (an entity id, a camera, ...).</summary>
		public readonly TTarget Target;

		/// <summary>Current world position of the target.</summary>
		public readonly Vector3 Position;

		public VolumeTargetSample(TTarget target, Vector3 position)
		{
			Target = target;
			Position = position;
		}
	}
}
