using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 5: profile round-trip — clone preserves the full graph
	/// (including activation sets, fixing V1's data-loss), and migration.
	/// </summary>
	public class ProfileRoundTripTests
	{
		private ProfileService service;

		[SetUp]
		public void SetUp()
		{
			service = new ProfileService();
		}

		private static InputProfileDTO BuildRichProfile()
		{
			var profile = new InputProfileDTO
			{
				ProfileId = "rich",
				ProfileName = "Rich Profile",
				Description = "has everything",
				PlatformTag = "desktop",
				IsPreset = true,
			};

			var move = new InputActionDTO("move", EInputValueKind.Vector2, "Move")
			{
				Category = "Movement",
			};

			move.Sets.Add(new ActivationSetDTO
			{
				DisplayName = "WASD",
				ValueSourceIndex = 0,
				Requirements =
				{
					new RequirementDTO
					{
						Interaction = EInputInteraction.Continuous,
						Composite = CompositeDTO.Axis2D(
							"KeyW", "KeyS", "KeyA", "KeyD"),
						Processors =
						{
							ProcessorDTO.Deadzone(0.1f),
							ProcessorDTO.Normalize(),
						},
					},
				},
			});

			profile.Actions.Add(move);

			var combo = new InputActionDTO("combo", EInputValueKind.Button, "Combo");

			combo.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("KeyA", EInputInteraction.Continuous),
				RequirementDTO.Of("KeyB", EInputInteraction.Press)));

			profile.Actions.Add(combo);

			profile.Contexts.Add(new InputContextDTO
			{
				ContextId = "menu",
				Priority = 100,
				DisabledActions = { "move", "combo" },
			});

			return profile;
		}

		[Test]
		public void Clone_PreservesActivationSets()
		{
			var source = BuildRichProfile();

			var clone = service.Clone(source);

			Assert.AreEqual(source.Actions.Count, clone.Actions.Count);

			var moveClone = clone.FindAction("move");

			Assert.IsNotNull(moveClone);

			Assert.AreEqual(1, moveClone.Sets.Count);

			Assert.AreEqual(
				1,
				moveClone.Sets[0].Requirements.Count);

			Assert.IsNotNull(
				moveClone.Sets[0].Requirements[0].Composite);

			Assert.AreEqual(
				4,
				moveClone.Sets[0].Requirements[0].Composite.Parts.Count);
		}

		[Test]
		public void Clone_IsDeep_NotAliased()
		{
			var source = BuildRichProfile();

			var clone = service.Clone(source);

			// Mutate the clone; the source must not change.

			clone.FindAction("combo")
				.Sets[0]
				.Requirements
				.Add(RequirementDTO.Of("KeyC", EInputInteraction.Press));

			Assert.AreEqual(
				2,
				source.FindAction("combo").Sets[0].Requirements.Count);

			Assert.AreEqual(
				3,
				clone.FindAction("combo").Sets[0].Requirements.Count);
		}

		[Test]
		public void Clone_NewIdAndNotPreset()
		{
			var source = BuildRichProfile();

			var clone = service.Clone(source);

			Assert.AreNotEqual(source.ProfileId, clone.ProfileId);

			Assert.IsFalse(clone.IsPreset);
		}

		[Test]
		public void Migrate_NoPath_Throws()
		{
			var dto = new InputProfileDTO { Version = 99 };

			Assert.Throws<System.InvalidOperationException>(
				() => service.MigrateToCurrent(dto));
		}

		[Test]
		public void Migrate_CurrentVersion_PassesThrough()
		{
			var dto = new InputProfileDTO
			{
				Version = InputProfileDTO.CURRENT_VERSION,
			};

			var result = service.MigrateToCurrent(dto);

			Assert.AreSame(dto, result);
		}

		[Test]
		public void Presets_Loadable()
		{
			var kbm = InputProfilePresets.Create(
				InputProfilePresets.KBM_WASD);

			Assert.IsNotNull(kbm);

			Assert.IsTrue(kbm.IsPreset);

			Assert.GreaterOrEqual(kbm.Actions.Count, 3);

			var pad = InputProfilePresets.Create(
				InputProfilePresets.GAMEPAD_STANDARD);

			Assert.IsNotNull(pad);

			Assert.IsNotNull(pad.FindAction("move"));

			Assert.IsNull(InputProfilePresets.Create("nonexistent"));
		}
	}
}
