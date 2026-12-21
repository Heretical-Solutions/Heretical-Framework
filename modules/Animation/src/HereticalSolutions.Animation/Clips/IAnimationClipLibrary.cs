namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Id → clip registry. Used by timelines to resolve clip references;
	/// DI-resolvable via the Animation module binder.
	/// </summary>
	/// <remarks>
	/// Defined in the core assembly (not <c>Animation.Interfaces</c>)
	/// because the contract exposes <see cref="AnimationClipData"/> and
	/// the Interfaces assembly cannot reference the core assembly.
	/// </remarks>
	public interface IAnimationClipLibrary
	{
		/// <summary>
		/// Attempts to get the clip registered under
		/// <paramref name="clipId"/>.
		/// </summary>
		/// <returns><c>true</c> when the id is registered.</returns>
		bool TryGet(string clipId, out AnimationClipData clip);

		/// <summary>
		/// Registers <paramref name="clip"/> under
		/// <paramref name="clipId"/>, replacing any previous registration.
		/// </summary>
		void Register(string clipId, AnimationClipData clip);

		/// <summary>
		/// Removes the registration for <paramref name="clipId"/>.
		/// </summary>
		/// <returns><c>true</c> when a registration was removed.</returns>
		bool Unregister(string clipId);
	}
}
