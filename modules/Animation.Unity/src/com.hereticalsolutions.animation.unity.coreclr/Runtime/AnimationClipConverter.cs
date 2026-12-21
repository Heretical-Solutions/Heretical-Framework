using System;
using System.Collections.Generic;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using UnityEngine;

namespace HereticalSolutions.Animation.Unity
{
	/// <summary>
	/// Runtime-safe conversion between <see cref="AnimationClipData"/> and
	/// Unity <see cref="AnimationClip"/> via <see cref="AnimationClip.SetCurve"/>.
	/// </summary>
	/// <remarks>
	/// <b>Addressing:</b> <see cref="ChannelBinding.TargetId"/> is
	/// interpreted as the transform path relative to the binding root
	/// ("" or <c>null</c> addresses the root itself). Rotation channels
	/// are exported as quaternion component bindings
	/// (<c>m_LocalRotation.x/y/z/w</c>).
	///
	/// <b>Custom channels</b> (<see cref="EChannelProperty.Custom"/>) are
	/// skipped: their host-side binding type is not known to this
	/// converter. <see cref="TryToUnity"/> reports the list of skipped
	/// bindings.
	///
	/// <b>Clip → data extraction:</b> harvesting bindings from an existing
	/// <see cref="AnimationClip"/> requires the editor-only
	/// <c>AnimationUtility.GetCurveBindings</c>; it therefore lives in the
	/// editor layer (<c>AnimationClipAssetWriter</c> /
	/// <c>HumanoidClipImporter</c>). At runtime, convert data forward from
	/// explicitly supplied curve arrays via
	/// <see cref="AnimationCurveInterop.Vec3FromUnity"/> /
	/// <see cref="AnimationCurveInterop.QuatFromUnity"/>.
	///
	/// <b>Wrap:</b> <see cref="AnimationClipData.Wrap"/> maps to
	/// <see cref="AnimationClip.wrapMode"/> (the legacy convenience
	/// property); the authoritative loop-flag propagation
	/// (<see cref="AnimationClipSettings.loopTime"/>) is performed by the
	/// editor asset writer.
	/// </remarks>
	public static class AnimationClipConverter
	{
		/// <summary>Serialized property root for local position bindings.</summary>
		public const string LOCAL_POSITION_PROPERTY = "m_LocalPosition.";

		/// <summary>Serialized property root for local rotation (quaternion) bindings.</summary>
		public const string LOCAL_ROTATION_PROPERTY = "m_LocalRotation.";

		/// <summary>Serialized property root for local scale bindings.</summary>
		public const string LOCAL_SCALE_PROPERTY = "m_LocalScale.";

		/// <summary>
		/// Converts an <see cref="AnimationClipData"/> to a Unity
		/// <see cref="AnimationClip"/>. Custom channels are skipped
		/// silently — use <see cref="TryToUnity"/> when skipped bindings
		/// must be reported.
		/// </summary>
		public static AnimationClip ToUnity(AnimationClipData data)
		{
			return TryToUnity(data, out _);
		}

		/// <summary>
		/// Converts an <see cref="AnimationClipData"/> to a Unity
		/// <see cref="AnimationClip"/>, reporting the bindings of the
		/// channels that were skipped (custom or malformed channels).
		/// </summary>
		public static AnimationClip TryToUnity(
			AnimationClipData data,
			out List<ChannelBinding> skippedChannels)
		{
			if (data == null)
			{
				throw new ArgumentNullException(nameof(data));
			}

			skippedChannels = new List<ChannelBinding>();

			var clip = new AnimationClip
			{
				name = data.Name,
				frameRate = data.FrameRate,
				wrapMode = data.Wrap == ECurveWrap.Loop
					? WrapMode.Loop
					: WrapMode.Default
			};

			foreach (AnimationChannel channel in data.Channels)
			{
				if (channel == null
					|| !channel.Enabled)
				{
					continue;
				}

				string path = channel.Binding.TargetId ?? string.Empty;

				switch (channel.Binding.Property)
				{
					case EChannelProperty.LocalPosition:

						if (channel.Vec3 == null)
						{
							skippedChannels.Add(channel.Binding);

							break;
						}

						SetVec3Curves(clip, path, LOCAL_POSITION_PROPERTY, channel.Vec3);

						break;

					case EChannelProperty.LocalScale:

						if (channel.Vec3 == null)
						{
							skippedChannels.Add(channel.Binding);

							break;
						}

						SetVec3Curves(clip, path, LOCAL_SCALE_PROPERTY, channel.Vec3);

						break;

					case EChannelProperty.LocalRotation:

						if (channel.Quat == null)
						{
							skippedChannels.Add(channel.Binding);

							break;
						}

						SetQuatCurves(clip, path, channel.Quat);

						break;

					default: // Custom — host-specific, not convertible here.

						skippedChannels.Add(channel.Binding);

						break;
				}
			}

			return clip;
		}

		private static void SetVec3Curves(
			AnimationClip clip,
			string path,
			string propertyRoot,
			Vec3Curve curve)
		{
			AnimationCurve[] components = AnimationCurveInterop.ToUnity(curve);

			clip.SetCurve(path, typeof(Transform), propertyRoot + "x", components[0]);
			clip.SetCurve(path, typeof(Transform), propertyRoot + "y", components[1]);
			clip.SetCurve(path, typeof(Transform), propertyRoot + "z", components[2]);
		}

		private static void SetQuatCurves(
			AnimationClip clip,
			string path,
			QuatCurve curve)
		{
			AnimationCurve[] components = AnimationCurveInterop.ToUnity(curve);

			clip.SetCurve(path, typeof(Transform), LOCAL_ROTATION_PROPERTY + "x", components[0]);
			clip.SetCurve(path, typeof(Transform), LOCAL_ROTATION_PROPERTY + "y", components[1]);
			clip.SetCurve(path, typeof(Transform), LOCAL_ROTATION_PROPERTY + "z", components[2]);
			clip.SetCurve(path, typeof(Transform), LOCAL_ROTATION_PROPERTY + "w", components[3]);
		}
	}
}
