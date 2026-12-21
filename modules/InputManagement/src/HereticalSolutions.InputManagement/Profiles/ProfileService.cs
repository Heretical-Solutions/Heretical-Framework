using System;
using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Loads, saves, clones and migrates profile DTOs, and applies context
	/// definitions to the context stack. Serialization itself is delegated
	/// to the framework's Persistence module — this service owns only the
	/// DTO graph and its integrity (the deep clone includes activation
	/// sets).
	/// </summary>
	public sealed class ProfileService
	{
		private readonly List<IProfileMigrator> migrators;

		public ProfileService()
		{
			migrators = new List<IProfileMigrator>();
		}

		/// <summary>Registers a migrator for an older save-format version.</summary>
		public void RegisterMigrator(IProfileMigrator migrator)
		{
			migrators.Add(migrator);
		}

		/// <summary>
		/// Brings a DTO to the current version by applying migrators in
		/// sequence. Throws when no migration path exists.
		/// </summary>
		public InputProfileDTO MigrateToCurrent(InputProfileDTO dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			int guard = 0;

			while (dto.Version != InputProfileDTO.CURRENT_VERSION)
			{
				if (++guard > 64)
				{
					throw new InvalidOperationException(
						"ProfileService: migration loop detected.");
				}

				bool stepped = false;

				for (int i = 0; i < migrators.Count; i++)
				{
					if (migrators[i].FromVersion == dto.Version)
					{
						dto = migrators[i].Migrate(dto);

						stepped = true;

						break;
					}
				}

				if (!stepped)
				{
					throw new InvalidOperationException(
						$"ProfileService: no migrator from version {dto.Version}.");
				}
			}

			return dto;
		}

		/// <summary>
		/// Deep-clones a profile, including activation sets, requirements,
		/// composites, processors and contexts. The clone gets a new id and
		/// is marked non-preset.
		/// </summary>
		public InputProfileDTO Clone(InputProfileDTO source)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			var clone = new InputProfileDTO
			{
				Version = source.Version,
				ProfileId = source.ProfileId + "_Clone",
				ProfileName = source.ProfileName + " (Copy)",
				Description = source.Description,
				PlatformTag = source.PlatformTag,
				IsPreset = false,
				LastModified = DateTime.UtcNow,
			};

			for (int i = 0; i < source.Actions.Count; i++)
			{
				clone.Actions.Add(CloneAction(source.Actions[i]));
			}

			for (int i = 0; i < source.Contexts.Count; i++)
			{
				clone.Contexts.Add(CloneContext(source.Contexts[i]));
			}

			return clone;
		}

		private static InputActionDTO CloneAction(InputActionDTO source)
		{
			var clone = new InputActionDTO
			{
				ActionId = source.ActionId,
				DisplayName = source.DisplayName,
				Category = source.Category,
				ExpectedValue = source.ExpectedValue,
				IsBuiltIn = source.IsBuiltIn,
			};

			for (int i = 0; i < source.Sets.Count; i++)
			{
				clone.Sets.Add(CloneSet(source.Sets[i]));
			}

			return clone;
		}

		private static ActivationSetDTO CloneSet(ActivationSetDTO source)
		{
			var clone = new ActivationSetDTO
			{
				DisplayName = source.DisplayName,
				ValueSourceIndex = source.ValueSourceIndex,
			};

			for (int i = 0; i < source.Requirements.Count; i++)
			{
				clone.Requirements.Add(CloneRequirement(source.Requirements[i]));
			}

			return clone;
		}

		private static RequirementDTO CloneRequirement(RequirementDTO source)
		{
			var clone = new RequirementDTO
			{
				SourcePath = source.SourcePath,
				Interaction = source.Interaction,
				Params = source.Params,
				Composite = source.Composite != null
					? CloneComposite(source.Composite)
					: null,
				Members = source.Members != null
					? new List<string>(source.Members)
					: null,
				Processors = source.Processors != null
					? new List<ProcessorDTO>(source.Processors)
					: null,
			};

			return clone;
		}

		private static CompositeDTO CloneComposite(CompositeDTO source)
		{
			var clone = new CompositeDTO
			{
				Kind = source.Kind,
				Parts = new Dictionary<string, string>(source.Parts),
			};

			return clone;
		}

		private static InputContextDTO CloneContext(InputContextDTO source)
		{
			return new InputContextDTO
			{
				ContextId = source.ContextId,
				DisplayName = source.DisplayName,
				Priority = source.Priority,
				EnabledActions = new List<string>(source.EnabledActions),
				DisabledActions = new List<string>(source.DisabledActions),
				ActivationActionId = source.ActivationActionId,
			};
		}
	}

	/// <summary>
	/// Migrates a profile DTO from one save-format version to the next.
	/// </summary>
	public interface IProfileMigrator
	{
		/// <summary>The version this migrator upgrades FROM.</summary>
		int FromVersion { get; }

		/// <summary>Returns the DTO at <see cref="FromVersion"/> + 1.</summary>
		InputProfileDTO Migrate(InputProfileDTO dto);
	}
}
