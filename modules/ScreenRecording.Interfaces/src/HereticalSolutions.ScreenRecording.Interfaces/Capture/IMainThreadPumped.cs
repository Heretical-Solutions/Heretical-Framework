namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A source that must be pumped from the Unity main thread (Unity rendering and
	/// audio APIs are main-thread only — e.g. <c>Camera.Render()</c> throws off the
	/// main thread, verified against Unity 6000). Both the video capture source and
	/// the audio capture source implement this; the composition layer pumps each
	/// once per editor update (EditMode) or end-of-frame (PlayMode).
	/// </summary>
	public interface IMainThreadPumped
	{
		/// <summary>
		/// Advances the source by one main-thread tick: produces/enqueues whatever
		/// output is due. No-op unless the source is capturing. Must be called on
		/// the Unity main thread.
		/// </summary>
		void PumpMainThread();
	}
}
