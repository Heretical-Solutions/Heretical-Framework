using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Clip-level out-of-range time handling, mirroring the curve
	/// evaluator's wrap rule (Particles precedent): for
	/// <see cref="ECurveWrap.Loop"/> the time repeats within
	/// [0, <c>clip.Duration</c>]; for <see cref="ECurveWrap.Clamp"/> the
	/// time is clamped into that range.
	/// </summary>
	internal static class ClipTime
	{
		/// <summary>
		/// Maps <paramref name="time"/> into the clip's domain according to
		/// its wrap mode. A non-positive duration yields 0 (the channels'
		/// own wrap handling then governs).
		/// </summary>
		public static float Apply(AnimationClipData clip, float time)
		{
			float duration = clip.Duration;

			if (duration <= NumericsHelpers.EPSILON)
			{
				return 0f;
			}

			if (clip.Wrap == ECurveWrap.Loop)
			{
				float wrapped = time % duration;

				if (wrapped < 0f)
				{
					wrapped += duration;
				}

				return wrapped;
			}

			return NumericsHelpers.Clamp(time, 0f, duration);
		}
	}
}
