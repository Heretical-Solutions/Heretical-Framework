using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable requirement: one input source (or composite), the
	/// interaction it must satisfy, and its processing chain. Requirements
	/// inside one activation set combine with AND; sets combine with OR.
	/// </summary>
	[Serializable]
	public sealed class RequirementDTO
	{
		/// <summary>
		/// Source path in the grammar <c>[device-class | device-id :] source-id</c>:
		/// <c>"KeyW"</c> (any device), <c>"gamepad:ButtonSouth"</c> (any
		/// gamepad-class device), <c>"sdl-pad-3:ButtonSouth"</c> (one specific
		/// device). Null/empty when <see cref="Composite"/> is set.
		/// </summary>
		public string SourcePath;

		/// <summary>How the input must be triggered.</summary>
		public EInputInteraction Interaction;

		/// <summary>Optional composite replacing <see cref="SourcePath"/>.</summary>
		public CompositeDTO Composite;

		/// <summary>
		/// Member source paths for <see cref="EInputInteraction.Chord"/> and
		/// <see cref="EInputInteraction.Sequence"/> (ordered for sequences).
		/// Empty for single-source interactions.
		/// </summary>
		public List<string> Members = new List<string>();

		/// <summary>Interaction tuning parameters.</summary>
		public InteractionParams Params = InteractionParams.Default;

		/// <summary>Ordered processing chain applied after value coercion.</summary>
		public List<ProcessorDTO> Processors = new List<ProcessorDTO>();

		/// <summary>Simple single-source requirement factory.</summary>
		public static RequirementDTO Of(
			string sourcePath,
			EInputInteraction interaction = EInputInteraction.Press)
		{
			return new RequirementDTO
			{
				SourcePath = sourcePath,
				Interaction = interaction,
			};
		}
	}
}
