using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Serialization;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Serialization
{
	/// <summary>
	/// Round-trips of the retargeting config DTOs through
	/// <see cref="RetargetingSerializer"/>: DTO-level, JSON and YAML,
	/// plus a golden JSON string and malformed-input handling.
	/// </summary>
	[TestFixture]
	public class RetargetingSerializerTests
	{
		#region Golden

		// Pinned serializer output: catches accidental format drift
		// (field renames, re-ordering, float formatting changes).
		private const string EXPECTED_TINY_PROFILE_JSON =
			"{\"Name\":\"tiny\",\"SourceSkeletonFingerprint\":\"src\",\"TargetSkeletonFingerprint\":\"tgt\",\"Entries\":[{\"SourceBoneId\":\"hips\",\"TargetBoneId\":\"pelvis\",\"Confidence\":\"Manual\",\"Weight\":1}],\"RootMotion\":{\"Mode\":\"Keep\",\"HorizontalScale\":1,\"VerticalScale\":1},\"HipTranslationScale\":1,\"OverrideHipScale\":false,\"ChainMappings\":[],\"SourceAlignmentKeys\":[],\"SourceAlignmentValues\":[],\"TargetAlignmentKeys\":[],\"TargetAlignmentValues\":[]}";

		[Test]
		public void TinyProfile_Json_MatchesGoldenString()
		{
			var profile = new BoneMappingProfile
			{
				Name = "tiny",
				SourceSkeletonFingerprint = "src",
				TargetSkeletonFingerprint = "tgt",
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "hips",
						TargetBoneId = "pelvis",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f,
					},
				},
			};

			string json = RetargetingSerializer.ToJson(profile);

			Assert.AreEqual(EXPECTED_TINY_PROFILE_JSON, json);
		}

		#endregion

		#region Mapping profile

		/// <summary>
		/// A fully populated profile: entries at every confidence,
		/// alignment rotations on both sides, two chain mappings (one
		/// with explicit weights, one uniform), non-default root motion.
		/// </summary>
		public static BoneMappingProfile BuildFullProfile()
		{
			return new BoneMappingProfile
			{
				Name = "Full profile",
				SourceSkeletonFingerprint = "0123456789abcdef",
				TargetSkeletonFingerprint = "fedcba9876543210",
				Entries = new[]
				{
					new BoneMappingEntry
					{
						SourceBoneId = "hips",
						TargetBoneId = "pelvis",
						Confidence = EMappingConfidence.Manual,
						Weight = 1f,
					},
					new BoneMappingEntry
					{
						SourceBoneId = "spine",
						TargetBoneId = "chest",
						Confidence = EMappingConfidence.High,
						Weight = 0.75f,
					},
					new BoneMappingEntry
					{
						SourceBoneId = "neck",
						TargetBoneId = "neck",
						Confidence = EMappingConfidence.Medium,
						Weight = 0.5f,
					},
					new BoneMappingEntry
					{
						SourceBoneId = "head",
						TargetBoneId = "head",
						Confidence = EMappingConfidence.Low,
						Weight = 0.25f,
					},
					new BoneMappingEntry
					{
						SourceBoneId = "tail",
						TargetBoneId = null,
						Confidence = EMappingConfidence.Unmapped,
						Weight = 0f,
					},
				},
				RootMotion = new RootMotionSettings
				{
					Mode = ERootMotionMode.ExtractToRoot,
					HorizontalScale = 0.8f,
					VerticalScale = 1.2f,
				},
				HipTranslationScale = 1.5f,
				OverrideHipScale = true,
				ChainMappings = new[]
				{
					new ChainMapping
					{
						SourceChainBoneIds = new[] { "neck", "head" },
						TargetChainBoneIds = new[] { "neck1", "neck2", "head" },
						IntermediateWeights = new[] { 0.3f, 0.7f },
						Solver = EChainSolver.Dls,
					},
					new ChainMapping
					{
						SourceChainBoneIds = new[] { "shoulder", "wrist" },
						TargetChainBoneIds = new[] { "upper", "lower", "wrist" },
						IntermediateWeights = null,
						Solver = EChainSolver.Auto,
					},
				},
				SourceAlignmentRotations =
					new Dictionary<string, Quaternion>(System.StringComparer.Ordinal)
					{
						{
							"hips",
							new Quaternion(0f, 0.7071068f, 0f, 0.7071068f)
						},
						{
							"spine",
							new Quaternion(0.1f, 0.2f, 0.3f, 0.9f)
						},
					},
				TargetAlignmentRotations =
					new Dictionary<string, Quaternion>(System.StringComparer.Ordinal)
					{
						{
							"pelvis",
							new Quaternion(0f, 0f, 0.7071068f, 0.7071068f)
						},
					},
			};
		}

		[Test]
		public void Profile_Dto_RoundTrips()
		{
			BoneMappingProfile profile = BuildFullProfile();

			BoneMappingProfile roundTripped =
				RetargetingSerializer.FromDto(
					RetargetingSerializer.ToDto(profile));

			AssertProfileEquals(profile, roundTripped);
		}

		[Test]
		public void Profile_Json_RoundTrips()
		{
			BoneMappingProfile profile = BuildFullProfile();

			string json = RetargetingSerializer.ToJson(profile);

			bool succeeded = RetargetingSerializer.TryFromJson(
				json,
				out BoneMappingProfile roundTripped);

			Assert.IsTrue(succeeded);

			AssertProfileEquals(profile, roundTripped);
		}

		[Test]
		public void Profile_Yaml_RoundTrips()
		{
			BoneMappingProfile profile = BuildFullProfile();

			string yaml = RetargetingSerializer.ToYaml(profile);

			bool succeeded = RetargetingSerializer.TryFromYaml(
				yaml,
				out BoneMappingProfile roundTripped);

			Assert.IsTrue(succeeded);

			AssertProfileEquals(profile, roundTripped);
		}

		[Test]
		public void ProfileDto_PacksAlignmentRotationsAsParallelArrays()
		{
			// Spot-check the documented parallel-array layout (keys
			// index-aligned with stride-4 packed quaternions).
			var profile = new BoneMappingProfile
			{
				SourceAlignmentRotations =
					new Dictionary<string, Quaternion>
					{
						{ "hips", new Quaternion(1f, 2f, 3f, 4f) },
						{ "spine", new Quaternion(5f, 6f, 7f, 8f) },
					},
			};

			BoneMappingProfileDto dto = RetargetingSerializer.ToDto(profile);

			Assert.AreEqual(new[] { "hips", "spine" }, dto.SourceAlignmentKeys);
			Assert.AreEqual(
				new[] { 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f },
				dto.SourceAlignmentValues);

			// An empty dictionary crosses as empty arrays (not null).
			Assert.IsNotNull(dto.TargetAlignmentKeys);
			Assert.AreEqual(0, dto.TargetAlignmentKeys.Length);
			Assert.AreEqual(0, dto.TargetAlignmentValues.Length);
		}

		#endregion

		#region Layers

		public static BoneLayerSet BuildLayerSet()
		{
			return new BoneLayerSet
			{
				Layers = new[]
				{
					new BoneLayer
					{
						Name = "LeftArm",
						BoneIds = new[] { "l_shoulder", "l_arm" },
						Weight = 0.8f,
						IncludeDescendants = true,
					},
					new BoneLayer
					{
						Name = "Empty",
						BoneIds = null,
						Weight = 1f,
						IncludeDescendants = false,
					},
				},
			};
		}

		[Test]
		public void LayerSet_Json_RoundTrips()
		{
			BoneLayerSet set = BuildLayerSet();

			string json = RetargetingSerializer.ToJson(set);

			bool succeeded = RetargetingSerializer.TryFromJson(
				json,
				out BoneLayerSet roundTripped);

			Assert.IsTrue(succeeded);

			AssertLayerSetEquals(set, roundTripped);
		}

		[Test]
		public void LayerSet_Yaml_RoundTrips()
		{
			BoneLayerSet set = BuildLayerSet();

			string yaml = RetargetingSerializer.ToYaml(set);

			bool succeeded = RetargetingSerializer.TryFromYaml(
				yaml,
				out BoneLayerSet roundTripped);

			Assert.IsTrue(succeeded);

			AssertLayerSetEquals(set, roundTripped);
		}

		#endregion

		#region Locators

		public static LocatorSet BuildLocatorSet()
		{
			return new LocatorSet
			{
				Name = "Weapon locators",
				Definitions = new[]
				{
					// Static (world-fixed).
					new LocatorDefinition
					{
						Id = "ShoulderPocket",
						BoneId = null,
						LocalOffset = new Vector3(1f, 2f, 3f),
						LocalRotationOffset = Quaternion.Identity,
						IsDynamic = false,
					},
					// Dynamic (host-driven per frame).
					new LocatorDefinition
					{
						Id = "Grip",
						BoneId = null,
						IsDynamic = true,
					},
					// Bone-attached.
					new LocatorDefinition
					{
						Id = "Muzzle",
						BoneId = "hand",
						LocalOffset = new Vector3(0f, -0.25f, 0.5f),
						LocalRotationOffset =
							new Quaternion(0f, 0.7071068f, 0f, 0.7071068f),
						IsDynamic = false,
					},
				},
			};
		}

		[Test]
		public void LocatorSet_Json_RoundTrips()
		{
			LocatorSet set = BuildLocatorSet();

			string json = RetargetingSerializer.ToJson(set);

			bool succeeded = RetargetingSerializer.TryFromJson(
				json,
				out LocatorSet roundTripped);

			Assert.IsTrue(succeeded);

			AssertLocatorSetEquals(set, roundTripped);
		}

		[Test]
		public void LocatorSet_Yaml_RoundTrips()
		{
			LocatorSet set = BuildLocatorSet();

			string yaml = RetargetingSerializer.ToYaml(set);

			bool succeeded = RetargetingSerializer.TryFromYaml(
				yaml,
				out LocatorSet roundTripped);

			Assert.IsTrue(succeeded);

			AssertLocatorSetEquals(set, roundTripped);
		}

		#endregion

		#region Pass config set

		/// <summary>One config of each supported kind.</summary>
		public static object[] BuildPassConfigs()
		{
			return new object[]
			{
				new FkTransferPassConfig
				{
					TransferRotations = false,
					TransferHipsTranslation = true,
				},
				new LayerMaskConfig
				{
					Layer = new BoneLayer
					{
						Name = "Legs",
						BoneIds = new[] { "l_thigh", "r_thigh" },
						Weight = 0.9f,
						IncludeDescendants = true,
					},
					Mode = ELayerMode.ExcludeLayer,
					Weight = 0.6f,
					Reference = EReferenceSource.SourceTrack,
				},
				new LocatorCorrectionConfig
				{
					Locators = BuildLocatorSet(),
					SourceTrackingLocatorId = "Grip",
					TargetLocatorId = "ShoulderPocket",
					EffectorBoneId = "hand",
					ChainBoneIds = new[] { "upper", "lower", "hand" },
					Solver = EChainSolver.Fabrik,
					PolePosition = new Vector3(1f, 2f, 3f),
					Start = 0.5f,
					End = 1.25f,
					Blend = 0.2f,
					MatchRotation = true,
				},
				new GripAlignmentConfig
				{
					Locators = BuildLocatorSet(),
					StockLocatorId = "Stock",
					GripLocatorId = "Grip",
					ForeGripLocatorId = "ForeGrip",
					ShoulderPocketLocatorId = "ShoulderPocket",
					AlignWeaponToShoulder = false,
					WeaponForwardAxis = new Vector3(0f, 0f, -1f),
					WeaponUpAxis = Vector3.UnitY,
					RightArmChainBoneIds = new[] { "r_upper", "r_lower", "r_hand" },
					LeftArmChainBoneIds = null,
					RightArmSolver = EChainSolver.TwoBone,
					LeftArmSolver = EChainSolver.Ccd,
					RightArmPole = new Vector3(0f, -1f, 0f),
					LeftArmPole = null,
					AlignRightHand = true,
					AlignLeftHand = false,
					RotationWeight = 0.35f,
					Start = 0.1f,
					End = 2.5f,
					Blend = 0.05f,
					ShoulderAssist = 0.7f,
				},
				new FootPlantPassConfig
				{
					Feet = new[]
					{
						new FootPlantConfig
						{
							FootId = "LeftFoot",
							SourceFootBoneId = "l_foot",
							ChainBoneIds = new[] { "l_thigh", "l_calf", "l_foot" },
							Solver = EChainSolver.GradientDescent,
							PolePosition = new Vector3(0f, 0f, 1f),
						},
						new FootPlantConfig
						{
							FootId = "RightFoot",
							SourceFootBoneId = "r_foot",
							ChainBoneIds = new[] { "r_thigh", "r_calf", "r_foot" },
							Solver = EChainSolver.Auto,
							PolePosition = null,
						},
					},
					GroundHeight = 0.01f,
					ContactHeightThreshold = 0.06f,
					ContactVelocityThreshold = 0.4f,
					PlantBlend = 0.15f,
					ScaleStride = false,
				},
				new CurveBuildPassConfig
				{
					FrameRateOverride = 60f,
					ReductionTolerance = 0.001f,
					IkCriticalTargetIds = new[] { "hand", "foot" },
					IkCriticalReductionTolerance = 0.0001f,
				},
				new TwistBoneFollowPassConfig
				{
					DefaultFollowWeight = 0.4f,
					FollowWeightByBoneId =
						new Dictionary<string, float>(System.StringComparer.Ordinal)
						{
							{ "twist_upper", 0.9f },
							{ "twist_lower", 0.1f },
						},
				},
			};
		}

		[Test]
		public void PassConfigSet_Json_RoundTrips()
		{
			object[] configs = BuildPassConfigs();

			PassConfigSetDto dto =
				RetargetingSerializer.ToDto("Bake passes", configs);

			string json = RetargetingSerializer.ToJson(dto);

			bool succeeded = RetargetingSerializer.TryFromJson(
				json,
				out PassConfigSetDto roundTrippedDto);

			Assert.IsTrue(succeeded);

			object[] roundTripped =
				RetargetingSerializer.FromDto(roundTrippedDto);

			AssertPassConfigsEqual(configs, roundTripped);

			// Re-serializing the reconstructed configs reproduces the
			// exact wire payload.
			Assert.AreEqual(
				json,
				RetargetingSerializer.ToJson(
					RetargetingSerializer.ToDto("Bake passes", roundTripped)));
		}

		[Test]
		public void PassConfigSet_Yaml_RoundTrips()
		{
			object[] configs = BuildPassConfigs();

			string yaml = RetargetingSerializer.ToYaml(
				RetargetingSerializer.ToDto("Bake passes", configs));

			bool succeeded = RetargetingSerializer.TryFromYaml(
				yaml,
				out PassConfigSetDto roundTrippedDto);

			Assert.IsTrue(succeeded);

			object[] roundTripped =
				RetargetingSerializer.FromDto(roundTrippedDto);

			AssertPassConfigsEqual(configs, roundTripped);

			Assert.AreEqual(
				yaml,
				RetargetingSerializer.ToYaml(
					RetargetingSerializer.ToDto("Bake passes", roundTripped)));
		}

		[Test]
		public void PassConfigSet_UnknownKind_FromEnvelopeThrows()
		{
			var dto = new PassConfigDto { Kind = "Teleport" };

			Assert.Throws<System.FormatException>(
				() => RetargetingSerializer.FromEnvelope(dto));
		}

		[Test]
		public void PassConfigSet_MissingPayload_FromEnvelopeThrows()
		{
			var dto = new PassConfigDto { Kind = "FkTransfer" };

			Assert.Throws<System.FormatException>(
				() => RetargetingSerializer.FromEnvelope(dto));
		}

		#endregion

		#region Malformed input

		[Test]
		public void Json_MalformedProfile_TryFromJsonReturnsFalse()
		{
			Assert.IsFalse(RetargetingSerializer.TryFromJson(
				"{ \"Name\": \"broken\"",
				out BoneMappingProfile profile));

			Assert.IsNull(profile);
		}

		[Test]
		public void Json_UnknownEnumTag_TryFromJsonReturnsFalse()
		{
			Assert.IsFalse(RetargetingSerializer.TryFromJson(
				"{ \"Entries\": [{ \"SourceBoneId\": \"a\", \"TargetBoneId\": \"b\", \"Confidence\": \"Bogus\", \"Weight\": 1 }] }",
				out BoneMappingProfile profile));

			Assert.IsNull(profile);
		}

		[Test]
		public void Json_MismatchedAlignmentArrays_TryFromJsonReturnsFalse()
		{
			// Two keys but a single packed quaternion: stride violation.
			Assert.IsFalse(RetargetingSerializer.TryFromJson(
				"{ \"SourceAlignmentKeys\": [\"a\", \"b\"], \"SourceAlignmentValues\": [0, 0, 0, 1] }",
				out BoneMappingProfile profile));

			Assert.IsNull(profile);
		}

		[Test]
		public void Json_NullText_TryFromJsonReturnsFalse()
		{
			Assert.IsFalse(RetargetingSerializer.TryFromJson(
				null,
				out BoneMappingProfile profile));

			Assert.IsNull(profile);
		}

		[Test]
		public void Yaml_MalformedLocatorSet_TryFromYamlReturnsFalse()
		{
			Assert.IsFalse(RetargetingSerializer.TryFromYaml(
				"Definitions: [ { Id: \"unclosed\"",
				out LocatorSet locatorSet));

			Assert.IsNull(locatorSet);
		}

		#endregion

		#region Assertions

		public static void AssertProfileEquals(
			BoneMappingProfile expected,
			BoneMappingProfile actual)
		{
			Assert.AreEqual(expected.Name, actual.Name, "Name");
			Assert.AreEqual(
				expected.SourceSkeletonFingerprint,
				actual.SourceSkeletonFingerprint,
				"SourceSkeletonFingerprint");
			Assert.AreEqual(
				expected.TargetSkeletonFingerprint,
				actual.TargetSkeletonFingerprint,
				"TargetSkeletonFingerprint");

			Assert.AreEqual(
				expected.Entries.Length, actual.Entries.Length, "Entry count");

			for (int i = 0; i < expected.Entries.Length; i++)
			{
				BoneMappingEntry e = expected.Entries[i];
				BoneMappingEntry a = actual.Entries[i];

				Assert.AreEqual(e.SourceBoneId, a.SourceBoneId,
					$"Entry {i} source");
				Assert.AreEqual(e.TargetBoneId, a.TargetBoneId,
					$"Entry {i} target");
				Assert.AreEqual(e.Confidence, a.Confidence,
					$"Entry {i} confidence");
				Assert.AreEqual(e.Weight, a.Weight,
					$"Entry {i} weight");
			}

			Assert.AreEqual(expected.RootMotion.Mode, actual.RootMotion.Mode,
				"Root motion mode");
			Assert.AreEqual(
				expected.RootMotion.HorizontalScale,
				actual.RootMotion.HorizontalScale,
				"Horizontal scale");
			Assert.AreEqual(
				expected.RootMotion.VerticalScale,
				actual.RootMotion.VerticalScale,
				"Vertical scale");

			Assert.AreEqual(expected.HipTranslationScale,
				actual.HipTranslationScale, "Hip scale");
			Assert.AreEqual(expected.OverrideHipScale,
				actual.OverrideHipScale, "Hip scale override");

			Assert.AreEqual(expected.ChainMappings.Length,
				actual.ChainMappings.Length, "Chain count");

			for (int i = 0; i < expected.ChainMappings.Length; i++)
			{
				ChainMapping e = expected.ChainMappings[i];
				ChainMapping a = actual.ChainMappings[i];

				Assert.AreEqual(e.SourceChainBoneIds, a.SourceChainBoneIds,
					$"Chain {i} source ids");
				Assert.AreEqual(e.TargetChainBoneIds, a.TargetChainBoneIds,
					$"Chain {i} target ids");
				Assert.AreEqual(e.IntermediateWeights, a.IntermediateWeights,
					$"Chain {i} weights");
				Assert.AreEqual(e.Solver, a.Solver, $"Chain {i} solver");
			}

			AssertAlignmentEquals(
				expected.SourceAlignmentRotations,
				actual.SourceAlignmentRotations,
				"Source alignments");
			AssertAlignmentEquals(
				expected.TargetAlignmentRotations,
				actual.TargetAlignmentRotations,
				"Target alignments");
		}

		private static void AssertAlignmentEquals(
			Dictionary<string, Quaternion> expected,
			Dictionary<string, Quaternion> actual,
			string message)
		{
			Assert.AreEqual(expected.Count, actual.Count, message + " count");

			foreach (KeyValuePair<string, Quaternion> pair in expected)
			{
				Assert.IsTrue(
					actual.TryGetValue(pair.Key, out Quaternion value),
					$"{message}: key '{pair.Key}' present");

				Assert.AreEqual(pair.Value, value,
					$"{message}: '{pair.Key}' value");
			}
		}

		public static void AssertLayerSetEquals(
			BoneLayerSet expected,
			BoneLayerSet actual)
		{
			Assert.AreEqual(
				expected.Layers.Length, actual.Layers.Length, "Layer count");

			for (int i = 0; i < expected.Layers.Length; i++)
			{
				BoneLayer e = expected.Layers[i];
				BoneLayer a = actual.Layers[i];

				Assert.AreEqual(e.Name, a.Name, $"Layer {i} name");
				Assert.AreEqual(e.BoneIds, a.BoneIds, $"Layer {i} bone ids");
				Assert.AreEqual(e.Weight, a.Weight, $"Layer {i} weight");
				Assert.AreEqual(e.IncludeDescendants, a.IncludeDescendants,
					$"Layer {i} descendants");
			}
		}

		public static void AssertLocatorSetEquals(
			LocatorSet expected,
			LocatorSet actual)
		{
			Assert.AreEqual(expected.Name, actual.Name, "Set name");
			Assert.AreEqual(expected.Definitions.Length,
				actual.Definitions.Length, "Definition count");

			for (int i = 0; i < expected.Definitions.Length; i++)
			{
				LocatorDefinition e = expected.Definitions[i];
				LocatorDefinition a = actual.Definitions[i];

				Assert.AreEqual(e.Id, a.Id, $"Definition {i} id");
				Assert.AreEqual(e.BoneId, a.BoneId, $"Definition {i} bone");
				Assert.AreEqual(e.LocalOffset, a.LocalOffset,
					$"Definition {i} offset");
				Assert.AreEqual(e.LocalRotationOffset, a.LocalRotationOffset,
					$"Definition {i} rotation");
				Assert.AreEqual(e.IsDynamic, a.IsDynamic,
					$"Definition {i} dynamic");
			}
		}

		public static void AssertPassConfigsEqual(
			object[] expected,
			object[] actual)
		{
			Assert.AreEqual(expected.Length, actual.Length, "Config count");

			for (int i = 0; i < expected.Length; i++)
			{
				Assert.AreEqual(expected[i].GetType(), actual[i].GetType(),
					$"Config {i} runtime type");
			}

			var fk = (FkTransferPassConfig)expected[0];
			var fkA = (FkTransferPassConfig)actual[0];
			Assert.AreEqual(fk.TransferRotations, fkA.TransferRotations);
			Assert.AreEqual(fk.TransferHipsTranslation,
				fkA.TransferHipsTranslation);

			var lm = (LayerMaskConfig)expected[1];
			var lmA = (LayerMaskConfig)actual[1];
			Assert.AreEqual(lm.Layer.Name, lmA.Layer.Name);
			Assert.AreEqual(lm.Layer.BoneIds, lmA.Layer.BoneIds);
			Assert.AreEqual(lm.Layer.Weight, lmA.Layer.Weight);
			Assert.AreEqual(lm.Layer.IncludeDescendants,
				lmA.Layer.IncludeDescendants);
			Assert.AreEqual(lm.Mode, lmA.Mode);
			Assert.AreEqual(lm.Weight, lmA.Weight);
			Assert.AreEqual(lm.Reference, lmA.Reference);

			var lc = (LocatorCorrectionConfig)expected[2];
			var lcA = (LocatorCorrectionConfig)actual[2];
			AssertLocatorSetEquals(lc.Locators, lcA.Locators);
			Assert.AreEqual(lc.SourceTrackingLocatorId,
				lcA.SourceTrackingLocatorId);
			Assert.AreEqual(lc.TargetLocatorId, lcA.TargetLocatorId);
			Assert.AreEqual(lc.EffectorBoneId, lcA.EffectorBoneId);
			Assert.AreEqual(lc.ChainBoneIds, lcA.ChainBoneIds);
			Assert.AreEqual(lc.Solver, lcA.Solver);
			Assert.AreEqual(lc.PolePosition, lcA.PolePosition);
			Assert.AreEqual(lc.Start, lcA.Start);
			Assert.AreEqual(lc.End, lcA.End);
			Assert.AreEqual(lc.Blend, lcA.Blend);
			Assert.AreEqual(lc.MatchRotation, lcA.MatchRotation);

			var ga = (GripAlignmentConfig)expected[3];
			var gaA = (GripAlignmentConfig)actual[3];
			AssertLocatorSetEquals(ga.Locators, gaA.Locators);
			Assert.AreEqual(ga.StockLocatorId, gaA.StockLocatorId);
			Assert.AreEqual(ga.GripLocatorId, gaA.GripLocatorId);
			Assert.AreEqual(ga.ForeGripLocatorId, gaA.ForeGripLocatorId);
			Assert.AreEqual(ga.ShoulderPocketLocatorId,
				gaA.ShoulderPocketLocatorId);
			Assert.AreEqual(ga.AlignWeaponToShoulder,
				gaA.AlignWeaponToShoulder);
			Assert.AreEqual(ga.WeaponForwardAxis, gaA.WeaponForwardAxis);
			Assert.AreEqual(ga.WeaponUpAxis, gaA.WeaponUpAxis);
			Assert.AreEqual(ga.RightArmChainBoneIds, gaA.RightArmChainBoneIds);
			Assert.AreEqual(ga.LeftArmChainBoneIds, gaA.LeftArmChainBoneIds);
			Assert.AreEqual(ga.RightArmSolver, gaA.RightArmSolver);
			Assert.AreEqual(ga.LeftArmSolver, gaA.LeftArmSolver);
			Assert.AreEqual(ga.RightArmPole, gaA.RightArmPole);
			Assert.AreEqual(ga.LeftArmPole, gaA.LeftArmPole);
			Assert.AreEqual(ga.AlignRightHand, gaA.AlignRightHand);
			Assert.AreEqual(ga.AlignLeftHand, gaA.AlignLeftHand);
			Assert.AreEqual(ga.RotationWeight, gaA.RotationWeight);
			Assert.AreEqual(ga.Start, gaA.Start);
			Assert.AreEqual(ga.End, gaA.End);
			Assert.AreEqual(ga.Blend, gaA.Blend);
			Assert.AreEqual(ga.ShoulderAssist, gaA.ShoulderAssist);

			var fp = (FootPlantPassConfig)expected[4];
			var fpA = (FootPlantPassConfig)actual[4];
			Assert.AreEqual(fp.Feet.Length, fpA.Feet.Length);

			for (int f = 0; f < fp.Feet.Length; f++)
			{
				Assert.AreEqual(fp.Feet[f].FootId, fpA.Feet[f].FootId,
					$"Foot {f} id");
				Assert.AreEqual(fp.Feet[f].SourceFootBoneId,
					fpA.Feet[f].SourceFootBoneId, $"Foot {f} source bone");
				Assert.AreEqual(fp.Feet[f].ChainBoneIds,
					fpA.Feet[f].ChainBoneIds, $"Foot {f} chain");
				Assert.AreEqual(fp.Feet[f].Solver, fpA.Feet[f].Solver,
					$"Foot {f} solver");
				Assert.AreEqual(fp.Feet[f].PolePosition,
					fpA.Feet[f].PolePosition, $"Foot {f} pole");
			}

			Assert.AreEqual(fp.GroundHeight, fpA.GroundHeight);
			Assert.AreEqual(fp.ContactHeightThreshold,
				fpA.ContactHeightThreshold);
			Assert.AreEqual(fp.ContactVelocityThreshold,
				fpA.ContactVelocityThreshold);
			Assert.AreEqual(fp.PlantBlend, fpA.PlantBlend);
			Assert.AreEqual(fp.ScaleStride, fpA.ScaleStride);

			var cb = (CurveBuildPassConfig)expected[5];
			var cbA = (CurveBuildPassConfig)actual[5];
			Assert.AreEqual(cb.FrameRateOverride, cbA.FrameRateOverride);
			Assert.AreEqual(cb.ReductionTolerance, cbA.ReductionTolerance);
			Assert.AreEqual(cb.IkCriticalTargetIds, cbA.IkCriticalTargetIds);
			Assert.AreEqual(cb.IkCriticalReductionTolerance,
				cbA.IkCriticalReductionTolerance);

			var tw = (TwistBoneFollowPassConfig)expected[6];
			var twA = (TwistBoneFollowPassConfig)actual[6];
			Assert.AreEqual(tw.DefaultFollowWeight, twA.DefaultFollowWeight);
			Assert.AreEqual(tw.FollowWeightByBoneId.Count,
				twA.FollowWeightByBoneId.Count);

			foreach (KeyValuePair<string, float> pair
				in tw.FollowWeightByBoneId)
			{
				Assert.AreEqual(
					pair.Value,
					twA.FollowWeightByBoneId[pair.Key],
					$"Twist weight '{pair.Key}'");
			}
		}

		#endregion
	}
}
