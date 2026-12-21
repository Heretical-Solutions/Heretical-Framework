using System.Numerics;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Evaluates compiled actions each tick. Implements the composition rule
	/// (architecture §7.1): edge interactions report active only on their
	/// fire tick, state interactions every tick; a set is satisfied when ALL
	/// requirements report active on the same tick (AND); the action fires
	/// when ANY set is satisfied (OR). Values accumulate per the action's
	/// declared kind. Allocation-free after compilation.
	/// </summary>
	public static class ActionEvaluator
	{
		/// <summary>
		/// Evaluates one action for the current tick and writes its runtime
		/// state. Returns the phase to dispatch, or null when the action is
		/// quiet (no Started/Performed/Canceled transition worth reporting).
		/// </summary>
		public static EActionPhase? Evaluate(
			RuntimeAction action,
			double time,
			float deltaTime)
		{
			bool wasActive = action.IsActive;

			bool anySetSatisfied = false;

			bool anyFired = false;

			float bestProgress = 0f;

			int valueDeviceHandle = -1;

			InputValue accumulated = ZeroOf(action.ExpectedValue);

			float maxMagnitude = 0f;

			for (int s = 0; s < action.Sets.Length; s++)
			{
				var set = action.Sets[s];

				bool setSatisfied = EvaluateSet(
					set,
					action,
					time,
					out bool setFired,
					out float setProgress);

				if (!setSatisfied)
				{
					continue;
				}

				anySetSatisfied = true;

				anyFired |= setFired;

				if (setProgress > bestProgress)
				{
					bestProgress = setProgress;
				}

				// The satisfied set contributes its value-source's value.

				var valueSource = set.Requirements[set.ResolvedValueSourceIndex];

				var value = valueSource.ReadValue(
					action.ExpectedValue,
					valueSource.Params.Threshold);

				Accumulate(
					action.ExpectedValue,
					ref accumulated,
					value,
					ref maxMagnitude);

				// Track the device driving the strongest contribution.

				var source = valueSource.Sources.Length > 0
					? valueSource.Sources[0]
					: null;

				if (source?.Device != null)
				{
					valueDeviceHandle = source.Device.Handle;
				}
			}

			// Write runtime state.

			action.IsActive = anySetSatisfied;

			action.Value = accumulated;

			action.Progress = bestProgress;

			action.DeviceHandle = valueDeviceHandle;

			action.StartedThisTick = anySetSatisfied && !wasActive;

			action.CanceledThisTick = !anySetSatisfied && wasActive;

			if (anySetSatisfied)
			{
				action.ActiveDuration += deltaTime;
			}
			else
			{
				action.ActiveDuration = 0f;
			}

			// Phase to dispatch.

			if (action.StartedThisTick)
			{
				return EActionPhase.Started;
			}

			if (action.CanceledThisTick)
			{
				return EActionPhase.Canceled;
			}

			if (anySetSatisfied && anyFired)
			{
				// Ongoing action with a fresh fire this tick (e.g. Hold
				// completing, DoubleTap firing inside a held set).

				return EActionPhase.Performed;
			}

			if (anySetSatisfied
				&& action.ExpectedValue != EInputValueKind.Button)
			{
				// Continuous analog actions report Performed while active.

				return EActionPhase.Performed;
			}

			return null;
		}

		private static bool EvaluateSet(
			RuntimeActivationSet set,
			RuntimeAction action,
			double time,
			out bool fired,
			out float progress)
		{
			fired = false;

			progress = 0f;

			var requirements = set.Requirements;

			if (requirements.Length == 0)
			{
				return false;
			}

			bool allActive = true;

			bool anyEdgeInSet = false;

			bool edgeFiredThisTick = false;

			for (int i = 0; i < requirements.Length; i++)
			{
				var requirement = requirements[i];

				bool isEdge = IsEdgeInteraction(requirement.Interaction);

				anyEdgeInSet |= isEdge;

				var result = EvaluateRequirement(
					requirement,
					action,
					time);

				if (!result.Active)
				{
					allActive = false;

					// Do not break: remaining requirements must still be
					// evaluated so their state machines advance (edge
					// tracking, hold timers) even when the set fails.
				}
				else
				{
					fired |= result.Fired;

					if (isEdge && result.Fired)
					{
						edgeFiredThisTick = true;
					}

					if (result.Progress > progress)
					{
						progress = result.Progress;
					}
				}
			}

			if (!allActive)
			{
				return false;
			}

			// Composition rule (§7.1): a set that mixes edge and state
			// requirements only satisfies on the tick an edge fires. A set of
			// pure state requirements (Continuous/Hold) satisfies every tick
			// all are active. This makes [A(Continuous), B(Press)] fire only
			// on B's edge while A is held — not on A's press alone.

			if (anyEdgeInSet)
			{
				return edgeFiredThisTick;
			}

			return true;
		}

		private static bool IsEdgeInteraction(EInputInteraction interaction)
		{
			switch (interaction)
			{
				case EInputInteraction.Press:
				case EInputInteraction.Release:
				case EInputInteraction.Tap:
				case EInputInteraction.DoubleTap:
				case EInputInteraction.Chord:
				case EInputInteraction.Sequence:
					return true;

				default:
					return false;
			}
		}

		private static InteractionResult EvaluateRequirement(
			RuntimeRequirement requirement,
			RuntimeAction action,
			double time)
		{
			// Cross-source interactions evaluate over member snapshots.

			if (requirement.Interaction == EInputInteraction.Chord)
			{
				return EvaluateChord(requirement, time);
			}

			if (requirement.Interaction == EInputInteraction.Sequence)
			{
				return EvaluateSequence(requirement, time);
			}

			// Single-source interactions over the (coerced, processed) value.

			var value = requirement.ReadValue(
				action.ExpectedValue,
				requirement.Params.Threshold);

			return requirement.Evaluator.Evaluate(
				ref requirement.State,
				value,
				time,
				requirement.Params);
		}

		private static InteractionResult EvaluateChord(
			RuntimeRequirement requirement,
			double time)
		{
			var sources = requirement.Sources;

			var p = requirement.Params;

			for (int i = 0; i < sources.Length; i++)
			{
				bool actuated = sources[i]
					.Read()
					.IsActuated(p.Threshold);

				requirement.MemberActuated[i] = actuated;

				bool was = requirement.MemberWasActuated[i];

				if (actuated && !was)
				{
					requirement.MemberRisingEdgeTime[i] = time;
				}

				requirement.MemberWasActuated[i] = actuated;
			}

			var chord = new ChordInteraction();

			return chord.Evaluate(
				ref requirement.State,
				requirement.MemberActuated,
				requirement.MemberRisingEdgeTime,
				time,
				p);
		}

		private static InteractionResult EvaluateSequence(
			RuntimeRequirement requirement,
			double time)
		{
			var sources = requirement.Sources;

			var p = requirement.Params;

			for (int i = 0; i < sources.Length; i++)
			{
				bool actuated = sources[i]
					.Read()
					.IsActuated(p.Threshold);

				bool was = requirement.MemberWasActuated[i];

				requirement.MemberPressedThisTick[i] = actuated && !was;

				requirement.MemberWasActuated[i] = actuated;
			}

			var sequence = new SequenceInteraction();

			return sequence.Evaluate(
				ref requirement.State,
				requirement.MemberPressedThisTick,
				sources.Length,
				time,
				p);
		}

		#region Accumulation (architecture §8)

		private static InputValue ZeroOf(EInputValueKind kind)
		{
			switch (kind)
			{
				case EInputValueKind.Button:
					return InputValue.FromButton(false);

				case EInputValueKind.Float:
					return InputValue.FromFloat(0f);

				case EInputValueKind.Vector2:
					return InputValue.FromVector2(Vector2.Zero);

				case EInputValueKind.Vector3:
					return InputValue.FromVector3(Vector3.Zero);

				default:
					return InputValue.None;
			}
		}

		private static void Accumulate(
			EInputValueKind kind,
			ref InputValue accumulated,
			in InputValue value,
			ref float maxMagnitude)
		{
			switch (kind)
			{
				case EInputValueKind.Button:
					// OR.

					if (value.AsButton())
					{
						accumulated = InputValue.FromButton(true);
					}

					break;

				case EInputValueKind.Float:
					// Max magnitude wins.

					float magnitude = value.Magnitude();

					if (magnitude > maxMagnitude)
					{
						maxMagnitude = magnitude;

						accumulated = value;
					}

					break;

				case EInputValueKind.Vector2:
					// Sum, clamped to 1.

					var sum2 = accumulated.AsVector2() + value.AsVector2();

					if (sum2.LengthSquared() > 1f)
					{
						sum2 = Vector2.Normalize(sum2);
					}

					accumulated = InputValue.FromVector2(sum2);

					break;

				case EInputValueKind.Vector3:
					var sum3 = accumulated.AsVector3() + value.AsVector3();

					if (sum3.LengthSquared() > 1f)
					{
						sum3 = Vector3.Normalize(sum3);
					}

					accumulated = InputValue.FromVector3(sum3);

					break;
			}
		}

		#endregion
	}
}
