using System;
using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Compiles profile DTOs into the immutable runtime graph: resolves
	/// source paths to handles, builds processor chains, and allocates the
	/// pooled interaction states. Compilation is a setup-phase operation;
	/// evaluation afterwards allocates nothing.
	/// </summary>
	public static class BindingGraphCompiler
	{
		/// <summary>
		/// Compiles all actions of a profile into runtime actions, resolved
		/// against the current device registry.
		/// </summary>
		public static List<RuntimeAction> Compile(
			InputProfileDTO profile,
			DeviceRegistry registry)
		{
			var result = new List<RuntimeAction>(profile.Actions.Count);

			for (int i = 0; i < profile.Actions.Count; i++)
			{
				var action = CompileAction(
					profile.Actions[i],
					i);

				action.Resolve(registry);

				result.Add(action);
			}

			return result;
		}

		/// <summary>Compiles one action (used by rebind of a single action).</summary>
		public static RuntimeAction CompileAction(
			InputActionDTO dto,
			int handle)
		{
			var sets = new RuntimeActivationSet[dto.Sets.Count];

			for (int i = 0; i < dto.Sets.Count; i++)
			{
				sets[i] = CompileSet(dto.Sets[i]);
			}

			return new RuntimeAction
			{
				ActionId = dto.ActionId,
				Handle = handle,
				ExpectedValue = dto.ExpectedValue,
				Category = dto.Category,
				Sets = sets,
				Enabled = true,
				DeviceHandle = -1,
			};
		}

		private static RuntimeActivationSet CompileSet(ActivationSetDTO dto)
		{
			var requirements = new RuntimeRequirement[dto.Requirements.Count];

			for (int i = 0; i < dto.Requirements.Count; i++)
			{
				requirements[i] = CompileRequirement(dto.Requirements[i]);
			}

			return new RuntimeActivationSet
			{
				Requirements = requirements,
				ValueSourceIndex = dto.ValueSourceIndex,
			};
		}

		private static RuntimeRequirement CompileRequirement(RequirementDTO dto)
		{
			var requirement = new RuntimeRequirement
			{
				Interaction = dto.Interaction,
				Params = dto.Params,
				Processors = CompileProcessors(dto.Processors),
			};

			// Sources: members for Chord/Sequence, single source otherwise.

			if (dto.Interaction == EInputInteraction.Chord
				|| dto.Interaction == EInputInteraction.Sequence)
			{
				int memberCount = dto.Members?.Count ?? 0;

				requirement.Sources = new ResolvedSource[memberCount];

				for (int i = 0; i < memberCount; i++)
				{
					requirement.Sources[i] = new ResolvedSource(
						SourcePath.Parse(dto.Members[i]));
				}

				requirement.MemberActuated = new bool[memberCount];

				requirement.MemberPressedThisTick = new bool[memberCount];

				requirement.MemberRisingEdgeTime = new double[memberCount];

				requirement.MemberWasActuated = new bool[memberCount];
			}
			else if (dto.Composite != null)
			{
				requirement.Composite = CompileComposite(dto.Composite);

				requirement.Sources = new ResolvedSource[0];
			}
			else
			{
				requirement.Sources = new[]
				{
					new ResolvedSource(SourcePath.Parse(dto.SourcePath)),
				};
			}

			requirement.Evaluator = CreateEvaluator(dto.Interaction);

			requirement.State = default;

			requirement.State.Reset();

			return requirement;
		}

		private static RuntimeComposite CompileComposite(CompositeDTO dto)
		{
			var parts = new Dictionary<string, ResolvedSource>(dto.Parts.Count);

			foreach (var kvp in dto.Parts)
			{
				parts[kvp.Key] = new ResolvedSource(
					SourcePath.Parse(kvp.Value));
			}

			return new RuntimeComposite(dto.Kind, parts);
		}

		private static IInputProcessor[] CompileProcessors(
			List<ProcessorDTO> dtos)
		{
			if (dtos == null
				|| dtos.Count == 0)
			{
				return Array.Empty<IInputProcessor>();
			}

			var result = new IInputProcessor[dtos.Count];

			for (int i = 0; i < dtos.Count; i++)
			{
				result[i] = CompileProcessor(dtos[i]);
			}

			return result;
		}

		private static IInputProcessor CompileProcessor(ProcessorDTO dto)
		{
			switch (dto.Kind)
			{
				case "Deadzone":
					return new DeadzoneProcessor { Min = dto.X, Max = dto.Y };

				case "Sensitivity":
					return new SensitivityProcessor { X = dto.X, Y = dto.Y, Z = dto.Z };

				case "Invert":
					return new InvertProcessor { X = dto.InvertX, Y = dto.InvertY, Z = dto.InvertZ };

				case "Normalize":
					return new NormalizeProcessor();

				default:
					throw new ArgumentException(
						$"BindingGraphCompiler: unknown processor kind '{dto.Kind}'.");
			}
		}

		private static IInputInteraction CreateEvaluator(
			EInputInteraction interaction)
		{
			switch (interaction)
			{
				case EInputInteraction.Press:
					return new PressInteraction();

				case EInputInteraction.Release:
					return new ReleaseInteraction();

				case EInputInteraction.Hold:
					return new HoldInteraction();

				case EInputInteraction.Tap:
					return new TapInteraction();

				case EInputInteraction.DoubleTap:
					return new DoubleTapInteraction();

				case EInputInteraction.Continuous:
					return new ContinuousInteraction();

				// Chord/Sequence are driven by the set evaluator over member
				// snapshots, not by a single-source evaluator.

				case EInputInteraction.Chord:
				case EInputInteraction.Sequence:
					return null;

				default:
					throw new ArgumentException(
						$"BindingGraphCompiler: unknown interaction '{interaction}'.");
			}
		}
	}
}
