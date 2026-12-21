using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Locators
{
	/// <summary>
	/// <see cref="ILocatorResolver"/> over engine-free pose data:
	/// bone-attached locators evaluate as <c>boneWorld * offset</c>, static
	/// locators interpret their offset as world TRS, and dynamic locators
	/// are supplied by the host per frame.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Evaluation order for any locator id:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description><see cref="DynamicLocatorTrackProvider"/> — when set
	/// and returning non-null for the id, that value wins (this is how the
	/// pass pipeline injects per-frame overrides, e.g. the grip alignment
	/// pass's adjusted weapon transforms via
	/// <c>PassContext.DynamicOverrides</c>, and how hosts supply live
	/// scene-object transforms).</description>
	/// </item>
	/// <item>
	/// <description>Dynamic definitions with no provider data are NOT
	/// resolvable by this class — <see cref="Evaluate"/> throws a
	/// descriptive <see cref="InvalidOperationException"/> (wire
	/// <see cref="DynamicLocatorTrackProvider"/>).</description>
	/// </item>
	/// <item>
	/// <description>Static definitions (<see cref="LocatorDefinition.BoneId"/>
	/// <c>null</c>) evaluate to their offset as world TRS.</description>
	/// </item>
	/// <item>
	/// <description>Bone-attached definitions evaluate against the pose:
	/// <c>worldPos = bonePos + boneRot * LocalOffset</c>,
	/// <c>worldRot = boneRot * LocalRotationOffset</c> (bone scale is not
	/// applied — locator offsets are rigid).</description>
	/// </item>
	/// </list>
	/// <para>
	/// <see cref="EvaluateFromWorlds"/> evaluates bone-attached locators
	/// against caller-supplied world arrays instead of a
	/// <see cref="PoseState"/> — the pass-pipeline contract requires
	/// downstream passes to read the context's target scratch arrays rather
	/// than re-evaluating the pose (see <see cref="Passes.IPass"/>).
	/// </para>
	/// <para>
	/// Not thread-safe: <see cref="Bake"/> reuses an internal scratch pose
	/// per skeleton.
	/// </para>
	/// </remarks>
	public sealed class PoseDrivenLocatorResolver : ILocatorResolver
	{
		private PoseState _bakePose;

		private SkeletonModel _bakePoseSkeleton;

		/// <summary>
		/// Host-supplied world data for dynamic locators:
		/// <c>(locatorId, frame) → (worldPosition, worldRotation)</c>, or
		/// <c>null</c> when the host has no data for the id this frame.
		/// When set and returning non-null, the provider value wins over
		/// every other evaluation path (including bone-attached and static
		/// definitions — this is the override seam the pass pipeline uses).
		/// </summary>
		public Func<string, int, (Vector3 Position, Quaternion Rotation)?>
			DynamicLocatorTrackProvider { get; set; }

		/// <summary>
		/// Non-throwing probe of <see cref="DynamicLocatorTrackProvider"/>:
		/// <c>true</c> when the provider is set and returns non-null for
		/// <paramref name="locatorId"/> at <paramref name="frame"/>. Passes
		/// use this to skip frames whose dynamic data is missing instead of
		/// tripping the <see cref="Evaluate"/> exception.
		/// </summary>
		public bool TryProvideDynamic(
			string locatorId,
			int frame,
			out Vector3 position,
			out Quaternion rotation)
		{
			position = default;
			rotation = default;

			Func<string, int, (Vector3, Quaternion)?> provider =
				DynamicLocatorTrackProvider;

			if (locatorId == null || provider == null)
			{
				return false;
			}

			(Vector3, Quaternion)? trs = provider(locatorId, frame);

			if (!trs.HasValue)
			{
				return false;
			}

			position = trs.Value.Item1;
			rotation = Quaternion.Normalize(trs.Value.Item2);

			return true;
		}

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="def"/>, <paramref name="skeleton"/>, or
		/// <paramref name="pose"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The locator is dynamic and no provider data is available, or its
		/// bone id does not resolve on <paramref name="skeleton"/>.
		/// </exception>
		public void Evaluate(
			LocatorDefinition def,
			SkeletonModel skeleton,
			PoseState pose,
			int frame,
			out Vector3 worldPos,
			out Quaternion worldRot)
		{
			if (def == null)
			{
				throw new ArgumentNullException(nameof(def));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (pose == null)
			{
				throw new ArgumentNullException(nameof(pose));
			}

			if (TryProvideDynamic(def.Id, frame, out worldPos, out worldRot))
			{
				return;
			}

			if (def.IsDynamic)
			{
				throw DynamicDataMissing(def);
			}

			if (def.BoneId == null)
			{
				worldPos = def.LocalOffset;
				worldRot = Quaternion.Normalize(def.LocalRotationOffset);

				return;
			}

			int boneIndex = ResolveBone(def, skeleton);

			pose.EvaluateWorld();

			ComposeFromBone(
				def,
				pose.WorldPositions[boneIndex],
				pose.WorldRotations[boneIndex],
				out worldPos,
				out worldRot);
		}

		/// <summary>
		/// Evaluates a locator against caller-supplied per-bone world
		/// transforms (the pass pipeline's target scratch arrays) instead
		/// of a <see cref="PoseState"/>.
		/// </summary>
		/// <remarks>
		/// The provider/static/dynamic paths behave exactly as in
		/// <see cref="Evaluate"/>; only the bone-attached world lookup
		/// differs.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// A required argument is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The locator is dynamic and no provider data is available, its
		/// bone id does not resolve on <paramref name="skeleton"/>, or the
		/// world arrays do not cover the bone index.
		/// </exception>
		public void EvaluateFromWorlds(
			LocatorDefinition def,
			SkeletonModel skeleton,
			Vector3[] worldPositions,
			Quaternion[] worldRotations,
			int frame,
			out Vector3 worldPos,
			out Quaternion worldRot)
		{
			if (def == null)
			{
				throw new ArgumentNullException(nameof(def));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (worldPositions == null)
			{
				throw new ArgumentNullException(nameof(worldPositions));
			}

			if (worldRotations == null)
			{
				throw new ArgumentNullException(nameof(worldRotations));
			}

			if (TryProvideDynamic(def.Id, frame, out worldPos, out worldRot))
			{
				return;
			}

			if (def.IsDynamic)
			{
				throw DynamicDataMissing(def);
			}

			if (def.BoneId == null)
			{
				worldPos = def.LocalOffset;
				worldRot = Quaternion.Normalize(def.LocalRotationOffset);

				return;
			}

			int boneIndex = ResolveBone(def, skeleton);

			if (boneIndex >= worldPositions.Length
				|| boneIndex >= worldRotations.Length)
			{
				throw new InvalidOperationException(
					$"Locator '{def.Id}': world arrays " +
					$"({worldPositions.Length} positions, " +
					$"{worldRotations.Length} rotations) do not cover " +
					$"bone '{def.BoneId}' (index {boneIndex}) of skeleton " +
					$"'{skeleton.RootBoneId}'.");
			}

			ComposeFromBone(
				def,
				worldPositions[boneIndex],
				worldRotations[boneIndex],
				out worldPos,
				out worldRot);
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Bone-attached tracks evaluate the skeleton pose per frame (frame
		/// rows must match the skeleton's bone count, mirroring
		/// <see cref="Passes.PassPipeline.ApplyTrack"/>); static tracks are
		/// constant-filled; dynamic tracks consume the provider per frame
		/// and throw when data is missing. The provider still wins per frame
		/// for bone-attached and static locators.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="def"/> or <paramref name="sourceFrames"/> is
		/// <c>null</c>; <paramref name="skeleton"/> is <c>null</c> and the
		/// locator is bone-attached.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// A frame row of <paramref name="sourceFrames"/> does not match the
		/// skeleton's bone count.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The locator is dynamic and provider data is missing for a frame,
		/// or its bone id does not resolve on <paramref name="skeleton"/>.
		/// </exception>
		public LocatorTrack Bake(
			LocatorDefinition def,
			SkeletonModel skeleton,
			SampledTrack sourceFrames)
		{
			if (def == null)
			{
				throw new ArgumentNullException(nameof(def));
			}

			if (sourceFrames == null)
			{
				throw new ArgumentNullException(nameof(sourceFrames));
			}

			BonePose[][] frames = sourceFrames.Frames;

			int frameCount = frames.Length;

			var positions = new Vector3[frameCount];
			var rotations = new Quaternion[frameCount];

			bool boneAttached = !def.IsDynamic && def.BoneId != null;

			int boneIndex = -1;

			PoseState pose = null;

			if (boneAttached)
			{
				if (skeleton == null)
				{
					throw new ArgumentNullException(
						nameof(skeleton),
						$"Locator '{def.Id}' is bone-attached ('{def.BoneId}'): " +
						$"baking requires the host skeleton.");
				}

				boneIndex = ResolveBone(def, skeleton);

				pose = GetBakePose(skeleton);
			}

			for (int f = 0; f < frameCount; f++)
			{
				// The provider wins for every locator kind (the pass
				// pipeline's override seam).
				if (TryProvideDynamic(def.Id, f, out Vector3 p, out Quaternion r))
				{
					positions[f] = p;
					rotations[f] = r;

					continue;
				}

				if (def.IsDynamic)
				{
					throw DynamicDataMissing(def);
				}

				if (!boneAttached)
				{
					// Static: the offset is the world TRS, constant.
					positions[f] = def.LocalOffset;
					rotations[f] = Quaternion.Normalize(def.LocalRotationOffset);

					continue;
				}

				BonePose[] frame = frames[f];

				if (frame == null || frame.Length != skeleton.BoneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has " +
						$"{(frame == null ? 0 : frame.Length)} bones, " +
						$"expected {skeleton.BoneCount}.",
						nameof(sourceFrames));
				}

				for (int bone = 0; bone < frame.Length; bone++)
				{
					pose.SetLocal(bone, frame[bone]);
				}

				pose.EvaluateWorld();

				ComposeFromBone(
					def,
					pose.WorldPositions[boneIndex],
					pose.WorldRotations[boneIndex],
					out positions[f],
					out rotations[f]);
			}

			return new LocatorTrack
			{
				LocatorId = def.Id,
				Positions = positions,
				Rotations = rotations,
				FrameRate = sourceFrames.FrameRate
			};
		}

		private PoseState GetBakePose(SkeletonModel skeleton)
		{
			if (_bakePose == null
				|| !ReferenceEquals(_bakePoseSkeleton, skeleton))
			{
				_bakePose = new PoseState(skeleton);

				_bakePose.CaptureRestFrom(skeleton);

				_bakePoseSkeleton = skeleton;
			}

			return _bakePose;
		}

		private static void ComposeFromBone(
			LocatorDefinition def,
			Vector3 boneWorldPosition,
			Quaternion boneWorldRotation,
			out Vector3 worldPos,
			out Quaternion worldRot)
		{
			worldRot = Quaternion.Normalize(
				boneWorldRotation * def.LocalRotationOffset);

			worldPos = boneWorldPosition
				+ Vector3.Transform(def.LocalOffset, boneWorldRotation);
		}

		private static int ResolveBone(
			LocatorDefinition def,
			SkeletonModel skeleton)
		{
			int boneIndex = skeleton.IndexOf(def.BoneId);

			if (boneIndex < 0)
			{
				throw new InvalidOperationException(
					$"Locator '{def.Id}' references bone '{def.BoneId}', " +
					$"which does not exist on skeleton " +
					$"'{skeleton.RootBoneId}'. Fix the locator definition " +
					$"or the skeleton's bone ids.");
			}

			return boneIndex;
		}

		private static InvalidOperationException DynamicDataMissing(
			LocatorDefinition def)
		{
			return new InvalidOperationException(
				$"Locator '{def.Id}' is dynamic: its world transform is " +
				$"driven externally per frame (e.g. a weapon transform) " +
				$"and cannot be resolved from the skeleton pose. Supply " +
				$"the world data at runtime via " +
				$"PoseDrivenLocatorResolver.DynamicLocatorTrackProvider " +
				$"(locatorId, frame) → (worldPosition, worldRotation); in " +
				$"the pass pipeline, hosts wire the pass's DynamicProvider " +
				$"or write PassContext.DynamicOverrides.");
		}
	}
}
