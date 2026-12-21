using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Samples an <see cref="AnimationClipData"/> at a clip-local time and
	/// writes the evaluated channel values into an
	/// <see cref="IClipOutputSink"/>.
	/// </summary>
	/// <remarks>
	/// Semantics:
	/// <list type="bullet">
	/// <item>Times outside [0, <c>clip.Duration</c>] follow the clip's
	/// <see cref="AnimationClipData.Wrap"/> mode.</item>
	/// <item>Disabled channels are skipped.</item>
	/// <item>A non-<c>null</c> mask skips channels it rejects;
	/// <c>null</c> lets every channel pass.</item>
	/// <item>A <c>weight</c> below 1 lerps/slerps the written
	/// value FROM the sink's current value (read via the sink's
	/// <c>TryGet</c> getters). A getter returning <c>false</c> causes the
	/// full, unweighted value to be written instead. See
	/// <see cref="IClipOutputSink"/> for the contract.</item>
	/// <item>Events are NOT raised by sampling — that is the timeline's
	/// job. Use <see cref="GetEventsBetween"/> to enumerate crossings.
	/// </item>
	/// </list>
	/// The per-channel hot path allocates nothing: evaluation is
	/// allocation-free and no temporaries are created per channel.
	/// </remarks>
	public sealed class ClipSampler
	{
		/// <summary>
		/// Samples <paramref name="clip"/> at <paramref name="time"/>
		/// (clip-local seconds) and writes into <paramref name="sink"/>.
		/// </summary>
		public void Sample(
			AnimationClipData clip,
			float time,
			IClipOutputSink sink,
			IChannelMask mask = null,
			float weight = 1f)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (sink == null)
			{
				throw new ArgumentNullException(nameof(sink));
			}

			float t = ClipTime.Apply(clip, time);

			bool weighted = weight < 1f;

			AnimationChannel[] channels = clip.Channels;

			for (int i = 0; i < channels.Length; i++)
			{
				AnimationChannel channel = channels[i];

				if (channel == null || !channel.Enabled)
				{
					continue;
				}

				if (mask != null && !mask.Matches(channel.Binding))
				{
					continue;
				}

				switch (channel.Binding.Property)
				{
					case EChannelProperty.LocalPosition:

						if (channel.Vec3 != null)
						{
							WriteVec3(
								channel.Vec3, t, sink, channel.Binding.TargetId, weighted,
								weight, WritePosition, sink.TryGetLocalPosition);
						}

						break;

					case EChannelProperty.LocalScale:

						if (channel.Vec3 != null)
						{
							WriteVec3(
								channel.Vec3, t, sink, channel.Binding.TargetId, weighted,
								weight, WriteScale, sink.TryGetLocalScale);
						}

						break;

					case EChannelProperty.LocalRotation:

						if (channel.Quat != null)
						{
							Quaternion value = CurveEvaluator.Evaluate(channel.Quat, t);

							if (weighted
								&& sink.TryGetLocalRotation(
									channel.Binding.TargetId,
									out Quaternion current))
							{
								value = Quaternion.Normalize(
									Quaternion.Slerp(current, value, weight));
							}

							sink.SetLocalRotation(channel.Binding.TargetId, value);
						}

						break;

					case EChannelProperty.Custom:

						// Both slots are legal for Custom; whichever is
						// populated drives the matching custom property.
						if (channel.Float != null)
						{
							float value = CurveEvaluator.Evaluate(channel.Float, t);

							if (weighted
								&& sink.TryGetCustomFloat(
									channel.Binding.TargetId,
									channel.Binding.CustomProperty,
									out float current))
							{
								value = current + (value - current) * weight;
							}

							sink.SetCustomFloat(
								channel.Binding.TargetId,
								channel.Binding.CustomProperty,
								value);
						}

						if (channel.Vec3 != null)
						{
							Vector3 value = CurveEvaluator.Evaluate(channel.Vec3, t);

							if (weighted
								&& sink.TryGetCustomVec3(
									channel.Binding.TargetId,
									channel.Binding.CustomProperty,
									out Vector3 current))
							{
								value = Vector3.Lerp(current, value, weight);
							}

							sink.SetCustomVec3(
								channel.Binding.TargetId,
								channel.Binding.CustomProperty,
								value);
						}

						break;
				}
			}
		}

		private delegate void Vec3Writer(
			IClipOutputSink sink,
			string targetId,
			in Vector3 value);

		private delegate bool Vec3Reader(
			string targetId,
			out Vector3 value);

		private static void WritePosition(
			IClipOutputSink sink,
			string targetId,
			in Vector3 value)
		{
			sink.SetLocalPosition(targetId, value);
		}

		private static void WriteScale(
			IClipOutputSink sink,
			string targetId,
			in Vector3 value)
		{
			sink.SetLocalScale(targetId, value);
		}

		private static void WriteVec3(
			Vec3Curve curve,
			float t,
			IClipOutputSink sink,
			string targetId,
			bool weighted,
			float weight,
			Vec3Writer writer,
			Vec3Reader reader)
		{
			Vector3 value = CurveEvaluator.Evaluate(curve, t);

			if (weighted && reader(targetId, out Vector3 current))
			{
				value = Vector3.Lerp(current, value, weight);
			}

			writer(sink, targetId, value);
		}

		/// <summary>
		/// Enumerates the clip's events crossed while advancing from
		/// <paramref name="t0Exclusive"/> to
		/// <paramref name="t1Inclusive"/> (forward playback, t1 ≥ t0).
		/// The window is open at t0 and closed at t1: an event exactly at
		/// t0 is excluded (it was reported by the previous advance), one
		/// exactly at t1 is included. When <paramref name="loop"/> is
		/// <c>true</c>, times past the clip duration wrap and events are
		/// reported once per lap crossed (loop-aware). The result is
		/// sorted by crossing time (stable for equal times).
		/// </summary>
		/// <returns>
		/// The crossed events in crossing order. Empty when nothing was
		/// crossed.
		/// </returns>
		public IReadOnlyList<ClipEvent> GetEventsBetween(
			AnimationClipData clip,
			float t0Exclusive,
			float t1Inclusive,
			bool loop)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (t1Inclusive < t0Exclusive)
			{
				throw new ArgumentException(
					"t1 must be greater than or equal to t0.",
					nameof(t1Inclusive));
			}

			var crossings = new List<(float Crossing, int Order, ClipEvent Event)>();

			ClipEvent[] events = clip.Events;

			if (!loop)
			{
				for (int i = 0; i < events.Length; i++)
				{
					ClipEvent clipEvent = events[i];

					if (clipEvent.Time > t0Exclusive
						&& clipEvent.Time <= t1Inclusive)
					{
						crossings.Add((clipEvent.Time, i, clipEvent));
					}
				}
			}
			else
			{
				float duration = clip.Duration;

				if (duration <= NumericsHelpers.EPSILON)
				{
					return new ClipEvent[0];
				}

				for (int i = 0; i < events.Length; i++)
				{
					ClipEvent clipEvent = events[i];

					// Normalize the event time into [0, duration).
					float eventTime = clipEvent.Time % duration;

					if (eventTime < 0f)
					{
						eventTime += duration;
					}

					// First occurrence of this event at or after t0 in
					// absolute playback time.
					double laps = global::System.Math.Floor(
						(t0Exclusive - (double)eventTime) / duration);

					double occurrence = eventTime + laps * duration;

					// The window is open at t0: occurrences at exactly t0
					// were already reported by the previous advance.
					if (occurrence <= t0Exclusive)
					{
						occurrence += duration;
					}

					while (occurrence <= t1Inclusive)
					{
						crossings.Add(((float)occurrence, i, clipEvent));

						occurrence += duration;
					}
				}
			}

			crossings.Sort(
				(a, b) => a.Crossing != b.Crossing
					? a.Crossing.CompareTo(b.Crossing)
					: a.Order.CompareTo(b.Order));

			var result = new ClipEvent[crossings.Count];

			for (int i = 0; i < crossings.Count; i++)
			{
				result[i] = crossings[i].Event;
			}

			return result;
		}
	}
}
