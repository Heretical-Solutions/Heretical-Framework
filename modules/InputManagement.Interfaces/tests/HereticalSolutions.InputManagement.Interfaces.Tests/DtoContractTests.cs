using System;
using System.Collections.Generic;

using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.DTOs;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the profile DTO graph: the factory helpers
	/// (<see cref="ActivationSetDTO.Of"/>, <see cref="CompositeDTO"/>,
	/// <see cref="ProcessorDTO"/>, <see cref="RequirementDTO.Of"/>), the
	/// profile lookup surface, and the action DTO constructors. The DTOs are
	/// plain data; the factories encode the composition rules the compiler
	/// consumes, so they are pinned here.
	/// </summary>
	[TestFixture]
	public sealed class DtoContractTests
	{
		[Test]
		public void ActivationSetOfCollectsRequirementsInOrder()
		{
			RequirementDTO first = RequirementDTO.Of("Gamepad.ButtonA", EInputInteraction.Press);
			RequirementDTO second = RequirementDTO.Of("Gamepad.ButtonB", EInputInteraction.Hold);

			ActivationSetDTO set = ActivationSetDTO.Of(first, second);

			Assert.That(set.Requirements.Count, Is.EqualTo(2));
			Assert.That(set.Requirements[0], Is.SameAs(first));
			Assert.That(set.Requirements[1], Is.SameAs(second));
			Assert.That(set.ValueSourceIndex, Is.EqualTo(-1));
			Assert.That(set.DisplayName, Is.Null);
		}

		[Test]
		public void RequirementOfDefaultsToPressAndDefaultParams()
		{
			RequirementDTO requirement = RequirementDTO.Of("Keyboard.KeySpace");

			Assert.That(requirement.SourcePath, Is.EqualTo("Keyboard.KeySpace"));
			Assert.That(requirement.Interaction, Is.EqualTo(EInputInteraction.Press));
			Assert.That(requirement.Composite, Is.Null);
			Assert.That(requirement.Members.Count, Is.EqualTo(0));
			Assert.That(
				requirement.Params.Threshold,
				Is.EqualTo(InputValue.DEFAULT_ACTUATION_THRESHOLD));
			Assert.That(requirement.Processors.Count, Is.EqualTo(0));
		}

		[Test]
		public void CompositeFactoriesPinKindAndParts()
		{
			CompositeDTO axis = CompositeDTO.Axis2D("Up", "Down", "Left", "Right");

			Assert.That(axis.Kind, Is.EqualTo(ECompositeKind.Axis2D));
			Assert.That(axis.Parts["Up"], Is.EqualTo("Up"));
			Assert.That(axis.Parts["Down"], Is.EqualTo("Down"));
			Assert.That(axis.Parts["Left"], Is.EqualTo("Left"));
			Assert.That(axis.Parts["Right"], Is.EqualTo("Right"));

			CompositeDTO buttonAxis = CompositeDTO.ButtonAxis("Negative", "Positive");

			Assert.That(buttonAxis.Kind, Is.EqualTo(ECompositeKind.ButtonAxis));
			Assert.That(buttonAxis.Parts["Negative"], Is.EqualTo("Negative"));
			Assert.That(buttonAxis.Parts["Positive"], Is.EqualTo("Positive"));

			CompositeDTO dualAxis = CompositeDTO.DualAxis("X", "Y");

			Assert.That(dualAxis.Kind, Is.EqualTo(ECompositeKind.DualAxis));
			Assert.That(dualAxis.Parts["X"], Is.EqualTo("X"));
			Assert.That(dualAxis.Parts["Y"], Is.EqualTo("Y"));
		}

		[Test]
		public void ProcessorFactoriesPinKindAndAxisParameters()
		{
			ProcessorDTO deadzone = ProcessorDTO.Deadzone(0.2f, 0.9f);

			Assert.That(deadzone.Kind, Is.EqualTo("Deadzone"));
			Assert.That(deadzone.X, Is.EqualTo(0.2f));
			Assert.That(deadzone.Y, Is.EqualTo(0.9f));

			ProcessorDTO deadzoneDefault = ProcessorDTO.Deadzone(0.25f);

			Assert.That(deadzoneDefault.X, Is.EqualTo(0.25f));
			Assert.That(deadzoneDefault.Y, Is.EqualTo(1f));

			ProcessorDTO sensitivity = ProcessorDTO.Sensitivity(2f);

			Assert.That(sensitivity.Kind, Is.EqualTo("Sensitivity"));
			Assert.That(sensitivity.X, Is.EqualTo(2f));
			Assert.That(sensitivity.Y, Is.EqualTo(2f));
			Assert.That(sensitivity.Z, Is.EqualTo(2f));

			ProcessorDTO invert = ProcessorDTO.Invert(x: true, y: false);

			Assert.That(invert.Kind, Is.EqualTo("Invert"));
			Assert.That(invert.InvertX, Is.True);
			Assert.That(invert.InvertY, Is.False);
			Assert.That(invert.InvertZ, Is.True);

			ProcessorDTO normalize = ProcessorDTO.Normalize();

			Assert.That(normalize.Kind, Is.EqualTo("Normalize"));
		}

		[Test]
		public void ProfileLookupAndVersionContract()
		{
			InputProfileDTO profile = new InputProfileDTO
			{
				ProfileId = "test-profile",
				ProfileName = "Test Profile",
			};

			Assert.That(InputProfileDTO.CURRENT_VERSION, Is.EqualTo(1));
			Assert.That(profile.Version, Is.EqualTo(InputProfileDTO.CURRENT_VERSION));
			Assert.That(profile.IsPreset, Is.False);
			Assert.That(profile.Actions.Count, Is.EqualTo(0));
			Assert.That(profile.Contexts.Count, Is.EqualTo(0));

			InputActionDTO action = new InputActionDTO("Jump", EInputValueKind.Button);

			profile.Actions.Add(action);

			Assert.That(profile.FindAction("Jump"), Is.SameAs(action));
			Assert.That(profile.FindAction("Missing"), Is.Null);
		}

		[Test]
		public void ActionDtoConstructorsInitializeTheirSurface()
		{
			InputActionDTO empty = new InputActionDTO();

			Assert.That(empty.ActionId, Is.Null);
			Assert.That(empty.Sets.Count, Is.EqualTo(0));
			Assert.That(empty.IsBuiltIn, Is.False);

			InputActionDTO action = new InputActionDTO(
				"Sprint",
				EInputValueKind.Button,
				"Sprint Fast");

			Assert.That(action.ActionId, Is.EqualTo("Sprint"));
			Assert.That(action.ExpectedValue, Is.EqualTo(EInputValueKind.Button));
			Assert.That(action.DisplayName, Is.EqualTo("Sprint Fast"));

			InputActionDTO defaulted = new InputActionDTO("Jump", EInputValueKind.Vector2);

			Assert.That(defaulted.DisplayName, Is.EqualTo("Jump"));
		}
	}
}