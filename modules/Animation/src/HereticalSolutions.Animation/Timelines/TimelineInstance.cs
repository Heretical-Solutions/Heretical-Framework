using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Timelines
{
	/// <summary>
	/// Deterministic forward-only player for a <see cref="TimelineData"/>:
	/// advances its playhead, evaluates the active clip refs of every
	/// non-muted track into a pose, flushes it into an
	/// <see cref="IClipOutputSink"/>, and accumulates the events crossed
	/// since the last drain.
	/// </summary>
	/// <remarks>
	/// <b>Time.</b> <see cref="Update"/> advances
	/// <c>Time += dt × Speed</c>. Forward playback only — a negative
	/// <see cref="Speed"/> throws. With <see cref="TimelineData.Wrap"/> =
	/// <see cref="ECurveWrap.Clamp"/> the time clamps at
	/// <see cref="TimelineData.Duration"/> and <see cref="Playing"/> flips
	/// to <c>false</c> when the end is reached or passed; with
	/// <see cref="ECurveWrap.Loop"/> the time wraps into [0, Duration).
	/// When <see cref="Playing"/> is <c>false</c>, <see cref="Update"/> is
	/// a no-op (nothing is sampled, no events accumulate); set
	/// <see cref="Playing"/> back to <c>true</c> to resume. Setting
	/// <see cref="Time"/> directly is a scrub: no events are raised for
	/// the jump.
	/// </remarks>
	/// <remarks>
	/// <b>Evaluation.</b> Per update, the active refs of each non-muted
	/// track are resolved (<see cref="TimelineClipRef.Embedded"/> takes
	/// precedence; a <see cref="TimelineClipRef.ClipId"/> missing from the
	/// library skips that ref without throwing) and sampled into scratch
	/// <see cref="PoseAccumulator"/>s, which are then composed with
	/// <see cref="ClipBlender"/>-consistent semantics: the first track is
	/// the base track — its active refs blend with each other in array
	/// order as weighted overrides — and every later track applies its
	/// refs over the accumulated pose (override or additive per ref,
	/// <see cref="TimelineClipRef.Mask"/> restricting the affected
	/// channels). Refs whose effective weight is 0 contribute nothing. The
	/// accumulated pose is flushed into the sink; a value written by an
	/// earlier update but by no current ref stays untouched in the sink.
	/// The approach is implemented per-track via
	/// <see cref="ClipSampler"/> into per-ref accumulators because
	/// <see cref="ClipBlender"/> composes a single clip stack, not a
	/// timeline of timed refs.
	/// </remarks>
	/// <remarks>
	/// <b>Ref timing.</b> A ref is active while the timeline time is in
	/// [Start, Start + clip.Duration/Speed) (the ref's active interval;
	/// non-positive <see cref="TimelineClipRef.Speed"/> makes the ref
	/// inert). The clip-local sample time is
	/// <c>Offset + (timelineTime − Start) × Speed</c>. The effective
	/// weight is <c>Weight × ease(timelineTime)</c>, where ease ramps
	/// linearly 0→1 over <see cref="TimelineClipRef.EaseIn"/> at the
	/// interval start and 1→0 over <see cref="TimelineClipRef.EaseOut"/>
	/// at the interval end (the tighter ramp wins where they overlap).
	/// </remarks>
	/// <remarks>
	/// <b>Events.</b> Events raised per update are the markers of every
	/// marker track crossed while the playhead advanced, plus the events
	/// of every active ref whose clip-local window was crossed. Windows
	/// are open at the start and closed at the end — an event exactly at
	/// the current <see cref="Time"/> after an update was crossed, one
	/// exactly at the previous time was not (it was reported by the
	/// previous update). With <see cref="ECurveWrap.Loop"/>, wrapped
	/// markers/events re-fire once per lap, on the lap that crosses them.
	/// A clamped timeline never raises events past
	/// <see cref="TimelineData.Duration"/>. Drained events are sorted by
	/// crossing time (stable for equal times). Marker payloads are
	/// drained as the reused <see cref="ClipEvent"/> instances (their
	/// <see cref="ClipEvent.Time"/> is the marker's timeline time, and
	/// wrapped laps report the same source time again); clip events are
	/// drained as fresh copies whose <see cref="ClipEvent.Time"/> is
	/// remapped to the timeline crossing time.
	/// </remarks>
	/// <remarks>
	/// <b>Allocations:</b> the scratch accumulators are instance state
	/// reused across updates; steady-state updates allocate only for event
	/// crossings (the drained buffer plus a mapped copy per crossed event)
	/// and the documented accumulator growth.
	/// </remarks>
	public sealed class TimelineInstance
	{
		private readonly TimelineData _timeline;

		private readonly ClipSampler _sampler = new ClipSampler();

		private readonly PoseAccumulator _trackPose = new PoseAccumulator();

		private readonly PoseAccumulator _refPose = new PoseAccumulator();

		private readonly PoseAccumulator _referencePose = new PoseAccumulator();

		private readonly List<(float Progress, float Crossing, int Order, ClipEvent Event)> _crossings
			= new List<(float, float, int, ClipEvent)>();

		private readonly List<ClipEvent> _pending = new List<ClipEvent>();

		private readonly List<ClipEvent> _drained = new List<ClipEvent>();

		/// <summary>
		/// Creates an instance playing <paramref name="timeline"/> from
		/// time 0 at speed 1.
		/// </summary>
		public TimelineInstance(TimelineData timeline)
		{
			if (timeline == null)
			{
				throw new ArgumentNullException(nameof(timeline));
			}

			_timeline = timeline;
		}

		/// <summary>The timeline this instance plays.</summary>
		public TimelineData Timeline
		{
			get => _timeline;
		}

		/// <summary>
		/// Current playhead time in timeline seconds. Setting it directly
		/// is a scrub: no events are raised for the jumped range.
		/// </summary>
		public float Time;

		/// <summary>
		/// Playhead rate multiplier: <see cref="Time"/> advances at
		/// <c>dt × Speed</c>. Must not be negative (forward playback
		/// only).
		/// </summary>
		public float Speed = 1f;

		/// <summary>
		/// <c>false</c> stops <see cref="Update"/> from advancing (no
		/// sampling, no events). A clamped timeline flips this to
		/// <c>false</c> when it reaches or passes its end.
		/// </summary>
		public bool Playing = true;

		/// <summary>
		/// Advances the playhead by <c>dt × <see cref="Speed"/></c>,
		/// evaluates the timeline at the new time, and pushes the result
		/// into <paramref name="sink"/>. Events crossed while advancing
		/// accumulate until <see cref="DrainEvents"/>.
		/// </summary>
		public void Update(
			float dt,
			IAnimationClipLibrary library,
			IClipOutputSink sink)
		{
			if (library == null)
			{
				throw new ArgumentNullException(nameof(library));
			}

			if (sink == null)
			{
				throw new ArgumentNullException(nameof(sink));
			}

			if (Speed < 0f)
			{
				throw new InvalidOperationException(
					"TimelineInstance plays forward only: Speed must not be negative.");
			}

			if (!Playing)
			{
				return;
			}

			float t0 = Time;

			float t1 = t0 + dt * Speed;

			float duration = _timeline.Duration;

			bool loop = _timeline.Wrap == ECurveWrap.Loop
				&& duration > NumericsHelpers.EPSILON;

			float evalTime;

			if (loop)
			{
				evalTime = t1 % duration;

				if (evalTime < 0f)
				{
					evalTime += duration;
				}

				Time = evalTime;
			}
			else
			{
				// Clamp: the playhead cannot leave [0, Duration] and the
				// timeline stops at the end.
				if (t1 >= duration)
				{
					t1 = duration;

					Playing = false;
				}
				else if (t1 < 0f)
				{
					t1 = 0f;
				}

				evalTime = t1;

				Time = t1;
			}

			CollectEvents(t0, t1, library, loop, duration);

			Evaluate(evalTime, library, sink);
		}

		/// <summary>
		/// Returns the events raised since the previous
		/// <see cref="DrainEvents"/> call (or since construction), sorted
		/// by crossing time (stable for equal times), and clears the
		/// pending buffer.
		/// </summary>
		/// <returns>The drained events. Empty when nothing was crossed.</returns>
		public IReadOnlyList<ClipEvent> DrainEvents()
		{
			_drained.Clear();

			_drained.AddRange(_pending);

			_pending.Clear();

			return _drained;
		}

		#region Evaluation

		private void Evaluate(
			float evalTime,
			IAnimationClipLibrary library,
			IClipOutputSink sink)
		{
			TimelineTrack[] tracks = _timeline.Tracks;

			if (tracks == null)
			{
				return;
			}

			// Shared base-pose scratch, mirroring ClipBlender's _basePose:
			// track 0 establishes it, later tracks blend over it.
			PoseAccumulator basePose = null;

			for (int trackIndex = 0; trackIndex < tracks.Length; trackIndex++)
			{
				TimelineTrack track = tracks[trackIndex];

				if (track == null || track.Muted)
				{
					continue;
				}

				TimelineClipRef[] clips = track.Clips;

				if (clips == null)
				{
					continue;
				}

				bool isBaseTrack = basePose == null;

				if (isBaseTrack)
				{
					basePose = _trackPose;

					basePose.Clear();
				}

				for (int clipIndex = 0; clipIndex < clips.Length; clipIndex++)
				{
					TimelineClipRef clipRef = clips[clipIndex];

					if (clipRef == null || clipRef.Speed <= 0f)
					{
						continue;
					}

					AnimationClipData clip = ResolveClip(clipRef, library);

					if (clip == null)
					{
						// Missing ClipId in the library: skip the ref.
						continue;
					}

					float length = clip.Duration / clipRef.Speed;

					if (evalTime < clipRef.Start
						|| evalTime >= clipRef.Start + length)
					{
						continue;
					}

					float weight = NumericsHelpers.Clamp01(
						clipRef.Weight * Ease(evalTime, clipRef, length));

					if (weight <= 0f)
					{
						continue;
					}

					float localTime = clipRef.Offset
						+ (evalTime - clipRef.Start) * clipRef.Speed;

					if (isBaseTrack)
					{
						// Base track: refs establish the pose, blending
						// with each other in array order as weighted
						// overrides.
						ApplyOverride(
							basePose, clip, localTime, clipRef.Mask, weight);
					}
					else if (clipRef.Additive)
					{
						ApplyAdditive(
							basePose, clip, localTime, clipRef.Mask, weight);
					}
					else
					{
						ApplyOverride(
							basePose, clip, localTime, clipRef.Mask, weight);
					}
				}
			}

			basePose?.FlushTo(sink);
		}

		private static AnimationClipData ResolveClip(
			TimelineClipRef clipRef,
			IAnimationClipLibrary library)
		{
			if (clipRef.Embedded != null)
			{
				return clipRef.Embedded;
			}

			if (clipRef.ClipId != null
				&& library.TryGet(clipRef.ClipId, out AnimationClipData clip))
			{
				return clip;
			}

			return null;
		}

		private static float Ease(
			float timelineTime,
			TimelineClipRef clipRef,
			float length)
		{
			float factor = 1f;

			if (clipRef.EaseIn > 0f)
			{
				factor = MathF.Min(
					factor,
					(timelineTime - clipRef.Start) / clipRef.EaseIn);
			}

			if (clipRef.EaseOut > 0f)
			{
				factor = MathF.Min(
					factor,
					(clipRef.Start + length - timelineTime) / clipRef.EaseOut);
			}

			return NumericsHelpers.Clamp01(factor);
		}

		private void ApplyOverride(
			PoseAccumulator basePose,
			AnimationClipData clip,
			float time,
			IChannelMask mask,
			float weight)
		{
			_refPose.Clear();

			_sampler.Sample(clip, time, _refPose, mask);

			MergePositions(basePose, _refPose.Positions, weight);
			MergeRotations(basePose, _refPose.Rotations, weight);
			MergeScales(basePose, _refPose.Scales, weight);
			MergeCustomFloats(basePose, _refPose.CustomFloats, weight);
			MergeCustomVec3s(basePose, _refPose.CustomVec3s, weight);
		}

		private void ApplyAdditive(
			PoseAccumulator basePose,
			AnimationClipData clip,
			float time,
			IChannelMask mask,
			float weight)
		{
			// ClipBlender-consistent strictness: only clips baked as
			// deltas (IsAdditive) are valid additive layers.
			if (!clip.IsAdditive)
			{
				return;
			}

			_refPose.Clear();

			_sampler.Sample(clip, time, _refPose, mask);

			_referencePose.Clear();

			_sampler.Sample(
				clip, clip.AdditiveReferenceTime, _referencePose, mask);

			ComposePositions(
				basePose, _refPose.Positions, _referencePose, weight);
			ComposeRotations(
				basePose, _refPose.Rotations, _referencePose, weight);
			ComposeScales(
				basePose, _refPose.Scales, _referencePose, weight);
			ComposeCustomFloats(
				basePose, _refPose.CustomFloats, _referencePose, weight);
			ComposeCustomVec3s(
				basePose, _refPose.CustomVec3s, _referencePose, weight);
		}

		private static void MergePositions(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (basePose.TryGetLocalPosition(pair.Key, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				basePose.SetLocalPosition(pair.Key, value);
			}
		}

		private static void MergeRotations(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Quaternion> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Quaternion> pair in layerValues)
			{
				Quaternion value = pair.Value;

				if (basePose.TryGetLocalRotation(pair.Key, out Quaternion baseValue))
				{
					value = Quaternion.Normalize(
						Quaternion.Slerp(baseValue, value, weight));
				}

				basePose.SetLocalRotation(pair.Key, value);
			}
		}

		private static void MergeScales(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (basePose.TryGetLocalScale(pair.Key, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				basePose.SetLocalScale(pair.Key, value);
			}
		}

		private static void MergeCustomFloats(
			PoseAccumulator basePose,
			IReadOnlyDictionary<(string TargetId, string Property), float> layerValues,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), float> pair in layerValues)
			{
				float value = pair.Value;

				if (basePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float baseValue))
				{
					value = baseValue + (value - baseValue) * weight;
				}

				basePose.SetCustomFloat(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private static void MergeCustomVec3s(
			PoseAccumulator basePose,
			IReadOnlyDictionary<(string TargetId, string Property), Vector3> layerValues,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), Vector3> pair in layerValues)
			{
				Vector3 value = pair.Value;

				if (basePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 baseValue))
				{
					value = Vector3.Lerp(baseValue, value, weight);
				}

				basePose.SetCustomVec3(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private static void ComposePositions(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				referencePose.TryGetLocalPosition(pair.Key, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (basePose.TryGetLocalPosition(pair.Key, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				basePose.SetLocalPosition(pair.Key, value);
			}
		}

		private static void ComposeRotations(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Quaternion> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Quaternion> pair in layerValues)
			{
				Quaternion delta = pair.Value;

				if (referencePose.TryGetLocalRotation(pair.Key, out Quaternion reference))
				{
					// Delta in the reference pose's frame:
					// value = delta · reference ⇒ delta = value · reference⁻¹.
					delta = Quaternion.Normalize(
						Quaternion.Multiply(pair.Value, Quaternion.Inverse(reference)));
				}

				Quaternion scaledDelta = Quaternion.Normalize(
					Quaternion.Slerp(Quaternion.Identity, delta, weight));

				Quaternion value = Quaternion.Normalize(
					Quaternion.Multiply(scaledDelta, reference));

				if (basePose.TryGetLocalRotation(pair.Key, out Quaternion baseValue))
				{
					value = Quaternion.Normalize(
						Quaternion.Multiply(scaledDelta, baseValue));
				}

				basePose.SetLocalRotation(pair.Key, value);
			}
		}

		private static void ComposeScales(
			PoseAccumulator basePose,
			IReadOnlyDictionary<string, Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<string, Vector3> pair in layerValues)
			{
				referencePose.TryGetLocalScale(pair.Key, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (basePose.TryGetLocalScale(pair.Key, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				basePose.SetLocalScale(pair.Key, value);
			}
		}

		private static void ComposeCustomFloats(
			PoseAccumulator basePose,
			IReadOnlyDictionary<(string TargetId, string Property), float> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), float> pair in layerValues)
			{
				referencePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float reference);

				float delta = (pair.Value - reference) * weight;

				float value = reference + delta;

				if (basePose.TryGetCustomFloat(
					pair.Key.TargetId, pair.Key.Property, out float baseValue))
				{
					value = baseValue + delta;
				}

				basePose.SetCustomFloat(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		private static void ComposeCustomVec3s(
			PoseAccumulator basePose,
			IReadOnlyDictionary<(string TargetId, string Property), Vector3> layerValues,
			PoseAccumulator referencePose,
			float weight)
		{
			foreach (KeyValuePair<(string TargetId, string Property), Vector3> pair in layerValues)
			{
				referencePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 reference);

				Vector3 delta = (pair.Value - reference) * weight;

				Vector3 value = reference + delta;

				if (basePose.TryGetCustomVec3(
					pair.Key.TargetId, pair.Key.Property, out Vector3 baseValue))
				{
					value = baseValue + delta;
				}

				basePose.SetCustomVec3(pair.Key.TargetId, pair.Key.Property, value);
			}
		}

		#endregion

		#region Events

		private void CollectEvents(
			float t0,
			float t1,
			IAnimationClipLibrary library,
			bool loop,
			float duration)
		{
			_crossings.Clear();

			MarkerTrack[] markerTracks = _timeline.Markers;

			if (markerTracks != null)
			{
				for (int trackIndex = 0; trackIndex < markerTracks.Length; trackIndex++)
				{
					MarkerTrack track = markerTracks[trackIndex];

					if (track == null || track.Markers == null)
					{
						continue;
					}

					for (int markerIndex = 0; markerIndex < track.Markers.Length; markerIndex++)
					{
						ClipEvent marker = track.Markers[markerIndex];

						if (marker == null)
						{
							continue;
						}

						EnumerateTimelineCrossings(
							marker.Time, duration, t0, t1, loop,
							(crossing, progress) =>
							{
								_crossings.Add((progress, crossing, _crossings.Count, marker));
							});
					}
				}
			}

			TimelineTrack[] tracks = _timeline.Tracks;

			if (tracks != null)
			{
				for (int trackIndex = 0; trackIndex < tracks.Length; trackIndex++)
				{
					TimelineTrack track = tracks[trackIndex];

					if (track == null || track.Muted)
					{
						continue;
					}

					TimelineClipRef[] clips = track.Clips;

					if (clips == null)
					{
						continue;
					}

					for (int clipIndex = 0; clipIndex < clips.Length; clipIndex++)
					{
						CollectClipEvents(
							clips[clipIndex], library, t0, t1, loop, duration);
					}
				}
			}

			_crossings.Sort(
				(a, b) => a.Crossing != b.Crossing
					? a.Crossing.CompareTo(b.Crossing)
					: a.Order.CompareTo(b.Order));

			for (int i = 0; i < _crossings.Count; i++)
			{
				_pending.Add(_crossings[i].Event);
			}
		}

		private void CollectClipEvents(
			TimelineClipRef clipRef,
			IAnimationClipLibrary library,
			float t0,
			float t1,
			bool loop,
			float duration)
		{
			if (clipRef == null || clipRef.Speed <= 0f)
			{
				return;
			}

			AnimationClipData clip = ResolveClip(clipRef, library);

			if (clip == null)
			{
				// Missing ClipId in the library: skip the ref.
				return;
			}

			ClipEvent[] events = clip.Events;

			if (events == null || events.Length == 0)
			{
				return;
			}

			float start = clipRef.Start;

			float length = clip.Duration / clipRef.Speed;

			// The ref's active interval in unwrapped timeline time, per
			// lap: [start + k·duration, start + k·duration + length).
			// A window is per-update: clip-local time runs from Offset at
			// the interval start and wraps with the clip, so an update
			// that advances past the interval end within one lap closes
			// the window at the end — clip-local events beyond it are
			// never reached.
			double k = loop
				? global::System.Math.Floor((t0 - (double)start) / duration)
				: 0.0;

			while (true)
			{
				double lapStart = start + k * duration;

				if (lapStart >= t1)
				{
					break;
				}

				double lapEnd = lapStart + length;

				if (lapEnd > t0)
				{
					// The clip-local window crossed on this lap, open at
					// the start and closed at the end (so a clip-local
					// event exactly at the start of a freshly activated
					// ref is not raised). The window is relative to the
					// lap start: local time restarts at Offset each lap.
					double lapT0 = global::System.Math.Max(lapStart, t0);

					double lapT1 = global::System.Math.Min(lapEnd, t1);

					float lt0 = clipRef.Offset
						+ ((float)(lapT0 - lapStart)) * clipRef.Speed;

					float lt1 = clipRef.Offset
						+ ((float)(lapT1 - lapStart)) * clipRef.Speed;

					bool clipLoops = clip.Wrap == ECurveWrap.Loop
						&& clip.Duration > NumericsHelpers.EPSILON;

					for (int eventIndex = 0; eventIndex < events.Length; eventIndex++)
					{
						ClipEvent clipEvent = events[eventIndex];

						if (clipEvent == null)
						{
							continue;
						}

						EnumerateTimelineCrossings(
							clipEvent.Time, clip.Duration, lt0, lt1, clipLoops,
							(crossing, progress) =>
							{
								float timelineCrossing = (float)lapStart
									+ (crossing - clipRef.Offset) / clipRef.Speed;

								float timelineProgress = (float)lapStart
									+ (progress - clipRef.Offset) / clipRef.Speed;

								_crossings.Add((
									timelineProgress,
									timelineCrossing,
									_crossings.Count,
									new ClipEvent(
										timelineCrossing,
										clipEvent.Id,
										clipEvent.FloatParam,
										clipEvent.StringParam)));
							});
					}
				}

				if (!loop)
				{
					break;
				}

				k++;
			}
		}

		/// <summary>
		/// Enumerates the occurrences of an event at local time
		/// <paramref name="eventTime"/> crossed while advancing from
		/// <paramref name="t0Exclusive"/> to
		/// <paramref name="t1Inclusive"/> within a domain of length
		/// <paramref name="domainDuration"/>. The window is open at t0 and
		/// closed at t1. With <paramref name="loop"/>, the domain repeats
		/// with period <paramref name="domainDuration"/> and the event
		/// fires once per crossed lap. Invokes
		/// <paramref name="onCrossing"/> with the crossing time and its
		/// progression (absolute, monotonic — for non-wrapping domains
		/// identical to the crossing time). A non-positive domain duration
		/// enumerates nothing.
		/// </summary>
		private static void EnumerateTimelineCrossings(
			float eventTime,
			float domainDuration,
			float t0Exclusive,
			float t1Inclusive,
			bool loop,
			Action<float, float> onCrossing)
		{
			if (domainDuration <= NumericsHelpers.EPSILON)
			{
				return;
			}

			if (!loop)
			{
				if (eventTime > t0Exclusive
					&& eventTime <= t1Inclusive)
				{
					onCrossing(eventTime, eventTime);
				}

				return;
			}

			// Normalize the event time into [0, domainDuration).
			float normalized = eventTime % domainDuration;

			if (normalized < 0f)
			{
				normalized += domainDuration;
			}

			// First occurrence of this event at or after t0 in
			// absolute playback time.
			double laps = global::System.Math.Floor(
				(t0Exclusive - (double)normalized) / domainDuration);

			double occurrence = normalized + laps * domainDuration;

			// The window is open at t0: occurrences at exactly t0
			// were already reported by the previous advance.
			if (occurrence <= t0Exclusive)
			{
				occurrence += domainDuration;
			}

			while (occurrence <= t1Inclusive)
			{
				onCrossing((float)occurrence, (float)occurrence);

				occurrence += domainDuration;
			}
		}

		#endregion
	}
}
