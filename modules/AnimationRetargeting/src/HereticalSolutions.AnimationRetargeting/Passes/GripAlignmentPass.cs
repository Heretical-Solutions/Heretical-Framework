using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Order-50 pass: grip alignment (architecture doc §8.2) — two-point
	/// weapon alignment (stock→shoulder pocket) plus per-hand IK landings
	/// (right hand→grip, left hand→fore-grip).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per frame, inside the blended window
	/// ([Start−Blend, End+Blend], smoothstep envelope — the
	/// <see cref="LocatorCorrectionPass"/> semantics):
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>Weapon alignment (when
	/// <see cref="GripAlignmentConfig.AlignWeaponToShoulder"/> and the
	/// stock locator is dynamic): the rigid transform taking the weapon's
	/// stock locator onto the shoulder pocket locator (position, and
	/// <see cref="GripAlignmentConfig.WeaponForwardAxis"/> /
	/// <see cref="GripAlignmentConfig.WeaponUpAxis"/> rotated onto the
	/// pocket frame's +Z/+Y) is computed from the RAW host-supplied weapon
	/// data, blended by the envelope, and the adjusted world TRS of every
	/// weapon locator the host supplies (stock, grip, fore-grip) is
	/// recorded into <see cref="PassContext.DynamicOverrides"/> — locator
	/// resolution consults those overrides first, so the hand solves below
	/// aim at the adjusted weapon.</description>
	/// </item>
	/// <item>
	/// <description>Each enabled arm chain is solved via IK: the hand
	/// effector's goal is the grip/fore-grip locator's (post-adjustment)
	/// world position, blended against the un-solved FK position by the
	/// envelope; a rotation goal lands the hand's frame on the grip
	/// locator's world rotation with
	/// <see cref="GripAlignmentConfig.RotationWeight"/> when it is
	/// positive. Goals are world-space locators, not bone offsets, so the
	/// alignment works for any arm length (the IK-based retargeting
	/// benefit, §8.2).</description>
	/// </item>
	/// <item>
	/// <description>Shoulder assist (when
	/// <see cref="GripAlignmentConfig.ShoulderAssist"/> &gt; 0 and the
	/// solve left a residual — reach is short): the shoulder bone (the
	/// chain root's parent, e.g. the clavicle) is nudged toward the goal
	/// by Slerp(identity, FromTo(effector−shoulder, goal−shoulder),
	/// ShoulderAssist), pushing part of the residual up-chain. Applied
	/// only inside the full window (envelope 1), so the blend edges stay
	/// pop-free.</description>
	/// </item>
	/// </list>
	/// <para>
	/// The IK root-frame contract follows
	/// <see cref="LocatorCorrectionPass"/> (root position = chain root
	/// bone's world position; root rotation = the chain root's PARENT world
	/// rotation). The rotation goal is pre-multiplied by the inverse of the
	/// hand's local rotation so the hand BONE's frame lands (IK's
	/// rotation step drives the last joint).
	/// </para>
	/// <para>
	/// Arm chains are resolved once and cached per retarget context and
	/// config instance (mutating config fields in place is not observed
	/// for the structural data — mirroring <see cref="ChainFillPass"/>);
	/// locator definitions are resolved per frame. Missing locator
	/// definitions, missing dynamic weapon data, and invalid chains are
	/// skipped with a metric, never an exception. While
	/// <see cref="GripAlignmentConfig.AlignWeaponToShoulder"/> runs, the
	/// pass owns the weapon locator keys in
	/// <see cref="PassContext.DynamicOverrides"/> (rewritten every frame;
	/// removed when the envelope closes or the weapon stops being
	/// adjustable).
	/// </para>
	/// <para>
	/// Metrics per active frame: <c>Weapon.AdjustmentDistance</c> /
	/// <c>Weapon.AdjustmentAngle</c> (radians) for the alignment magnitude,
	/// <c>&lt;hand&gt;.Solved</c> / <c>.Iterations</c> / <c>.Residual</c>
	/// per hand (residual measured post-assist, against the un-blended
	/// grip goal).
	/// </para>
	/// </remarks>
	public sealed class GripAlignmentPass : IPass
	{
		// Cached resolved arm chain (shoulder = chain root's parent).
		private struct ArmCache
		{
			public bool Valid;

			public string Label;

			public string GoalLocatorId;

			public int[] BoneIndices;

			public int JointCount;

			public int HandIndex;

			public int RootParentIndex;

			public int ShoulderIndex;

			public int ShoulderParentIndex;

			public Quaternion[] RestLocals;

			public float[] Lengths;

			public Vector3[] BoneDirectionsLocal;

			public IIKSolver Solver;

			public Vector3? Pole;
		}

		private readonly PoseDrivenLocatorResolver _resolver =
			new PoseDrivenLocatorResolver();

		private ArmCache _rightArm;

		private ArmCache _leftArm;

		private RetargetContext _preparedFor;

		private GripAlignmentConfig _cachedConfig;

		private PassContext _wiredContext;

		// The weapon locator keys this pass recorded into
		// PassContext.DynamicOverrides (removed when the alignment stops
		// running so raw provider data flows again).
		private readonly System.Collections.Generic.List<string> _managedOverrideKeys =
			new System.Collections.Generic.List<string>(3);

		/// <summary>
		/// Creates the pass with default settings.
		/// </summary>
		public GripAlignmentPass()
		{
			Config = new GripAlignmentConfig();
		}

		/// <inheritdoc/>
		public string Name
		{
			get => "Grip Alignment";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 50;
		}

		/// <summary>
		/// Pass settings (see <see cref="GripAlignmentConfig"/>).
		/// </summary>
		public GripAlignmentConfig Config { get; }

		/// <summary>
		/// The locator resolver the pass evaluates with.
		/// </summary>
		public PoseDrivenLocatorResolver Resolver
		{
			get => _resolver;
		}

		/// <summary>
		/// Host-supplied dynamic locator world data (the weapon transform:
		/// <c>(locatorId, frame) → (worldPosition, worldRotation)</c>, or
		/// <c>null</c> when unavailable). Consulted AFTER
		/// <see cref="PassContext.DynamicOverrides"/>.
		/// </summary>
		public Func<string, int, (Vector3 Position, Quaternion Rotation)?> DynamicProvider { get; set; }

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// An arm chain is configured but the context carries no
		/// <see cref="IKSolverFactory"/>.
		/// </exception>
		public void Apply(PassContext ctx)
		{
			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			RetargetContext retarget = ctx.Retarget;

			if (!retarget.IsPrepared)
			{
				retarget.Prepare();
			}

			GripAlignmentConfig config = Config;

			bool anyChainConfigured =
				(config.AlignRightHand
					&& config.RightArmChainBoneIds != null
					&& config.RightArmChainBoneIds.Length >= 2)
				|| (config.AlignLeftHand
					&& config.LeftArmChainBoneIds != null
					&& config.LeftArmChainBoneIds.Length >= 2);

			if (!anyChainConfigured)
			{
				ReleaseOverrides(ctx);

				return;
			}

			if (ctx.SolverFactory == null)
			{
				throw new InvalidOperationException(
					"GripAlignmentPass requires an IKSolverFactory on the " +
					"PassContext (the config declares arm chains).");
			}

			if (!ReferenceEquals(_preparedFor, retarget)
				|| !ReferenceEquals(_cachedConfig, config))
			{
				BuildCache(ctx, retarget);
			}

			if (!_rightArm.Valid && !_leftArm.Valid)
			{
				ReleaseOverrides(ctx);

				return;
			}

			EnsureResolverWiring(ctx);

			float envelope = LocatorCorrectionPass.Envelope(
				ctx.FrameTime,
				config.Start,
				config.End,
				config.Blend);

			if (envelope <= 0f)
			{
				// Outside the blended window: release the weapon overrides
				// and leave the FK result untouched.
				ReleaseOverrides(ctx);

				return;
			}

			LocatorSet locators = config.Locators;

			if (locators == null)
			{
				ctx.Metrics.Append(Name, "Skipped", "no locator set");

				return;
			}

			SkeletonModel target = retarget.Target;

			PoseState targetPose = retarget.TargetPose;

			Vector3[] targetWorldPositions = retarget.TargetWorldPositions;
			Quaternion[] targetWorldRotations = retarget.TargetWorldRotations;

			// (1) Weapon alignment: stock → shoulder pocket.
			if (config.AlignWeaponToShoulder)
			{
				AlignWeapon(ctx, config, locators, target, envelope);
			}
			else
			{
				ReleaseOverrides(ctx);
			}

			// (2) + (3) Per hand: solve the arm chain onto its (adjusted)
			// grip locator, then push the residual up-chain per
			// ShoulderAssist.
			if (_rightArm.Valid)
			{
				SolveArm(
					ctx,
					config,
					locators,
					target,
					targetPose,
					targetWorldPositions,
					targetWorldRotations,
					ref _rightArm,
					envelope);
			}

			if (_leftArm.Valid)
			{
				SolveArm(
					ctx,
					config,
					locators,
					target,
					targetPose,
					targetWorldPositions,
					targetWorldRotations,
					ref _leftArm,
					envelope);
			}
		}

		// Step 1: computes the rigid stock→shoulder-pocket alignment from
		// the RAW host weapon data (the overrides this pass writes must not
		// feed back into the adjustment), blends it by the envelope, and
		// records the adjusted world TRS of every host-supplied weapon
		// locator into the context overrides.
		private void AlignWeapon(
			PassContext ctx,
			GripAlignmentConfig config,
			LocatorSet locators,
			SkeletonModel target,
			float envelope)
		{
			LocatorDefinition stockDef = locators.Find(config.StockLocatorId);

			LocatorDefinition pocketDef =
				locators.Find(config.ShoulderPocketLocatorId);

			if (stockDef == null || pocketDef == null)
			{
				ctx.Metrics.Append(
					Name,
					"Weapon.Skipped",
					"stock or shoulder pocket locator definition missing");

				ReleaseOverrides(ctx);

				return;
			}

			if (!stockDef.IsDynamic)
			{
				// A non-dynamic weapon cannot be moved by definition; the
				// hand solves still run against wherever the weapon is.
				ctx.Metrics.Append(
					Name,
					"Weapon.Skipped",
					"stock locator is not dynamic");

				ReleaseOverrides(ctx);

				return;
			}

			// RAW host data — NOT the resolver (the composed provider would
			// return this pass's own stale overrides).
			Func<string, int, (Vector3, Quaternion)?> host = DynamicProvider;

			if (host == null)
			{
				ctx.Metrics.Append(
					Name,
					"Weapon.Skipped",
					"no dynamic provider for the weapon locators");

				ReleaseOverrides(ctx);

				return;
			}

			(Vector3, Quaternion)? stockRaw = host(stockDef.Id, ctx.FrameIndex);

			if (!stockRaw.HasValue)
			{
				ctx.Metrics.Append(
					Name,
					"Weapon.Skipped",
					"stock locator data missing");

				ReleaseOverrides(ctx);

				return;
			}

			// The shoulder pocket from the target scratch worlds (the pass
			// contract: no fresh target FK).
			_resolver.EvaluateFromWorlds(
				pocketDef,
				target,
				ctx.Retarget.TargetWorldPositions,
				ctx.Retarget.TargetWorldRotations,
				ctx.FrameIndex,
				out Vector3 pocketPosition,
				out Quaternion pocketRotation);

			Vector3 stockPosition = stockRaw.Value.Item1;
			Quaternion stockRotation = Quaternion.Normalize(stockRaw.Value.Item2);

			// Alignment rotation: weapon forward/up onto the pocket frame's
			// forward (+Z) / up (+Y).
			Quaternion alignment = ComputeAlignmentRotation(
				stockRotation,
				pocketRotation,
				config.WeaponForwardAxis,
				config.WeaponUpAxis);

			Vector3 translation = pocketPosition - stockPosition;

			// Blend the rigid adjustment by the envelope: at 0 the
			// adjusted transform equals the raw one (pop-free edges).
			Quaternion blendedAlignment = LocatorCorrectionPass.SlerpShortest(
				Quaternion.Identity,
				alignment,
				envelope);

			Vector3 blendedTranslation = translation * envelope;

			RecordWeaponOverride(
				ctx,
				host,
				stockDef.Id,
				stockPosition,
				stockRotation,
				blendedAlignment,
				blendedTranslation);

			RecordWeaponOverride(
				ctx,
				host,
				config.GripLocatorId,
				stockPosition,
				stockRotation,
				blendedAlignment,
				blendedTranslation);

			RecordWeaponOverride(
				ctx,
				host,
				config.ForeGripLocatorId,
				stockPosition,
				stockRotation,
				blendedAlignment,
				blendedTranslation);

			ctx.Metrics.Append(
				Name,
				"Weapon.AdjustmentDistance",
				translation.Length());

			ctx.Metrics.Append(
				Name,
				"Weapon.AdjustmentAngle",
				AngleFromIdentity(alignment));
		}

		// Applies the blended rigid adjustment (rotate about the stock
		// position, then translate) to one host-supplied weapon locator and
		// records it into the context overrides.
		private void RecordWeaponOverride(
			PassContext ctx,
			Func<string, int, (Vector3, Quaternion)?> host,
			string locatorId,
			Vector3 pivotPosition,
			Quaternion pivotRotation,
			Quaternion blendedAlignment,
			Vector3 blendedTranslation)
		{
			if (locatorId == null)
			{
				return;
			}

			(Vector3, Quaternion)? raw = host(locatorId, ctx.FrameIndex);

			if (!raw.HasValue)
			{
				return;
			}

			Vector3 position =
				Vector3.Transform(
					raw.Value.Item1 - pivotPosition,
					blendedAlignment)
				+ pivotPosition
				+ blendedTranslation;

			// System.Numerics composition applies the right operand first:
			// blendedAlignment * raw = raw rotation, then the world-space
			// alignment (same idiom as parentWorld * local).
			Quaternion rotation = Quaternion.Normalize(
				blendedAlignment * Quaternion.Normalize(raw.Value.Item2));

			ctx.DynamicOverrides[locatorId] = (position, rotation);

			if (!_managedOverrideKeys.Contains(locatorId))
			{
				_managedOverrideKeys.Add(locatorId);
			}
		}

		// Steps 2+3 for one arm: IK-land the hand on its grip locator
		// (envelope-blended), then push the residual up-chain per
		// ShoulderAssist.
		private void SolveArm(
			PassContext ctx,
			GripAlignmentConfig config,
			LocatorSet locators,
			SkeletonModel target,
			PoseState targetPose,
			Vector3[] targetWorldPositions,
			Quaternion[] targetWorldRotations,
			ref ArmCache arm,
			float envelope)
		{
			LocatorDefinition gripDef = locators.Find(arm.GoalLocatorId);

			if (gripDef == null)
			{
				ctx.Metrics.Append(
					Name,
					arm.Label + ".Skipped",
					"grip locator definition missing");

				return;
			}

			if (gripDef.IsDynamic
				&& !_resolver.TryProvideDynamic(
					gripDef.Id, ctx.FrameIndex, out _, out _))
			{
				ctx.Metrics.Append(
					Name,
					arm.Label + ".Skipped",
					"dynamic locator data missing");

				return;
			}

			// The (post-adjustment) grip world: the resolver consults the
			// context overrides first, so the step-1 adjustment wins.
			_resolver.EvaluateFromWorlds(
				gripDef,
				target,
				targetWorldPositions,
				targetWorldRotations,
				ctx.FrameIndex,
				out Vector3 gripPosition,
				out Quaternion gripRotation);

			int handIndex = arm.HandIndex;

			Vector3 fkPosition = targetWorldPositions[handIndex];

			Vector3 blendedGoal = Vector3.Lerp(
				fkPosition,
				gripPosition,
				envelope);

			float rotationWeight = NumericsHelpers.Clamp01(
				config.RotationWeight);

			IKGoal goal;

			if (rotationWeight > 0f)
			{
				// Land the HAND bone's frame (IK's rotation step drives
				// the last joint — pre-multiply by the inverse of the
				// hand's local rotation).
				Quaternion blendedHandRotation = LocatorCorrectionPass.SlerpShortest(
					targetWorldRotations[handIndex],
					gripRotation,
					envelope);

				Quaternion handLocal = Quaternion.Normalize(
					targetPose.Local[handIndex].LocalRotation);

				Quaternion jointRotationGoal = Quaternion.Normalize(
					blendedHandRotation * Quaternion.Inverse(handLocal));

				goal = new IKGoal
				{
					Position = blendedGoal,
					HasRotationGoal = true,
					Rotation = jointRotationGoal,
					RotationWeight = rotationWeight,
					HasPole = arm.Pole.HasValue,
					PolePosition = arm.Pole ?? Vector3.Zero
				};
			}
			else if (arm.Pole.HasValue)
			{
				goal = IKGoal.PositionAndPole(blendedGoal, arm.Pole.Value);
			}
			else
			{
				goal = IKGoal.PositionOnly(blendedGoal);
			}

			int jointCount = arm.JointCount;

			Quaternion[] localRotations = ctx.GetQuaternionScratch(jointCount);

			for (int k = 0; k < jointCount; k++)
			{
				localRotations[k] = Quaternion.Normalize(
					targetPose.Local[arm.BoneIndices[k]].LocalRotation);
			}

			var state = new IKChainState
			{
				RootPosition = targetWorldPositions[arm.BoneIndices[0]],
				RootRotation = arm.RootParentIndex >= 0
					? targetWorldRotations[arm.RootParentIndex]
					: Quaternion.Identity,
				RestLocalRotations = arm.RestLocals,
				LocalRotations = localRotations,
				Lengths = arm.Lengths,
				Constraints = GetFreeConstraints(jointCount),
				BoneDirectionsLocal = arm.BoneDirectionsLocal
			};

			bool solved = arm.Solver.Solve(
				ref state,
				in goal,
				IKSolveSettings.Default);

			for (int k = 0; k < jointCount; k++)
			{
				BonePose pose = targetPose.Local[arm.BoneIndices[k]];

				pose.LocalRotation = Quaternion.Normalize(localRotations[k]);

				targetPose.SetLocal(arm.BoneIndices[k], pose);
			}

			LocatorCorrectionPass.RefreshChainWorlds(
				target,
				targetPose,
				arm.BoneIndices,
				targetWorldPositions,
				targetWorldRotations);

			// (3) Shoulder assist: push part of the post-IK residual
			// up-chain by nudging the shoulder bone (chain root's parent)
			// toward the goal. Full window only.
			float assist = NumericsHelpers.Clamp01(config.ShoulderAssist);

			if (assist > 0f
				&& envelope >= 1f
				&& arm.ShoulderIndex >= 0
				&& arm.Solver.LastError > IKSolveSettings.Default.Tolerance)
			{
				ApplyShoulderAssist(
					target,
					targetPose,
					targetWorldPositions,
					targetWorldRotations,
					ref arm,
					gripPosition,
					assist);
			}

			ctx.Metrics.Append(
				Name,
				arm.Label + ".Solved",
				solved ? 1f : 0f);

			ctx.Metrics.Append(
				Name,
				arm.Label + ".Iterations",
				arm.Solver.LastIterationCount);

			ctx.Metrics.Append(
				Name,
				arm.Label + ".Residual",
				Vector3.Distance(
					targetWorldPositions[handIndex],
					gripPosition));
		}

		// Rotates the shoulder bone's local rotation by Slerp(identity,
		// FromTo(effector−shoulder, goal−shoulder), assist) in world space
		// and refreshes the shoulder subtree (the whole arm rides along).
		private static void ApplyShoulderAssist(
			SkeletonModel target,
			PoseState targetPose,
			Vector3[] targetWorldPositions,
			Quaternion[] targetWorldRotations,
			ref ArmCache arm,
			Vector3 goalPosition,
			float assist)
		{
			Vector3 shoulderPosition = targetWorldPositions[arm.ShoulderIndex];

			Vector3 toEffector =
				targetWorldPositions[arm.HandIndex] - shoulderPosition;

			Vector3 toGoal = goalPosition - shoulderPosition;

			if (toEffector.LengthSquared() < 1e-12f
				|| toGoal.LengthSquared() < 1e-12f)
			{
				return;
			}

			Quaternion worldDelta = NumericsHelpers.FromToRotation(
				Vector3.Normalize(toEffector),
				Vector3.Normalize(toGoal));

			Quaternion nudge = LocatorCorrectionPass.SlerpShortest(
				Quaternion.Identity,
				worldDelta,
				assist);

			if (AngleFromIdentity(nudge) <= 1e-6f)
			{
				return;
			}

			Quaternion shoulderWorld = Quaternion.Normalize(
				nudge * targetWorldRotations[arm.ShoulderIndex]);

			Quaternion shoulderParentWorld = arm.ShoulderParentIndex >= 0
				? targetWorldRotations[arm.ShoulderParentIndex]
				: Quaternion.Identity;

			BonePose pose = targetPose.Local[arm.ShoulderIndex];

			pose.LocalRotation = Quaternion.Normalize(
				Quaternion.Inverse(shoulderParentWorld) * shoulderWorld);

			targetPose.SetLocal(arm.ShoulderIndex, pose);

			// Publish the shoulder's new world and refresh its whole
			// subtree (the arm chain included — locals below the shoulder
			// are unchanged and ride along).
			targetWorldRotations[arm.ShoulderIndex] = shoulderWorld;

			BoneDefinition[] targetBones = target.Bones;

			foreach (int descendant in target.Descendants(arm.ShoulderIndex))
			{
				int descendantParent = targetBones[descendant].ParentIndex;

				BonePose descendantPose = targetPose.Local[descendant];

				Quaternion rotation = targetWorldRotations[descendantParent];

				targetWorldRotations[descendant] = Quaternion.Normalize(
					rotation * descendantPose.LocalRotation);

				targetWorldPositions[descendant] =
					targetWorldPositions[descendantParent]
					+ Vector3.Transform(
						descendantPose.LocalPosition,
						rotation);
			}
		}

		// The two-basis alignment: weapon forward/up (in world at the raw
		// stock rotation) rotated onto the pocket frame's forward/up —
		// shortest-arc forward alignment first, then the twist about the
		// pocket forward that brings the up vectors together.
		internal static Quaternion ComputeAlignmentRotation(
			Quaternion stockRotation,
			Quaternion pocketRotation,
			Vector3 weaponForwardAxis,
			Vector3 weaponUpAxis)
		{
			Vector3 forward = NumericsHelpers.SafeNormalize(
				Vector3.Transform(weaponForwardAxis, stockRotation),
				Vector3.UnitZ);

			Vector3 up = NumericsHelpers.SafeNormalize(
				Vector3.Transform(weaponUpAxis, stockRotation),
				Vector3.UnitY);

			Vector3 pocketForward = Vector3.Transform(
				Vector3.UnitZ, pocketRotation);

			Vector3 pocketUp = Vector3.Transform(
				Vector3.UnitY, pocketRotation);

			Quaternion forwardAlignment = NumericsHelpers.FromToRotation(
				forward,
				pocketForward);

			Vector3 alignedUp = Vector3.Transform(up, forwardAlignment);

			float twist = NumericsHelpers.SignedAngle(
				alignedUp,
				pocketUp,
				pocketForward);

			Quaternion twistAlignment = NumericsHelpers.AxisAngle(
				pocketForward,
				twist);

			// Applies forwardAlignment first, then twistAlignment
			// (System.Numerics: right operand first).
			return Quaternion.Normalize(
				twistAlignment * forwardAlignment);
		}

		private static float AngleFromIdentity(Quaternion q)
		{
			q = Quaternion.Normalize(q);

			float w = MathF.Min(MathF.Abs(q.W), 1f);

			return 2f * MathF.Acos(w);
		}

		// Wires the resolver's provider once per context: context overrides
		// (this pass's adjusted weapon transforms) win over the
		// host-supplied dynamic provider.
		private void EnsureResolverWiring(PassContext ctx)
		{
			if (ReferenceEquals(_wiredContext, ctx))
			{
				return;
			}

			PassContext captured = ctx;

			_resolver.DynamicLocatorTrackProvider = (id, frame) =>
			{
				if (captured.DynamicOverrides.TryGetValue(
					id,
					out (Vector3 Position, Quaternion Rotation) trs))
				{
					return trs;
				}

				return DynamicProvider?.Invoke(id, frame);
			};

			_wiredContext = ctx;
		}

		private void ReleaseOverrides(PassContext ctx)
		{
			for (int i = 0; i < _managedOverrideKeys.Count; i++)
			{
				ctx.DynamicOverrides.Remove(_managedOverrideKeys[i]);
			}

			_managedOverrideKeys.Clear();
		}

		private void BuildCache(PassContext ctx, RetargetContext retarget)
		{
			_rightArm = default;
			_leftArm = default;

			_preparedFor = retarget;

			_cachedConfig = Config;

			GripAlignmentConfig config = Config;

			if (config.AlignRightHand)
			{
				_rightArm = BuildArmCache(
					ctx,
					retarget.Target,
					"RightHand",
					config.GripLocatorId,
					config.RightArmChainBoneIds,
					config.RightArmSolver,
					config.RightArmPole);
			}

			if (config.AlignLeftHand)
			{
				_leftArm = BuildArmCache(
					ctx,
					retarget.Target,
					"LeftHand",
					config.ForeGripLocatorId,
					config.LeftArmChainBoneIds,
					config.LeftArmSolver,
					config.LeftArmPole);
			}
		}

		private static ArmCache BuildArmCache(
			PassContext ctx,
			SkeletonModel target,
			string label,
			string goalLocatorId,
			string[] chainBoneIds,
			EChainSolver solver,
			Vector3? pole)
		{
			var cache = new ArmCache
			{
				Valid = false,
				Label = label,
				GoalLocatorId = goalLocatorId,
				ShoulderIndex = -1,
				ShoulderParentIndex = -1,
				Pole = pole
			};

			if (chainBoneIds == null || chainBoneIds.Length < 2)
			{
				return cache;
			}

			BoneDefinition[] targetBones = target.Bones;

			int boneCount = chainBoneIds.Length;

			var indices = new int[boneCount];

			for (int i = 0; i < boneCount; i++)
			{
				indices[i] = target.IndexOf(chainBoneIds[i]);

				if (indices[i] < 0)
				{
					ctx.Metrics.Append(
						"Grip Alignment",
						label + ".Skipped",
						"unresolved target bone '" + chainBoneIds[i] + "'");

					return cache;
				}

				if (i > 0
					&& targetBones[indices[i]].ParentIndex != indices[i - 1])
				{
					ctx.Metrics.Append(
						"Grip Alignment",
						label + ".Skipped",
						"target chain is not a contiguous parent-child run");

					return cache;
				}
			}

			int jointCount = boneCount - 1;

			var restLocals = new Quaternion[jointCount];
			var lengths = new float[jointCount];
			var directions = new Vector3[jointCount];

			for (int k = 0; k < jointCount; k++)
			{
				int boneIndex = indices[k];

				restLocals[k] = Quaternion.Normalize(
					targetBones[boneIndex].RestLocalRotation);

				Quaternion restWorld = target.RestWorldRotations[boneIndex];

				Vector3 offset =
					target.RestWorldPositions[indices[k + 1]]
					- target.RestWorldPositions[boneIndex];

				lengths[k] = offset.Length();

				directions[k] = lengths[k] > NumericsHelpers.EPSILON
					? Vector3.Normalize(
						Vector3.Transform(
							offset,
							Quaternion.Inverse(restWorld)))
					: Vector3.UnitZ;
			}

			int rootParentIndex = targetBones[indices[0]].ParentIndex;

			cache.Valid = true;
			cache.BoneIndices = indices;
			cache.JointCount = jointCount;
			cache.HandIndex = indices[boneCount - 1];
			cache.RootParentIndex = rootParentIndex;
			cache.RestLocals = restLocals;
			cache.Lengths = lengths;
			cache.BoneDirectionsLocal = directions;
			cache.Solver = CreateSolver(
				ctx.SolverFactory,
				solver,
				jointCount);

			// The shoulder bone (ShoulderAssist target) is the chain
			// root's parent, e.g. the clavicle of an arm chain rooted at
			// the upper arm; -1 = no shoulder (chain root is the skeleton
			// root), assist is skipped.
			cache.ShoulderIndex = rootParentIndex;

			cache.ShoulderParentIndex = rootParentIndex >= 0
				? targetBones[rootParentIndex].ParentIndex
				: -1;

			return cache;
		}

		// §7.0 solver selection (mirrors ChainFillPass): Auto resolves to
		// TwoBone when the chain has exactly 2 joints, FABRIK otherwise.
		private static IIKSolver CreateSolver(
			IKSolverFactory factory,
			EChainSolver selection,
			int jointCount)
		{
			switch (selection)
			{
				case EChainSolver.TwoBone:
					return factory.CreateTwoBone();

				case EChainSolver.Fabrik:
					return factory.CreateFabrik();

				case EChainSolver.Dls:
					return factory.CreateDampedLeastSquares();

				case EChainSolver.Ccd:
					return factory.CreateCcd();

				case EChainSolver.GradientDescent:
					return factory.CreateGradientDescent();

				default:
					return jointCount == 2
						? factory.CreateTwoBone()
						: factory.CreateFabrik();
			}
		}

		private static IKJointConstraint[] GetFreeConstraints(int jointCount)
		{
			var constraints = new IKJointConstraint[jointCount];

			for (int i = 0; i < jointCount; i++)
			{
				constraints[i] = IKJointConstraint.Free;
			}

			return constraints;
		}
	}
}
