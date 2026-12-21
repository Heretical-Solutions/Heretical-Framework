using System.Collections.Generic;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Dictionary-backed <see cref="IAnimationClipLibrary"/>. Registered
	/// as a singleton by the Animation module binder.
	/// </summary>
	public sealed class AnimationClipLibrary : IAnimationClipLibrary
	{
		private readonly Dictionary<string, AnimationClipData> _clips
			= new Dictionary<string, AnimationClipData>();

		/// <inheritdoc/>
		public bool TryGet(string clipId, out AnimationClipData clip)
		{
			return _clips.TryGetValue(clipId, out clip);
		}

		/// <inheritdoc/>
		public void Register(string clipId, AnimationClipData clip)
		{
			_clips[clipId] = clip;
		}

		/// <inheritdoc/>
		public bool Unregister(string clipId)
		{
			return _clips.Remove(clipId);
		}
	}
}
