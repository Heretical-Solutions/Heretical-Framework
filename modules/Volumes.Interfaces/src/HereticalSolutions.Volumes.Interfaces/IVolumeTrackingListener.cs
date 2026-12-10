namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Receives enter/exit delta events for tracked targets during
	/// <see cref="IVolumeRegistry.UpdateTracking{TTarget}"/>.
	/// </summary>
	/// <typeparam name="TTarget">Consumer-defined target identity type.</typeparam>
	public interface IVolumeTrackingListener<TTarget>
	{
		/// <summary>
		/// The target newly contains the instance in its membership set.
		/// </summary>
		void OnEnteredVolume(TTarget target, IVolumeInstance instance);

		/// <summary>
		/// The target is no longer inside the instance (it moved out, the instance
		/// moved away, or the instance was removed from the registry).
		/// </summary>
		void OnExitedVolume(TTarget target, IVolumeInstance instance);
	}
}
