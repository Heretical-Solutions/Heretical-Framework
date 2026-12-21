using System;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

namespace HereticalSolutions.AnimationRetargeting.Layers
{
	/// <summary>
	/// Deep-copy snapshots of <see cref="AnimationClipData"/> — the
	/// session-scoped undo primitive for working-clip curve edits
	/// (ARCHITECTURE §10; the persistent, Unity-Undo-tracked workbench
	/// asset is a Unity-side concern, so the editor session keeps snapshot
	/// stacks of plain clip data instead).
	/// </summary>
	/// <remarks>
	/// The copy is structural: channels, curve keys (tangents and modes
	/// included), events, and the scalar fields are duplicated, so
	/// mutating the copy never affects the source. Wrap modes travel with
	/// their curves. Keys are re-added in sorted order through the public
	/// <c>AddKey</c> path (the curve-internal bulk replace is not visible
	/// outside the Animation assembly): <see cref="ETangentMode.Free"/>
	/// tangents survive verbatim, auto-resolved tangents are re-solved by
	/// the same deterministic solver, so the copy evaluates identically.
	/// Quaternion curves keep their source's sign-unrolled keys (the
	/// evaluator also corrects stray signs defensively).
	/// </remarks>
	public static class ClipSnapshot
	{
		/// <summary>
		/// Deep-copies <paramref name="clip"/>.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="clip"/> is <c>null</c>.
		/// </exception>
		public static AnimationClipData DeepCopy(AnimationClipData clip)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			AnimationChannel[] channels = clip.Channels ?? new AnimationChannel[0];

			var channelCopies = new AnimationChannel[channels.Length];

			for (int i = 0; i < channels.Length; i++)
			{
				channelCopies[i] = CopyChannel(channels[i]);
			}

			ClipEvent[] events = clip.Events ?? new ClipEvent[0];

			var eventCopies = new ClipEvent[events.Length];

			for (int i = 0; i < events.Length; i++)
			{
				ClipEvent source = events[i];

				if (source == null)
				{
					continue;
				}

				eventCopies[i] = new ClipEvent(
					source.Time,
					source.Id,
					source.FloatParam,
					source.StringParam);
			}

			return new AnimationClipData
			{
				Name = clip.Name,
				FrameRate = clip.FrameRate,
				Duration = clip.Duration,
				Wrap = clip.Wrap,
				Channels = channelCopies,
				Events = eventCopies,
				IsAdditive = clip.IsAdditive,
				AdditiveReferenceTime = clip.AdditiveReferenceTime
			};
		}

		private static AnimationChannel CopyChannel(AnimationChannel channel)
		{
			if (channel == null)
			{
				return null;
			}

			return new AnimationChannel
			{
				Binding = channel.Binding,
				Vec3 = channel.Vec3 != null ? Copy(channel.Vec3) : null,
				Quat = channel.Quat != null ? Copy(channel.Quat) : null,
				Float = channel.Float != null ? Copy(channel.Float) : null,
				Enabled = channel.Enabled
			};
		}

		private static Vec3Curve Copy(Vec3Curve curve)
		{
			var copy = new Vec3Curve { Wrap = curve.Wrap };

			for (int k = 0; k < curve.KeyCount; k++)
			{
				copy.AddKey(curve.GetKey(k));
			}

			return copy;
		}

		private static QuatCurve Copy(QuatCurve curve)
		{
			var copy = new QuatCurve { Wrap = curve.Wrap };

			for (int k = 0; k < curve.KeyCount; k++)
			{
				copy.AddKey(curve.GetKey(k));
			}

			return copy;
		}

		private static FloatCurveT Copy(FloatCurveT curve)
		{
			var copy = new FloatCurveT { Wrap = curve.Wrap };

			for (int k = 0; k < curve.KeyCount; k++)
			{
				copy.AddKey(curve.GetKey(k));
			}

			return copy;
		}
	}
}
