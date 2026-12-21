using System;
using System.Collections.Generic;
using System.Numerics;

using System.Text.Json;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Timelines;

using YamlDotNet.Serialization;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// Converts between the runtime animation data types
	/// (<see cref="AnimationClipData"/>, <see cref="TimelineData"/> and the
	/// curve/channel/mask types they contain) and the primitive-field DTOs
	/// of this namespace, and serializes those DTOs to/from the
	/// <see cref="EWireFormat"/> text formats.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The static <c>ToDto</c>/<c>FromDto</c> members are the round-trip
	/// helpers (Splines <c>SplineSerializer</c> precedent); the instance
	/// members implement <see cref="IAnimationSerializer"/> as a stateless
	/// facade over them and the wire serializers. The instance facade is
	/// registered as a singleton by the Animation module binder.
	/// </para>
	/// <para>
	/// Enum values cross the wire as ordinal, case-sensitive name strings
	/// (see <see cref="CurveDto.Kind"/> / <see cref="CurveDto.Wrap"/> and
	/// the channel/mask DTOs); unknown names fail deserialization with a
	/// <see cref="FormatException"/> (surfaced as a <c>false</c> return
	/// from the <c>TryDeserialize</c> members).
	/// </para>
	/// <para>
	/// Curve reconstruction re-derives the non-<see cref="ETangentMode.Free"/>
	/// tangents through the curves' own <c>AddKey</c> path, which is
	/// order-independent: resolved tangents are pure functions of key
	/// times, values and modes, and <see cref="ETangentMode.Free"/> keys
	/// keep their stored tangents verbatim. Quaternion key values are
	/// preserved sign-exactly (no hemisphere enforcement runs during
	/// deserialization — that stays an authoring/runtime concern).
	/// </para>
	/// </remarks>
	public sealed class AnimationSerializer : IAnimationSerializer
	{
		#region Wire tags

		private const string KIND_FLOAT = "Float";
		private const string KIND_VEC2 = "Vec2";
		private const string KIND_VEC3 = "Vec3";
		private const string KIND_VEC4 = "Vec4";
		private const string KIND_QUAT = "Quat";

		// Per-kind key strides in CurveDto.Data — see the CurveDto remarks.
		private const int STRIDE_FLOAT = 5;
		private const int STRIDE_VEC2 = 8;
		private const int STRIDE_VEC3 = 11;
		private const int STRIDE_VEC4 = 14;
		private const int STRIDE_QUAT = 6;

		#endregion

		#region Wire serializer configuration

		private static readonly JsonSerializerOptions _jsonOptions =
			new JsonSerializerOptions
			{
				// The DTOs expose public fields, not properties.
				IncludeFields = true,
				WriteIndented = false,
			};

		private static readonly ISerializer _yamlSerializer =
			new SerializerBuilder()
				// Round-trip float/double emission ("R" / "G17", invariant
				// culture) — YamlDotNet's default scalar emission drifts in
				// the 7th digit, breaking round-trip fidelity.
				.WithTypeConverter(new RoundTripFloatYamlTypeConverter())
				.Build();

		private static readonly IDeserializer _yamlDeserializer =
			new DeserializerBuilder()
				.WithTypeConverter(new RoundTripFloatYamlTypeConverter())
				.Build();

		#endregion

		#region IAnimationSerializer facade

		/// <inheritdoc/>
		public string Serialize(AnimationClipData clip, EWireFormat format)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			return SerializeToString(ToDto(clip), format);
		}

		/// <inheritdoc/>
		public bool TryDeserialize(
			string text,
			EWireFormat format,
			out AnimationClipData clip)
		{
			clip = null;

			ClipDto dto;

			if (!TryDeserializeFromString(text, format, out dto)
				|| dto == null)
			{
				return false;
			}

			try
			{
				clip = FromDto(dto);

				return true;
			}
			catch (Exception exception) when (IsWireFailure(exception))
			{
				clip = null;

				return false;
			}
		}

		/// <inheritdoc/>
		public string Serialize(TimelineData timeline, EWireFormat format)
		{
			if (timeline == null)
			{
				throw new ArgumentNullException(nameof(timeline));
			}

			return SerializeToString(ToDto(timeline), format);
		}

		/// <inheritdoc/>
		public bool TryDeserialize(
			string text,
			EWireFormat format,
			out TimelineData timeline)
		{
			timeline = null;

			TimelineDto dto;

			if (!TryDeserializeFromString(text, format, out dto)
				|| dto == null)
			{
				return false;
			}

			try
			{
				timeline = FromDto(dto);

				return true;
			}
			catch (Exception exception) when (IsWireFailure(exception))
			{
				timeline = null;

				return false;
			}
		}

		#endregion

		#region Clip

		/// <summary>
		/// Converts <paramref name="clip"/> to its primitive-field DTO.
		/// </summary>
		public static ClipDto ToDto(AnimationClipData clip)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			ChannelDto[] channels = null;

			if (clip.Channels != null)
			{
				channels = new ChannelDto[clip.Channels.Length];

				for (int i = 0; i < clip.Channels.Length; i++)
				{
					channels[i] = ToDto(clip.Channels[i]);
				}
			}

			ClipEventDto[] events = null;

			if (clip.Events != null)
			{
				events = new ClipEventDto[clip.Events.Length];

				for (int i = 0; i < clip.Events.Length; i++)
				{
					events[i] = ToDto(clip.Events[i]);
				}
			}

			return new ClipDto
			{
				Name = clip.Name,
				FrameRate = clip.FrameRate,
				Duration = clip.Duration,
				Wrap = WrapToString(clip.Wrap),
				Channels = channels,
				Events = events,
				IsAdditive = clip.IsAdditive,
				AdditiveReferenceTime = clip.AdditiveReferenceTime,
			};
		}

		/// <summary>
		/// Reconstructs an <see cref="AnimationClipData"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static AnimationClipData FromDto(ClipDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			AnimationChannel[] channels = new AnimationChannel[0];

			if (dto.Channels != null)
			{
				channels = new AnimationChannel[dto.Channels.Length];

				for (int i = 0; i < dto.Channels.Length; i++)
				{
					channels[i] = FromDto(dto.Channels[i]);
				}
			}

			ClipEvent[] events = new ClipEvent[0];

			if (dto.Events != null)
			{
				events = new ClipEvent[dto.Events.Length];

				for (int i = 0; i < dto.Events.Length; i++)
				{
					events[i] = FromDto(dto.Events[i]);
				}
			}

			return new AnimationClipData
			{
				Name = dto.Name,
				FrameRate = dto.FrameRate,
				Duration = dto.Duration,
				Wrap = ParseWrap(dto.Wrap),
				Channels = channels,
				Events = events,
				IsAdditive = dto.IsAdditive,
				AdditiveReferenceTime = dto.AdditiveReferenceTime,
			};
		}

		/// <summary>
		/// Converts <paramref name="clipEvent"/> to its DTO.
		/// </summary>
		public static ClipEventDto ToDto(ClipEvent clipEvent)
		{
			if (clipEvent == null)
			{
				throw new ArgumentNullException(nameof(clipEvent));
			}

			return new ClipEventDto
			{
				Time = clipEvent.Time,
				Id = clipEvent.Id,
				FloatParam = clipEvent.FloatParam,
				StringParam = clipEvent.StringParam,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="ClipEvent"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static ClipEvent FromDto(ClipEventDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new ClipEvent
			{
				Time = dto.Time,
				Id = dto.Id,
				FloatParam = dto.FloatParam,
				StringParam = dto.StringParam,
			};
		}

		#endregion

		#region Timeline

		/// <summary>
		/// Converts <paramref name="timeline"/> to its primitive-field DTO.
		/// </summary>
		public static TimelineDto ToDto(TimelineData timeline)
		{
			if (timeline == null)
			{
				throw new ArgumentNullException(nameof(timeline));
			}

			TimelineTrackDto[] tracks = null;

			if (timeline.Tracks != null)
			{
				tracks = new TimelineTrackDto[timeline.Tracks.Length];

				for (int i = 0; i < timeline.Tracks.Length; i++)
				{
					tracks[i] = ToDto(timeline.Tracks[i]);
				}
			}

			MarkerTrackDto[] markers = null;

			if (timeline.Markers != null)
			{
				markers = new MarkerTrackDto[timeline.Markers.Length];

				for (int i = 0; i < timeline.Markers.Length; i++)
				{
					markers[i] = ToDto(timeline.Markers[i]);
				}
			}

			return new TimelineDto
			{
				Name = timeline.Name,
				Duration = timeline.Duration,
				Tracks = tracks,
				Markers = markers,
				Wrap = WrapToString(timeline.Wrap),
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="TimelineData"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static TimelineData FromDto(TimelineDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			TimelineTrack[] tracks = new TimelineTrack[0];

			if (dto.Tracks != null)
			{
				tracks = new TimelineTrack[dto.Tracks.Length];

				for (int i = 0; i < dto.Tracks.Length; i++)
				{
					tracks[i] = FromDto(dto.Tracks[i]);
				}
			}

			MarkerTrack[] markers = new MarkerTrack[0];

			if (dto.Markers != null)
			{
				markers = new MarkerTrack[dto.Markers.Length];

				for (int i = 0; i < dto.Markers.Length; i++)
				{
					markers[i] = FromDto(dto.Markers[i]);
				}
			}

			return new TimelineData
			{
				Name = dto.Name,
				Duration = dto.Duration,
				Tracks = tracks,
				Markers = markers,
				Wrap = ParseWrap(dto.Wrap),
			};
		}

		/// <summary>
		/// Converts <paramref name="track"/> to its DTO.
		/// </summary>
		public static TimelineTrackDto ToDto(TimelineTrack track)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			TimelineClipRefDto[] clips = null;

			if (track.Clips != null)
			{
				clips = new TimelineClipRefDto[track.Clips.Length];

				for (int i = 0; i < track.Clips.Length; i++)
				{
					clips[i] = ToDto(track.Clips[i]);
				}
			}

			return new TimelineTrackDto
			{
				Name = track.Name,
				Clips = clips,
				Muted = track.Muted,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="TimelineTrack"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static TimelineTrack FromDto(TimelineTrackDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			TimelineClipRef[] clips = new TimelineClipRef[0];

			if (dto.Clips != null)
			{
				clips = new TimelineClipRef[dto.Clips.Length];

				for (int i = 0; i < dto.Clips.Length; i++)
				{
					clips[i] = FromDto(dto.Clips[i]);
				}
			}

			return new TimelineTrack
			{
				Name = dto.Name,
				Clips = clips,
				Muted = dto.Muted,
			};
		}

		/// <summary>
		/// Converts <paramref name="clipRef"/> to its DTO.
		/// </summary>
		public static TimelineClipRefDto ToDto(TimelineClipRef clipRef)
		{
			if (clipRef == null)
			{
				throw new ArgumentNullException(nameof(clipRef));
			}

			return new TimelineClipRefDto
			{
				ClipId = clipRef.ClipId,
				Embedded = clipRef.Embedded != null
					? ToDto(clipRef.Embedded)
					: null,
				Start = clipRef.Start,
				Offset = clipRef.Offset,
				Speed = clipRef.Speed,
				Weight = clipRef.Weight,
				Additive = clipRef.Additive,
				Mask = clipRef.Mask != null
					? ToDto(clipRef.Mask)
					: null,
				EaseIn = clipRef.EaseIn,
				EaseOut = clipRef.EaseOut,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="TimelineClipRef"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static TimelineClipRef FromDto(TimelineClipRefDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new TimelineClipRef
			{
				ClipId = dto.ClipId,
				Embedded = dto.Embedded != null
					? FromDto(dto.Embedded)
					: null,
				Start = dto.Start,
				Offset = dto.Offset,
				Speed = dto.Speed,
				Weight = dto.Weight,
				Additive = dto.Additive,
				Mask = dto.Mask != null
					? FromDto(dto.Mask)
					: null,
				EaseIn = dto.EaseIn,
				EaseOut = dto.EaseOut,
			};
		}

		/// <summary>
		/// Converts <paramref name="track"/> to its DTO.
		/// </summary>
		public static MarkerTrackDto ToDto(MarkerTrack track)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			ClipEventDto[] markers = null;

			if (track.Markers != null)
			{
				markers = new ClipEventDto[track.Markers.Length];

				for (int i = 0; i < track.Markers.Length; i++)
				{
					markers[i] = ToDto(track.Markers[i]);
				}
			}

			return new MarkerTrackDto
			{
				Name = track.Name,
				Markers = markers,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="MarkerTrack"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static MarkerTrack FromDto(MarkerTrackDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			ClipEvent[] markers = new ClipEvent[0];

			if (dto.Markers != null)
			{
				markers = new ClipEvent[dto.Markers.Length];

				for (int i = 0; i < dto.Markers.Length; i++)
				{
					markers[i] = FromDto(dto.Markers[i]);
				}
			}

			return new MarkerTrack
			{
				Name = dto.Name,
				Markers = markers,
			};
		}

		#endregion

		#region Channel / mask

		/// <summary>
		/// Converts <paramref name="channel"/> to its DTO (binding address
		/// plus the populated curve slots).
		/// </summary>
		public static ChannelDto ToDto(AnimationChannel channel)
		{
			if (channel == null)
			{
				throw new ArgumentNullException(nameof(channel));
			}

			return new ChannelDto
			{
				TargetId = channel.Binding.TargetId,
				Property = PropertyToString(channel.Binding.Property),
				CustomProperty = channel.Binding.CustomProperty,
				Enabled = channel.Enabled,
				Vec3 = channel.Vec3 != null
					? ToDto(channel.Vec3)
					: null,
				Quat = channel.Quat != null
					? ToDto(channel.Quat)
					: null,
				Float = channel.Float != null
					? ToDto(channel.Float)
					: null,
			};
		}

		/// <summary>
		/// Reconstructs an <see cref="AnimationChannel"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static AnimationChannel FromDto(ChannelDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new AnimationChannel
			{
				Binding = new ChannelBinding(
					dto.TargetId,
					ParseProperty(dto.Property),
					dto.CustomProperty),
				Enabled = dto.Enabled,
				Vec3 = dto.Vec3 != null
					? Vec3FromDto(dto.Vec3)
					: null,
				Quat = dto.Quat != null
					? QuatFromDto(dto.Quat)
					: null,
				Float = dto.Float != null
					? FloatFromDto(dto.Float)
					: null,
			};
		}

		/// <summary>
		/// Converts <paramref name="mask"/> to its DTO. A <c>null</c>
		/// filter stays <c>null</c> (match-everything semantics).
		/// </summary>
		public static ChannelMaskDto ToDto(ChannelMask mask)
		{
			if (mask == null)
			{
				throw new ArgumentNullException(nameof(mask));
			}

			return new ChannelMaskDto
			{
				TargetIds = mask.TargetIds != null
					? ToArray(mask.TargetIds)
					: null,
				Properties = mask.Properties != null
					? PropertiesToStrings(mask.Properties)
					: null,
				CustomPropertyContains = mask.CustomPropertyContains,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="ChannelMask"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static ChannelMask FromDto(ChannelMaskDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			HashSet<string> targetIds = null;

			if (dto.TargetIds != null)
			{
				targetIds = new HashSet<string>(StringComparer.Ordinal);

				foreach (string targetId in dto.TargetIds)
				{
					targetIds.Add(targetId);
				}
			}

			HashSet<EChannelProperty> properties = null;

			if (dto.Properties != null)
			{
				properties = new HashSet<EChannelProperty>();

				foreach (string property in dto.Properties)
				{
					properties.Add(ParseProperty(property));
				}
			}

			return new ChannelMask(
				targetIds,
				properties,
				dto.CustomPropertyContains);
		}

		#endregion

		#region Curves

		/// <summary>
		/// Converts a scalar curve to its flat-packed DTO (stride 5:
		/// <c>[time, value, inTangent, outTangent, mode]</c> per key).
		/// </summary>
		public static CurveDto ToDto(FloatCurveT curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float[] data = new float[curve.KeyCount * STRIDE_FLOAT];

			for (int i = 0; i < curve.KeyCount; i++)
			{
				FloatKey key = curve.GetKey(i);

				int at = i * STRIDE_FLOAT;

				data[at] = key.Time;
				data[at + 1] = key.Value;
				data[at + 2] = key.InTangent;
				data[at + 3] = key.OutTangent;
				data[at + 4] = (float)(int)key.Mode;
			}

			return new CurveDto
			{
				Kind = KIND_FLOAT,
				Wrap = WrapToString(curve.Wrap),
				Data = data,
			};
		}

		/// <summary>
		/// Converts a <see cref="Vector2"/> curve to its flat-packed DTO
		/// (stride 8: <c>[time, vX, vY, inX, inY, outX, outY, mode]</c>
		/// per key).
		/// </summary>
		public static CurveDto ToDto(Vec2Curve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float[] data = new float[curve.KeyCount * STRIDE_VEC2];

			for (int i = 0; i < curve.KeyCount; i++)
			{
				Vec2Key key = curve.GetKey(i);

				int at = i * STRIDE_VEC2;

				data[at] = key.Time;
				data[at + 1] = key.Value.X;
				data[at + 2] = key.Value.Y;
				data[at + 3] = key.InTangent.X;
				data[at + 4] = key.InTangent.Y;
				data[at + 5] = key.OutTangent.X;
				data[at + 6] = key.OutTangent.Y;
				data[at + 7] = (float)(int)key.Mode;
			}

			return new CurveDto
			{
				Kind = KIND_VEC2,
				Wrap = WrapToString(curve.Wrap),
				Data = data,
			};
		}

		/// <summary>
		/// Converts a <see cref="Vector3"/> curve to its flat-packed DTO
		/// (stride 11: <c>[time, vX, vY, vZ, inX, inY, inZ, outX, outY,
		/// outZ, mode]</c> per key).
		/// </summary>
		public static CurveDto ToDto(Vec3Curve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float[] data = new float[curve.KeyCount * STRIDE_VEC3];

			for (int i = 0; i < curve.KeyCount; i++)
			{
				Vec3Key key = curve.GetKey(i);

				int at = i * STRIDE_VEC3;

				data[at] = key.Time;
				data[at + 1] = key.Value.X;
				data[at + 2] = key.Value.Y;
				data[at + 3] = key.Value.Z;
				data[at + 4] = key.InTangent.X;
				data[at + 5] = key.InTangent.Y;
				data[at + 6] = key.InTangent.Z;
				data[at + 7] = key.OutTangent.X;
				data[at + 8] = key.OutTangent.Y;
				data[at + 9] = key.OutTangent.Z;
				data[at + 10] = (float)(int)key.Mode;
			}

			return new CurveDto
			{
				Kind = KIND_VEC3,
				Wrap = WrapToString(curve.Wrap),
				Data = data,
			};
		}

		/// <summary>
		/// Converts a <see cref="Vector4"/> curve to its flat-packed DTO
		/// (stride 14: <c>[time, vX, vY, vZ, vW, inX, inY, inZ, inW, outX,
		/// outY, outZ, outW, mode]</c> per key).
		/// </summary>
		public static CurveDto ToDto(Vec4Curve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float[] data = new float[curve.KeyCount * STRIDE_VEC4];

			for (int i = 0; i < curve.KeyCount; i++)
			{
				Vec4Key key = curve.GetKey(i);

				int at = i * STRIDE_VEC4;

				data[at] = key.Time;
				data[at + 1] = key.Value.X;
				data[at + 2] = key.Value.Y;
				data[at + 3] = key.Value.Z;
				data[at + 4] = key.Value.W;
				data[at + 5] = key.InTangent.X;
				data[at + 6] = key.InTangent.Y;
				data[at + 7] = key.InTangent.Z;
				data[at + 8] = key.InTangent.W;
				data[at + 9] = key.OutTangent.X;
				data[at + 10] = key.OutTangent.Y;
				data[at + 11] = key.OutTangent.Z;
				data[at + 12] = key.OutTangent.W;
				data[at + 13] = (float)(int)key.Mode;
			}

			return new CurveDto
			{
				Kind = KIND_VEC4,
				Wrap = WrapToString(curve.Wrap),
				Data = data,
			};
		}

		/// <summary>
		/// Converts a rotation curve to its flat-packed DTO (stride 6:
		/// <c>[time, x, y, z, w, mode]</c> per key; quaternion values are
		/// packed exactly as authored, sign included).
		/// </summary>
		public static CurveDto ToDto(QuatCurve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			float[] data = new float[curve.KeyCount * STRIDE_QUAT];

			for (int i = 0; i < curve.KeyCount; i++)
			{
				QuatKey key = curve.GetKey(i);

				int at = i * STRIDE_QUAT;

				data[at] = key.Time;
				data[at + 1] = key.Value.X;
				data[at + 2] = key.Value.Y;
				data[at + 3] = key.Value.Z;
				data[at + 4] = key.Value.W;
				data[at + 5] = (float)(int)key.Mode;
			}

			return new CurveDto
			{
				Kind = KIND_QUAT,
				Wrap = WrapToString(curve.Wrap),
				Data = data,
			};
		}

		/// <summary>
		/// Reconstructs a scalar curve from <paramref name="dto"/>, which
		/// must be tagged <see cref="KIND_FLOAT"/>.
		/// </summary>
		public static FloatCurveT FloatFromDto(CurveDto dto)
		{
			Validate(dto, KIND_FLOAT, STRIDE_FLOAT);

			var curve = new FloatCurveT
			{
				Wrap = ParseWrap(dto.Wrap),
			};

			int keyCount = dto.Data.Length / STRIDE_FLOAT;

			for (int i = 0; i < keyCount; i++)
			{
				int at = i * STRIDE_FLOAT;

				curve.AddKey(new FloatKey(
					dto.Data[at],
					dto.Data[at + 1],
					dto.Data[at + 2],
					dto.Data[at + 3],
					ModeFromFloat(dto.Data[at + 4])));
			}

			return curve;
		}

		/// <summary>
		/// Reconstructs a <see cref="Vector2"/> curve from
		/// <paramref name="dto"/>, which must be tagged
		/// <see cref="KIND_VEC2"/>.
		/// </summary>
		public static Vec2Curve Vec2FromDto(CurveDto dto)
		{
			Validate(dto, KIND_VEC2, STRIDE_VEC2);

			var curve = new Vec2Curve
			{
				Wrap = ParseWrap(dto.Wrap),
			};

			int keyCount = dto.Data.Length / STRIDE_VEC2;

			for (int i = 0; i < keyCount; i++)
			{
				int at = i * STRIDE_VEC2;

				curve.AddKey(new Vec2Key(
					dto.Data[at],
					new Vector2(dto.Data[at + 1], dto.Data[at + 2]),
					new Vector2(dto.Data[at + 3], dto.Data[at + 4]),
					new Vector2(dto.Data[at + 5], dto.Data[at + 6]),
					ModeFromFloat(dto.Data[at + 7])));
			}

			return curve;
		}

		/// <summary>
		/// Reconstructs a <see cref="Vector3"/> curve from
		/// <paramref name="dto"/>, which must be tagged
		/// <see cref="KIND_VEC3"/>.
		/// </summary>
		public static Vec3Curve Vec3FromDto(CurveDto dto)
		{
			Validate(dto, KIND_VEC3, STRIDE_VEC3);

			var curve = new Vec3Curve
			{
				Wrap = ParseWrap(dto.Wrap),
			};

			int keyCount = dto.Data.Length / STRIDE_VEC3;

			for (int i = 0; i < keyCount; i++)
			{
				int at = i * STRIDE_VEC3;

				curve.AddKey(new Vec3Key(
					dto.Data[at],
					new Vector3(
						dto.Data[at + 1],
						dto.Data[at + 2],
						dto.Data[at + 3]),
					new Vector3(
						dto.Data[at + 4],
						dto.Data[at + 5],
						dto.Data[at + 6]),
					new Vector3(
						dto.Data[at + 7],
						dto.Data[at + 8],
						dto.Data[at + 9]),
					ModeFromFloat(dto.Data[at + 10])));
			}

			return curve;
		}

		/// <summary>
		/// Reconstructs a <see cref="Vector4"/> curve from
		/// <paramref name="dto"/>, which must be tagged
		/// <see cref="KIND_VEC4"/>.
		/// </summary>
		public static Vec4Curve Vec4FromDto(CurveDto dto)
		{
			Validate(dto, KIND_VEC4, STRIDE_VEC4);

			var curve = new Vec4Curve
			{
				Wrap = ParseWrap(dto.Wrap),
			};

			int keyCount = dto.Data.Length / STRIDE_VEC4;

			for (int i = 0; i < keyCount; i++)
			{
				int at = i * STRIDE_VEC4;

				curve.AddKey(new Vec4Key(
					dto.Data[at],
					new Vector4(
						dto.Data[at + 1],
						dto.Data[at + 2],
						dto.Data[at + 3],
						dto.Data[at + 4]),
					new Vector4(
						dto.Data[at + 5],
						dto.Data[at + 6],
						dto.Data[at + 7],
						dto.Data[at + 8]),
					new Vector4(
						dto.Data[at + 9],
						dto.Data[at + 10],
						dto.Data[at + 11],
						dto.Data[at + 12]),
					ModeFromFloat(dto.Data[at + 13])));
			}

			return curve;
		}

		/// <summary>
		/// Reconstructs a rotation curve from <paramref name="dto"/>,
		/// which must be tagged <see cref="KIND_QUAT"/>. Quaternion values
		/// are restored exactly as packed (no sign re-enforcement).
		/// </summary>
		public static QuatCurve QuatFromDto(CurveDto dto)
		{
			Validate(dto, KIND_QUAT, STRIDE_QUAT);

			var curve = new QuatCurve
			{
				Wrap = ParseWrap(dto.Wrap),
			};

			int keyCount = dto.Data.Length / STRIDE_QUAT;

			for (int i = 0; i < keyCount; i++)
			{
				int at = i * STRIDE_QUAT;

				curve.AddKey(new QuatKey(
					dto.Data[at],
					new Quaternion(
						dto.Data[at + 1],
						dto.Data[at + 2],
						dto.Data[at + 3],
						dto.Data[at + 4]),
					ModeFromFloat(dto.Data[at + 5])));
			}

			return curve;
		}

		private static void Validate(
			CurveDto dto,
			string expectedKind,
			int stride)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			if (!string.Equals(dto.Kind, expectedKind, StringComparison.Ordinal))
			{
				throw new FormatException(
					$"Curve kind '{dto.Kind ?? "<null>"}' does not match the expected '{expectedKind}'.");
			}

			if (dto.Data == null)
			{
				throw new FormatException("Curve data is null.");
			}

			if (dto.Data.Length % stride != 0)
			{
				throw new FormatException(
					$"Curve data length {dto.Data.Length} is not a multiple of the '{expectedKind}' stride {stride}.");
			}
		}

		#endregion

		#region Wire format plumbing

		private static string SerializeToString<TDto>(TDto dto, EWireFormat format)
		{
			switch (format)
			{
				case EWireFormat.Json:
					return JsonSerializer.Serialize(dto, _jsonOptions);

				case EWireFormat.Yaml:
					return _yamlSerializer.Serialize(dto);

				default:
					throw new ArgumentOutOfRangeException(
						nameof(format),
						format,
						"Unknown wire format.");
			}
		}

		private static bool TryDeserializeFromString<TDto>(
			string text,
			EWireFormat format,
			out TDto dto)
		{
			dto = default;

			if (text == null)
			{
				return false;
			}

			try
			{
				switch (format)
				{
					case EWireFormat.Json:
						dto = JsonSerializer.Deserialize<TDto>(text, _jsonOptions);

						return true;

					case EWireFormat.Yaml:
						dto = _yamlDeserializer.Deserialize<TDto>(text);

						return true;

					default:
						return false;
				}
			}
			catch (Exception exception) when (IsWireFailure(exception))
			{
				dto = default;

				return false;
			}
		}

		/// <summary>
		/// Exception filter for malformed wire payloads: parse errors from
		/// either serializer plus the structural validation errors raised
		/// by the DTO → runtime conversion (unknown enum tags, bad curve
		/// strides, null arrays, …).
		/// </summary>
		private static bool IsWireFailure(Exception exception)
		{
			return exception is JsonException
				|| exception is YamlDotNet.Core.YamlException
				|| exception is FormatException
				|| exception is InvalidCastException
				|| exception is InvalidOperationException
				|| exception is NullReferenceException
				|| exception is ArgumentNullException
				|| exception is ArgumentException;
		}

		#endregion

		#region Enum tags

		private static string WrapToString(ECurveWrap wrap)
		{
			switch (wrap)
			{
				case ECurveWrap.Clamp: return "Clamp";
				case ECurveWrap.Loop: return "Loop";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(wrap),
						wrap,
						"Unknown curve wrap mode.");
			}
		}

		private static ECurveWrap ParseWrap(string wrap)
		{
			switch (wrap)
			{
				case "Clamp": return ECurveWrap.Clamp;
				case "Loop": return ECurveWrap.Loop;

				default:
					throw new FormatException(
						$"Unknown curve wrap mode '{wrap ?? "<null>"}'.");
			}
		}

		private static string PropertyToString(EChannelProperty property)
		{
			switch (property)
			{
				case EChannelProperty.LocalPosition: return "LocalPosition";
				case EChannelProperty.LocalRotation: return "LocalRotation";
				case EChannelProperty.LocalScale: return "LocalScale";
				case EChannelProperty.Custom: return "Custom";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(property),
						property,
						"Unknown channel property kind.");
			}
		}

		private static EChannelProperty ParseProperty(string property)
		{
			switch (property)
			{
				case "LocalPosition": return EChannelProperty.LocalPosition;
				case "LocalRotation": return EChannelProperty.LocalRotation;
				case "LocalScale": return EChannelProperty.LocalScale;
				case "Custom": return EChannelProperty.Custom;

				default:
					throw new FormatException(
						$"Unknown channel property kind '{property ?? "<null>"}'.");
			}
		}

		private static ETangentMode ModeFromFloat(float mode)
		{
			return (ETangentMode)(int)mode;
		}

		#endregion

		#region Collection helpers

		private static string[] ToArray(HashSet<string> set)
		{
			var result = new List<string>(set.Count);

			foreach (string entry in set)
			{
				result.Add(entry);
			}

			return result.ToArray();
		}

		private static string[] PropertiesToStrings(
			HashSet<EChannelProperty> set)
		{
			var result = new List<string>(set.Count);

			foreach (EChannelProperty property in set)
			{
				result.Add(PropertyToString(property));
			}

			return result.ToArray();
		}

		#endregion
	}
}
