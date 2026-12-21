using System.Numerics;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// A skeletal animation clip with per-node keyframe channels and explicit
	/// keyframe times. Depends on the targeted skeleton by name (null when none).
	/// </summary>
	public interface IAnimationDto : IDto
	{
		/// <summary>Name of the skeleton node this clip animates (null when unbound).</summary>
		string SkeletonName { get; }

		/// <summary>Clip duration in ticks (see <see cref="TicksPerSecond"/>).</summary>
		double Duration { get; }

		/// <summary>Tick rate (ticks per second).</summary>
		double TicksPerSecond { get; }

		/// <summary>Per-node keyframe channels.</summary>
		AnimationChannelDto[] Channels { get; }
	}

	/// <summary>
	/// Keyframe channels for one node: position, rotation and scale keys with
	/// explicit times.
	/// </summary>
	public readonly struct AnimationChannelDto
	{
		/// <summary>Name of the node these channels animate.</summary>
		public readonly string NodeName;

		/// <summary>Position key times (ticks).</summary>
		public readonly double[] PositionKeyTimes;

		/// <summary>Position keys, parallel to <see cref="PositionKeyTimes"/>.</summary>
		public readonly Vector3[] PositionKeys;

		/// <summary>Rotation key times (ticks).</summary>
		public readonly double[] RotationKeyTimes;

		/// <summary>Rotation keys (quaternions), parallel to <see cref="RotationKeyTimes"/>.</summary>
		public readonly Quaternion[] RotationKeys;

		/// <summary>Scale key times (ticks).</summary>
		public readonly double[] ScaleKeyTimes;

		/// <summary>Scale keys, parallel to <see cref="ScaleKeyTimes"/>.</summary>
		public readonly Vector3[] ScaleKeys;

		/// <summary>Creates the channel; the arrays are not cloned (struct record).</summary>
		public AnimationChannelDto(
			string nodeName,
			double[] positionKeyTimes,
			Vector3[] positionKeys,
			double[] rotationKeyTimes,
			Quaternion[] rotationKeys,
			double[] scaleKeyTimes,
			Vector3[] scaleKeys)
		{
			NodeName = nodeName;
			PositionKeyTimes = positionKeyTimes;
			PositionKeys = positionKeys;
			RotationKeyTimes = rotationKeyTimes;
			RotationKeys = rotationKeys;
			ScaleKeyTimes = scaleKeyTimes;
			ScaleKeys = scaleKeys;
		}
	}

	/// <summary>
	/// Immutable animation DTO. Serialized schema v1.
	/// </summary>
	public sealed class AnimationDto : IAnimationDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Creates the DTO; the channel array is cloned.</summary>
		public AnimationDto(
			string name,
			string skeletonName,
			double duration,
			double ticksPerSecond,
			AnimationChannelDto[] channels)
			: this(CurrentSchemaVersion, name, skeletonName, duration, ticksPerSecond, channels)
		{
		}

		internal AnimationDto(
			int schemaVersion,
			string name,
			string skeletonName,
			double duration,
			double ticksPerSecond,
			AnimationChannelDto[] channels)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			SkeletonName = skeletonName;
			Duration = duration;
			TicksPerSecond = ticksPerSecond;
			Channels = channels != null
				? (AnimationChannelDto[])channels.Clone()
				: new AnimationChannelDto[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Animation; }
		}

		/// <inheritdoc/>
		public string SkeletonName { get; }

		/// <inheritdoc/>
		public double Duration { get; }

		/// <inheritdoc/>
		public double TicksPerSecond { get; }

		/// <inheritdoc/>
		public AnimationChannelDto[] Channels { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get
			{
				if (string.IsNullOrEmpty(SkeletonName))
					return EmptyDependencies;

				return new[] { SkeletonName };
			}
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
