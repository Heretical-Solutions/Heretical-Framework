using System;
using System.Collections.Generic;
using System.Numerics;

using System.Text.Json;

using HereticalSolutions.Animation.Serialization;

using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;

using YamlDotNet.Serialization;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// Converts between the retargeting configuration types
	/// (<see cref="BoneMappingProfile"/>, <see cref="BoneLayer"/>,
	/// <see cref="BoneLayerSet"/>, <see cref="LocatorDefinition"/>,
	/// <see cref="LocatorSet"/> and the per-pass config types) and the
	/// primitive-field DTOs of this namespace, and serializes those DTOs
	/// to/from JSON (System.Text.Json) and YAML (YamlDotNet) text.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Mirrors the Animation family's <see cref="AnimationSerializer"/>:
	/// static <c>ToDto</c>/<c>FromDto</c> round-trip helpers, enum values
	/// cross the wire as ordinal, case-sensitive name strings (unknown
	/// names fail with a <see cref="FormatException"/>, surfaced as a
	/// <c>false</c> return from the <c>TryFrom*</c> members), and the
	/// YAML serializers register the shared
	/// <see cref="RoundTripFloatYamlTypeConverter"/> so float payloads
	/// round-trip exactly. Unlike the Animation serializer there is no
	/// instance facade / DI contract here — the retargeting configs are
	/// plain host-side assets, so the helpers are static only.
	/// </para>
	/// <para>
	/// Pass configs are polymorphic: the per-config-type
	/// <c>ToDto</c>/<c>FromDto</c> pairs convert the payloads, while
	/// <see cref="ToEnvelope(object)"/>/<see cref="FromEnvelope(PassConfigDto)"/>
	/// wrap/unwrap them into the <see cref="PassConfigDto.Kind"/>-tagged
	/// envelope (see <see cref="PassConfigDto"/> for the kind list; the
	/// chain-fill pass has no config of its own — it consumes the
	/// profile's chain mappings, persisted by
	/// <see cref="BoneMappingProfileDto"/>). A pass config SET has no
	/// runtime container type: it persists as <see cref="PassConfigSetDto"/>
	/// (name + envelopes), converted via
	/// <see cref="ToDto(string, object[])"/> /
	/// <see cref="FromDto(PassConfigSetDto)"/>; its wire helpers
	/// (<c>ToJson(PassConfigSetDto)</c> etc.) therefore operate on the
	/// DTO itself.
	/// </para>
	/// <para>
	/// Missing (<c>null</c>) enum name tags fail deserialization, exactly
	/// like the Animation serializer — the format is strict about its
	/// choice points so corruption surfaces instead of silently
	/// defaulting. Nullable scalar/vector slots (<c>null</c> pole
	/// positions, <c>null</c> frame-rate override) are genuine data and
	/// round-trip as <c>null</c>. Missing <see cref="string"/> fields of
	/// the grip-alignment config fall back to the runtime type's defaults
	/// on read (its ids are pre-populated constants), every other
	/// <c>null</c> reference field maps to the runtime default of the
	/// reconstructed type.
	/// </para>
	/// </remarks>
	public static class RetargetingSerializer
	{
		#region Wire tags

		private const string KIND_FK_TRANSFER = "FkTransfer";
		private const string KIND_LAYER_MASK = "LayerMask";
		private const string KIND_LOCATOR_CORRECTION = "LocatorCorrection";
		private const string KIND_GRIP_ALIGNMENT = "GripAlignment";
		private const string KIND_FOOT_PLANT = "FootPlant";
		private const string KIND_CURVE_BUILD = "CurveBuild";
		private const string KIND_TWIST_BONE_FOLLOW = "TwistBoneFollow";

		#endregion

		#region Wire serializer configuration

		private static readonly JsonSerializerOptions _jsonOptions =
			new JsonSerializerOptions
			{
				// The DTOs expose public fields, not properties.
				IncludeFields = true,
				WriteIndented = false,
			};

		private static readonly ISerializer _yamlSerializer =
			new SerializerBuilder()
				// Round-trip float emission ("R"), shared with the
				// Animation family — see RoundTripFloatYamlTypeConverter.
				.WithTypeConverter(new RoundTripFloatYamlTypeConverter())
				.Build();

		private static readonly IDeserializer _yamlDeserializer =
			new DeserializerBuilder()
				.WithTypeConverter(new RoundTripFloatYamlTypeConverter())
				.Build();

		#endregion

		#region Wire helpers — mapping profile

		/// <summary>
		/// Serializes <paramref name="profile"/> to JSON text.
		/// </summary>
		public static string ToJson(BoneMappingProfile profile)
		{
			return SerializeToString(ToDto(profile), EWireFormat.Json);
		}

		/// <summary>
		/// Serializes <paramref name="profile"/> to YAML text.
		/// </summary>
		public static string ToYaml(BoneMappingProfile profile)
		{
			return SerializeToString(ToDto(profile), EWireFormat.Yaml);
		}

		/// <summary>
		/// Parses a <see cref="BoneMappingProfile"/> from JSON text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromJson(
			string text,
			out BoneMappingProfile profile)
		{
			return TryRead<BoneMappingProfileDto, BoneMappingProfile>(
				text, EWireFormat.Json, FromDto, out profile);
		}

		/// <summary>
		/// Parses a <see cref="BoneMappingProfile"/> from YAML text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromYaml(
			string text,
			out BoneMappingProfile profile)
		{
			return TryRead<BoneMappingProfileDto, BoneMappingProfile>(
				text, EWireFormat.Yaml, FromDto, out profile);
		}

		#endregion

		#region Wire helpers — layer set

		/// <summary>
		/// Serializes <paramref name="layerSet"/> to JSON text.
		/// </summary>
		public static string ToJson(BoneLayerSet layerSet)
		{
			return SerializeToString(ToDto(layerSet), EWireFormat.Json);
		}

		/// <summary>
		/// Serializes <paramref name="layerSet"/> to YAML text.
		/// </summary>
		public static string ToYaml(BoneLayerSet layerSet)
		{
			return SerializeToString(ToDto(layerSet), EWireFormat.Yaml);
		}

		/// <summary>
		/// Parses a <see cref="BoneLayerSet"/> from JSON text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromJson(
			string text,
			out BoneLayerSet layerSet)
		{
			return TryRead<BoneLayerSetDto, BoneLayerSet>(
				text, EWireFormat.Json, FromDto, out layerSet);
		}

		/// <summary>
		/// Parses a <see cref="BoneLayerSet"/> from YAML text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromYaml(
			string text,
			out BoneLayerSet layerSet)
		{
			return TryRead<BoneLayerSetDto, BoneLayerSet>(
				text, EWireFormat.Yaml, FromDto, out layerSet);
		}

		#endregion

		#region Wire helpers — locator set

		/// <summary>
		/// Serializes <paramref name="locatorSet"/> to JSON text.
		/// </summary>
		public static string ToJson(LocatorSet locatorSet)
		{
			return SerializeToString(ToDto(locatorSet), EWireFormat.Json);
		}

		/// <summary>
		/// Serializes <paramref name="locatorSet"/> to YAML text.
		/// </summary>
		public static string ToYaml(LocatorSet locatorSet)
		{
			return SerializeToString(ToDto(locatorSet), EWireFormat.Yaml);
		}

		/// <summary>
		/// Parses a <see cref="LocatorSet"/> from JSON text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromJson(
			string text,
			out LocatorSet locatorSet)
		{
			return TryRead<LocatorSetDto, LocatorSet>(
				text, EWireFormat.Json, FromDto, out locatorSet);
		}

		/// <summary>
		/// Parses a <see cref="LocatorSet"/> from YAML text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromYaml(
			string text,
			out LocatorSet locatorSet)
		{
			return TryRead<LocatorSetDto, LocatorSet>(
				text, EWireFormat.Yaml, FromDto, out locatorSet);
		}

		#endregion

		#region Wire helpers — pass config set

		/// <summary>
		/// Serializes a pass config set DTO to JSON text.
		/// </summary>
		public static string ToJson(PassConfigSetDto configSet)
		{
			if (configSet == null)
			{
				throw new ArgumentNullException(nameof(configSet));
			}

			return SerializeToString(configSet, EWireFormat.Json);
		}

		/// <summary>
		/// Serializes a pass config set DTO to YAML text.
		/// </summary>
		public static string ToYaml(PassConfigSetDto configSet)
		{
			if (configSet == null)
			{
				throw new ArgumentNullException(nameof(configSet));
			}

			return SerializeToString(configSet, EWireFormat.Yaml);
		}

		/// <summary>
		/// Parses a <see cref="PassConfigSetDto"/> from JSON text;
		/// <c>false</c> (and <c>null</c>) on malformed input. The DTO is
		/// validated structurally only — envelope payloads are checked on
		/// <see cref="FromDto(PassConfigSetDto)"/>.
		/// </summary>
		public static bool TryFromJson(
			string text,
			out PassConfigSetDto configSet)
		{
			return TryReadDto(text, EWireFormat.Json, out configSet);
		}

		/// <summary>
		/// Parses a <see cref="PassConfigSetDto"/> from YAML text;
		/// <c>false</c> (and <c>null</c>) on malformed input.
		/// </summary>
		public static bool TryFromYaml(
			string text,
			out PassConfigSetDto configSet)
		{
			return TryReadDto(text, EWireFormat.Yaml, out configSet);
		}

		#endregion

		#region Mapping profile

		/// <summary>
		/// Converts <paramref name="profile"/> to its primitive-field DTO.
		/// </summary>
		public static BoneMappingProfileDto ToDto(BoneMappingProfile profile)
		{
			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			BoneMappingEntryDto[] entries = null;

			if (profile.Entries != null)
			{
				entries = new BoneMappingEntryDto[profile.Entries.Length];

				for (int i = 0; i < profile.Entries.Length; i++)
				{
					entries[i] = ToDto(profile.Entries[i]);
				}
			}

			ChainMappingDto[] chains = null;

			if (profile.ChainMappings != null)
			{
				chains = new ChainMappingDto[profile.ChainMappings.Length];

				for (int i = 0; i < profile.ChainMappings.Length; i++)
				{
					chains[i] = ToDto(profile.ChainMappings[i]);
				}
			}

			PackAlignment(
				profile.SourceAlignmentRotations,
				out string[] sourceKeys,
				out float[] sourceValues);

			PackAlignment(
				profile.TargetAlignmentRotations,
				out string[] targetKeys,
				out float[] targetValues);

			return new BoneMappingProfileDto
			{
				Name = profile.Name,
				SourceSkeletonFingerprint = profile.SourceSkeletonFingerprint,
				TargetSkeletonFingerprint = profile.TargetSkeletonFingerprint,
				Entries = entries,
				RootMotion = profile.RootMotion != null
					? ToDto(profile.RootMotion)
					: null,
				HipTranslationScale = profile.HipTranslationScale,
				OverrideHipScale = profile.OverrideHipScale,
				ChainMappings = chains,
				SourceAlignmentKeys = sourceKeys,
				SourceAlignmentValues = sourceValues,
				TargetAlignmentKeys = targetKeys,
				TargetAlignmentValues = targetValues,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="BoneMappingProfile"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static BoneMappingProfile FromDto(BoneMappingProfileDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			BoneMappingEntry[] entries = new BoneMappingEntry[0];

			if (dto.Entries != null)
			{
				entries = new BoneMappingEntry[dto.Entries.Length];

				for (int i = 0; i < dto.Entries.Length; i++)
				{
					entries[i] = FromDto(dto.Entries[i]);
				}
			}

			ChainMapping[] chains = new ChainMapping[0];

			if (dto.ChainMappings != null)
			{
				chains = new ChainMapping[dto.ChainMappings.Length];

				for (int i = 0; i < dto.ChainMappings.Length; i++)
				{
					chains[i] = FromDto(dto.ChainMappings[i]);
				}
			}

			return new BoneMappingProfile
			{
				Name = dto.Name,
				SourceSkeletonFingerprint = dto.SourceSkeletonFingerprint,
				TargetSkeletonFingerprint = dto.TargetSkeletonFingerprint,
				Entries = entries,
				RootMotion = dto.RootMotion != null
					? FromDto(dto.RootMotion)
					: new RootMotionSettings(),
				HipTranslationScale = dto.HipTranslationScale,
				OverrideHipScale = dto.OverrideHipScale,
				ChainMappings = chains,
				SourceAlignmentRotations = UnpackAlignment(
					dto.SourceAlignmentKeys,
					dto.SourceAlignmentValues,
					nameof(dto.SourceAlignmentKeys)),
				TargetAlignmentRotations = UnpackAlignment(
					dto.TargetAlignmentKeys,
					dto.TargetAlignmentValues,
					nameof(dto.TargetAlignmentKeys)),
			};
		}

		/// <summary>
		/// Converts <paramref name="entry"/> to its DTO.
		/// </summary>
		public static BoneMappingEntryDto ToDto(BoneMappingEntry entry)
		{
			return new BoneMappingEntryDto
			{
				SourceBoneId = entry.SourceBoneId,
				TargetBoneId = entry.TargetBoneId,
				Confidence = ConfidenceToString(entry.Confidence),
				Weight = entry.Weight,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="BoneMappingEntry"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static BoneMappingEntry FromDto(BoneMappingEntryDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new BoneMappingEntry
			{
				SourceBoneId = dto.SourceBoneId,
				TargetBoneId = dto.TargetBoneId,
				Confidence = ParseConfidence(dto.Confidence),
				Weight = dto.Weight,
			};
		}

		/// <summary>
		/// Converts <paramref name="settings"/> to its DTO.
		/// </summary>
		public static RootMotionSettingsDto ToDto(RootMotionSettings settings)
		{
			if (settings == null)
			{
				throw new ArgumentNullException(nameof(settings));
			}

			return new RootMotionSettingsDto
			{
				Mode = RootMotionModeToString(settings.Mode),
				HorizontalScale = settings.HorizontalScale,
				VerticalScale = settings.VerticalScale,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="RootMotionSettings"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static RootMotionSettings FromDto(RootMotionSettingsDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new RootMotionSettings
			{
				Mode = ParseRootMotionMode(dto.Mode),
				HorizontalScale = dto.HorizontalScale,
				VerticalScale = dto.VerticalScale,
			};
		}

		/// <summary>
		/// Converts <paramref name="chain"/> to its DTO.
		/// </summary>
		public static ChainMappingDto ToDto(ChainMapping chain)
		{
			if (chain == null)
			{
				throw new ArgumentNullException(nameof(chain));
			}

			return new ChainMappingDto
			{
				SourceChainBoneIds = chain.SourceChainBoneIds,
				TargetChainBoneIds = chain.TargetChainBoneIds,
				IntermediateWeights = chain.IntermediateWeights,
				Solver = ChainSolverToString(chain.Solver),
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="ChainMapping"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static ChainMapping FromDto(ChainMappingDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new ChainMapping
			{
				SourceChainBoneIds = dto.SourceChainBoneIds,
				TargetChainBoneIds = dto.TargetChainBoneIds,
				IntermediateWeights = dto.IntermediateWeights,
				Solver = ParseChainSolver(dto.Solver),
			};
		}

		#endregion

		#region Layers

		/// <summary>
		/// Converts <paramref name="layer"/> to its DTO.
		/// </summary>
		public static BoneLayerDto ToDto(BoneLayer layer)
		{
			if (layer == null)
			{
				throw new ArgumentNullException(nameof(layer));
			}

			return new BoneLayerDto
			{
				Name = layer.Name,
				BoneIds = layer.BoneIds,
				Weight = layer.Weight,
				IncludeDescendants = layer.IncludeDescendants,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="BoneLayer"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static BoneLayer FromDto(BoneLayerDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new BoneLayer
			{
				Name = dto.Name,
				BoneIds = dto.BoneIds,
				Weight = dto.Weight,
				IncludeDescendants = dto.IncludeDescendants,
			};
		}

		/// <summary>
		/// Converts <paramref name="layerSet"/> to its DTO.
		/// </summary>
		public static BoneLayerSetDto ToDto(BoneLayerSet layerSet)
		{
			if (layerSet == null)
			{
				throw new ArgumentNullException(nameof(layerSet));
			}

			BoneLayerDto[] layers = null;

			if (layerSet.Layers != null)
			{
				layers = new BoneLayerDto[layerSet.Layers.Length];

				for (int i = 0; i < layerSet.Layers.Length; i++)
				{
					layers[i] = ToDto(layerSet.Layers[i]);
				}
			}

			return new BoneLayerSetDto
			{
				Layers = layers,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="BoneLayerSet"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static BoneLayerSet FromDto(BoneLayerSetDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			BoneLayer[] layers = null;

			if (dto.Layers != null)
			{
				layers = new BoneLayer[dto.Layers.Length];

				for (int i = 0; i < dto.Layers.Length; i++)
				{
					layers[i] = FromDto(dto.Layers[i]);
				}
			}

			return new BoneLayerSet
			{
				Layers = layers,
			};
		}

		#endregion

		#region Locators

		/// <summary>
		/// Converts <paramref name="definition"/> to its DTO.
		/// </summary>
		public static LocatorDefinitionDto ToDto(LocatorDefinition definition)
		{
			if (definition == null)
			{
				throw new ArgumentNullException(nameof(definition));
			}

			return new LocatorDefinitionDto
			{
				Id = definition.Id,
				BoneId = definition.BoneId,
				LocalOffset = Vec3ToArray(definition.LocalOffset),
				LocalRotationOffset = QuatToArray(definition.LocalRotationOffset),
				IsDynamic = definition.IsDynamic,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="LocatorDefinition"/> from
		/// <paramref name="dto"/>. A <c>null</c> offset maps to
		/// <see cref="Vector3.Zero"/>; a <c>null</c> rotation to
		/// <see cref="Quaternion.Identity"/>.
		/// </summary>
		public static LocatorDefinition FromDto(LocatorDefinitionDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new LocatorDefinition
			{
				Id = dto.Id,
				BoneId = dto.BoneId,
				LocalOffset = ArrayToVec3(dto.LocalOffset, Vector3.Zero),
				LocalRotationOffset = ArrayToQuat(
					dto.LocalRotationOffset,
					Quaternion.Identity),
				IsDynamic = dto.IsDynamic,
			};
		}

		/// <summary>
		/// Converts <paramref name="locatorSet"/> to its DTO.
		/// </summary>
		public static LocatorSetDto ToDto(LocatorSet locatorSet)
		{
			if (locatorSet == null)
			{
				throw new ArgumentNullException(nameof(locatorSet));
			}

			LocatorDefinitionDto[] definitions = null;

			if (locatorSet.Definitions != null)
			{
				definitions =
					new LocatorDefinitionDto[locatorSet.Definitions.Length];

				for (int i = 0; i < locatorSet.Definitions.Length; i++)
				{
					definitions[i] = ToDto(locatorSet.Definitions[i]);
				}
			}

			return new LocatorSetDto
			{
				Name = locatorSet.Name,
				Definitions = definitions,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="LocatorSet"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static LocatorSet FromDto(LocatorSetDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			LocatorDefinition[] definitions = new LocatorDefinition[0];

			if (dto.Definitions != null)
			{
				definitions = new LocatorDefinition[dto.Definitions.Length];

				for (int i = 0; i < dto.Definitions.Length; i++)
				{
					definitions[i] = FromDto(dto.Definitions[i]);
				}
			}

			return new LocatorSet
			{
				Name = dto.Name,
				Definitions = definitions,
			};
		}

		#endregion

		#region Pass config payloads

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static FkTransferPassConfigDto ToDto(FkTransferPassConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new FkTransferPassConfigDto
			{
				TransferRotations = config.TransferRotations,
				TransferHipsTranslation = config.TransferHipsTranslation,
			};
		}

		/// <summary>
		/// Reconstructs an <see cref="FkTransferPassConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static FkTransferPassConfig FromDto(FkTransferPassConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new FkTransferPassConfig
			{
				TransferRotations = dto.TransferRotations,
				TransferHipsTranslation = dto.TransferHipsTranslation,
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static LayerMaskConfigDto ToDto(LayerMaskConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new LayerMaskConfigDto
			{
				Layer = config.Layer != null
					? ToDto(config.Layer)
					: null,
				Mode = LayerModeToString(config.Mode),
				Weight = config.Weight,
				Reference = ReferenceSourceToString(config.Reference),
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="LayerMaskConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static LayerMaskConfig FromDto(LayerMaskConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new LayerMaskConfig
			{
				Layer = dto.Layer != null
					? FromDto(dto.Layer)
					: null,
				Mode = ParseLayerMode(dto.Mode),
				Weight = dto.Weight,
				Reference = ParseReferenceSource(dto.Reference),
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static LocatorCorrectionConfigDto ToDto(
			LocatorCorrectionConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new LocatorCorrectionConfigDto
			{
				Locators = config.Locators != null
					? ToDto(config.Locators)
					: null,
				SourceTrackingLocatorId = config.SourceTrackingLocatorId,
				TargetLocatorId = config.TargetLocatorId,
				EffectorBoneId = config.EffectorBoneId,
				ChainBoneIds = config.ChainBoneIds,
				Solver = ChainSolverToString(config.Solver),
				PolePosition = Vec3ToArray(config.PolePosition),
				Start = config.Start,
				End = config.End,
				Blend = config.Blend,
				MatchRotation = config.MatchRotation,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="LocatorCorrectionConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static LocatorCorrectionConfig FromDto(
			LocatorCorrectionConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new LocatorCorrectionConfig
			{
				Locators = dto.Locators != null
					? FromDto(dto.Locators)
					: null,
				SourceTrackingLocatorId = dto.SourceTrackingLocatorId,
				TargetLocatorId = dto.TargetLocatorId,
				EffectorBoneId = dto.EffectorBoneId,
				ChainBoneIds = dto.ChainBoneIds,
				Solver = ParseChainSolver(dto.Solver),
				PolePosition = ArrayToVec3(dto.PolePosition),
				Start = dto.Start,
				End = dto.End,
				Blend = dto.Blend,
				MatchRotation = dto.MatchRotation,
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static GripAlignmentConfigDto ToDto(GripAlignmentConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new GripAlignmentConfigDto
			{
				Locators = config.Locators != null
					? ToDto(config.Locators)
					: null,
				StockLocatorId = config.StockLocatorId,
				GripLocatorId = config.GripLocatorId,
				ForeGripLocatorId = config.ForeGripLocatorId,
				ShoulderPocketLocatorId = config.ShoulderPocketLocatorId,
				AlignWeaponToShoulder = config.AlignWeaponToShoulder,
				WeaponForwardAxis = Vec3ToArray(config.WeaponForwardAxis),
				WeaponUpAxis = Vec3ToArray(config.WeaponUpAxis),
				RightArmChainBoneIds = config.RightArmChainBoneIds,
				LeftArmChainBoneIds = config.LeftArmChainBoneIds,
				RightArmSolver = ChainSolverToString(config.RightArmSolver),
				LeftArmSolver = ChainSolverToString(config.LeftArmSolver),
				RightArmPole = Vec3ToArray(config.RightArmPole),
				LeftArmPole = Vec3ToArray(config.LeftArmPole),
				AlignRightHand = config.AlignRightHand,
				AlignLeftHand = config.AlignLeftHand,
				RotationWeight = config.RotationWeight,
				Start = config.Start,
				End = config.End,
				Blend = config.Blend,
				ShoulderAssist = config.ShoulderAssist,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="GripAlignmentConfig"/> from
		/// <paramref name="dto"/>. <c>null</c> locator id strings and axis
		/// arrays fall back to the runtime type's defaults.
		/// </summary>
		public static GripAlignmentConfig FromDto(GripAlignmentConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			var defaults = new GripAlignmentConfig();

			return new GripAlignmentConfig
			{
				Locators = dto.Locators != null
					? FromDto(dto.Locators)
					: null,
				StockLocatorId = dto.StockLocatorId ?? defaults.StockLocatorId,
				GripLocatorId = dto.GripLocatorId ?? defaults.GripLocatorId,
				ForeGripLocatorId =
					dto.ForeGripLocatorId ?? defaults.ForeGripLocatorId,
				ShoulderPocketLocatorId =
					dto.ShoulderPocketLocatorId
					?? defaults.ShoulderPocketLocatorId,
				AlignWeaponToShoulder = dto.AlignWeaponToShoulder,
				WeaponForwardAxis = ArrayToVec3(
					dto.WeaponForwardAxis,
					defaults.WeaponForwardAxis),
				WeaponUpAxis = ArrayToVec3(
					dto.WeaponUpAxis,
					defaults.WeaponUpAxis),
				RightArmChainBoneIds = dto.RightArmChainBoneIds,
				LeftArmChainBoneIds = dto.LeftArmChainBoneIds,
				RightArmSolver = ParseChainSolver(dto.RightArmSolver),
				LeftArmSolver = ParseChainSolver(dto.LeftArmSolver),
				RightArmPole = ArrayToVec3(dto.RightArmPole),
				LeftArmPole = ArrayToVec3(dto.LeftArmPole),
				AlignRightHand = dto.AlignRightHand,
				AlignLeftHand = dto.AlignLeftHand,
				RotationWeight = dto.RotationWeight,
				Start = dto.Start,
				End = dto.End,
				Blend = dto.Blend,
				ShoulderAssist = dto.ShoulderAssist,
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static FootPlantConfigDto ToDto(FootPlantConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new FootPlantConfigDto
			{
				FootId = config.FootId,
				SourceFootBoneId = config.SourceFootBoneId,
				ChainBoneIds = config.ChainBoneIds,
				Solver = ChainSolverToString(config.Solver),
				PolePosition = Vec3ToArray(config.PolePosition),
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="FootPlantConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static FootPlantConfig FromDto(FootPlantConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new FootPlantConfig
			{
				FootId = dto.FootId,
				SourceFootBoneId = dto.SourceFootBoneId,
				ChainBoneIds = dto.ChainBoneIds,
				Solver = ParseChainSolver(dto.Solver),
				PolePosition = ArrayToVec3(dto.PolePosition),
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static FootPlantPassConfigDto ToDto(FootPlantPassConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			FootPlantConfigDto[] feet = null;

			if (config.Feet != null)
			{
				feet = new FootPlantConfigDto[config.Feet.Length];

				for (int i = 0; i < config.Feet.Length; i++)
				{
					feet[i] = ToDto(config.Feet[i]);
				}
			}

			return new FootPlantPassConfigDto
			{
				Feet = feet,
				GroundHeight = config.GroundHeight,
				ContactHeightThreshold = config.ContactHeightThreshold,
				ContactVelocityThreshold = config.ContactVelocityThreshold,
				PlantBlend = config.PlantBlend,
				ScaleStride = config.ScaleStride,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="FootPlantPassConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static FootPlantPassConfig FromDto(FootPlantPassConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			FootPlantConfig[] feet = new FootPlantConfig[0];

			if (dto.Feet != null)
			{
				feet = new FootPlantConfig[dto.Feet.Length];

				for (int i = 0; i < dto.Feet.Length; i++)
				{
					feet[i] = FromDto(dto.Feet[i]);
				}
			}

			return new FootPlantPassConfig
			{
				Feet = feet,
				GroundHeight = dto.GroundHeight,
				ContactHeightThreshold = dto.ContactHeightThreshold,
				ContactVelocityThreshold = dto.ContactVelocityThreshold,
				PlantBlend = dto.PlantBlend,
				ScaleStride = dto.ScaleStride,
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static CurveBuildPassConfigDto ToDto(CurveBuildPassConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			return new CurveBuildPassConfigDto
			{
				FrameRateOverride = config.FrameRateOverride,
				ReductionTolerance = config.ReductionTolerance,
				IkCriticalTargetIds = config.IkCriticalTargetIds,
				IkCriticalReductionTolerance =
					config.IkCriticalReductionTolerance,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="CurveBuildPassConfig"/> from
		/// <paramref name="dto"/>.
		/// </summary>
		public static CurveBuildPassConfig FromDto(CurveBuildPassConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			return new CurveBuildPassConfig
			{
				FrameRateOverride = dto.FrameRateOverride,
				ReductionTolerance = dto.ReductionTolerance,
				IkCriticalTargetIds =
					dto.IkCriticalTargetIds ?? new string[0],
				IkCriticalReductionTolerance = dto.IkCriticalReductionTolerance,
			};
		}

		/// <summary>
		/// Converts <paramref name="config"/> to its DTO.
		/// </summary>
		public static TwistBoneFollowPassConfigDto ToDto(
			TwistBoneFollowPassConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			string[] keys = null;
			float[] values = null;

			if (config.FollowWeightByBoneId != null)
			{
				int count = config.FollowWeightByBoneId.Count;

				keys = new string[count];
				values = new float[count];

				int i = 0;

				foreach (KeyValuePair<string, float> pair
					in config.FollowWeightByBoneId)
				{
					keys[i] = pair.Key;
					values[i] = pair.Value;

					i++;
				}
			}

			return new TwistBoneFollowPassConfigDto
			{
				DefaultFollowWeight = config.DefaultFollowWeight,
				FollowWeightKeys = keys,
				FollowWeightValues = values,
			};
		}

		/// <summary>
		/// Reconstructs a <see cref="TwistBoneFollowPassConfig"/> from
		/// <paramref name="dto"/>. <c>null</c> key/value arrays map to a
		/// <c>null</c> weight dictionary (the runtime default).
		/// </summary>
		public static TwistBoneFollowPassConfig FromDto(
			TwistBoneFollowPassConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			Dictionary<string, float> weights = null;

			if (dto.FollowWeightKeys != null || dto.FollowWeightValues != null)
			{
				if (dto.FollowWeightKeys == null
					|| dto.FollowWeightValues == null
					|| dto.FollowWeightKeys.Length
						!= dto.FollowWeightValues.Length)
				{
					throw new FormatException(
						"Twist-bone follow weight keys/values are " +
						"mismatched (one null, or different lengths).");
				}

				weights = new Dictionary<string, float>(
					dto.FollowWeightKeys.Length,
					StringComparer.Ordinal);

				for (int i = 0; i < dto.FollowWeightKeys.Length; i++)
				{
					weights[dto.FollowWeightKeys[i]] =
						dto.FollowWeightValues[i];
				}
			}

			return new TwistBoneFollowPassConfig
			{
				DefaultFollowWeight = dto.DefaultFollowWeight,
				FollowWeightByBoneId = weights,
			};
		}

		#endregion

		#region Pass config envelope / set

		/// <summary>
		/// Wraps a pass config of any supported type into its
		/// <see cref="PassConfigDto.Kind"/>-tagged envelope.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// <paramref name="config"/> is of an unsupported type.
		/// </exception>
		public static PassConfigDto ToEnvelope(object config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			switch (config)
			{
				case FkTransferPassConfig fkTransfer:
					return new PassConfigDto
					{
						Kind = KIND_FK_TRANSFER,
						FkTransfer = ToDto(fkTransfer),
					};

				case LayerMaskConfig layerMask:
					return new PassConfigDto
					{
						Kind = KIND_LAYER_MASK,
						LayerMask = ToDto(layerMask),
					};

				case LocatorCorrectionConfig locatorCorrection:
					return new PassConfigDto
					{
						Kind = KIND_LOCATOR_CORRECTION,
						LocatorCorrection = ToDto(locatorCorrection),
					};

				case GripAlignmentConfig gripAlignment:
					return new PassConfigDto
					{
						Kind = KIND_GRIP_ALIGNMENT,
						GripAlignment = ToDto(gripAlignment),
					};

				case FootPlantPassConfig footPlant:
					return new PassConfigDto
					{
						Kind = KIND_FOOT_PLANT,
						FootPlant = ToDto(footPlant),
					};

				case CurveBuildPassConfig curveBuild:
					return new PassConfigDto
					{
						Kind = KIND_CURVE_BUILD,
						CurveBuild = ToDto(curveBuild),
					};

				case TwistBoneFollowPassConfig twistBoneFollow:
					return new PassConfigDto
					{
						Kind = KIND_TWIST_BONE_FOLLOW,
						TwistBoneFollow = ToDto(twistBoneFollow),
					};

				default:
					throw new ArgumentException(
						$"Unsupported pass config type " +
						$"'{config.GetType().Name}'.",
						nameof(config));
			}
		}

		/// <summary>
		/// Unwraps a <see cref="PassConfigDto"/> envelope into the concrete
		/// pass config instance.
		/// </summary>
		/// <returns>
		/// An <see cref="FkTransferPassConfig"/>,
		/// <see cref="LayerMaskConfig"/>,
		/// <see cref="LocatorCorrectionConfig"/>,
		/// <see cref="GripAlignmentConfig"/>,
		/// <see cref="FootPlantPassConfig"/>,
		/// <see cref="CurveBuildPassConfig"/> or
		/// <see cref="TwistBoneFollowPassConfig"/>, per
		/// <see cref="PassConfigDto.Kind"/>.
		/// </returns>
		/// <exception cref="FormatException">
		/// The kind tag is unknown, or the matching payload slot is
		/// <c>null</c>.
		/// </exception>
		public static object FromEnvelope(PassConfigDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			switch (dto.Kind)
			{
				case KIND_FK_TRANSFER:
					return FromDto(RequirePayload(
						dto.FkTransfer, dto.Kind));

				case KIND_LAYER_MASK:
					return FromDto(RequirePayload(
						dto.LayerMask, dto.Kind));

				case KIND_LOCATOR_CORRECTION:
					return FromDto(RequirePayload(
						dto.LocatorCorrection, dto.Kind));

				case KIND_GRIP_ALIGNMENT:
					return FromDto(RequirePayload(
						dto.GripAlignment, dto.Kind));

				case KIND_FOOT_PLANT:
					return FromDto(RequirePayload(
						dto.FootPlant, dto.Kind));

				case KIND_CURVE_BUILD:
					return FromDto(RequirePayload(
						dto.CurveBuild, dto.Kind));

				case KIND_TWIST_BONE_FOLLOW:
					return FromDto(RequirePayload(
						dto.TwistBoneFollow, dto.Kind));

				default:
					throw new FormatException(
						$"Unknown pass config kind " +
						$"'{dto.Kind ?? "<null>"}'.");
			}
		}

		/// <summary>
		/// Converts an ordered set of pass configs (any supported types)
		/// to its DTO container.
		/// </summary>
		public static PassConfigSetDto ToDto(string name, object[] passConfigs)
		{
			PassConfigDto[] configs = null;

			if (passConfigs != null)
			{
				configs = new PassConfigDto[passConfigs.Length];

				for (int i = 0; i < passConfigs.Length; i++)
				{
					configs[i] = ToEnvelope(passConfigs[i]);
				}
			}

			return new PassConfigSetDto
			{
				Name = name,
				Configs = configs,
			};
		}

		/// <summary>
		/// Reconstructs the ordered pass config set from
		/// <paramref name="dto"/>; entries are concrete config instances
		/// (see <see cref="FromEnvelope(PassConfigDto)"/>).
		/// </summary>
		public static object[] FromDto(PassConfigSetDto dto)
		{
			if (dto == null)
			{
				throw new ArgumentNullException(nameof(dto));
			}

			object[] configs = new object[0];

			if (dto.Configs != null)
			{
				configs = new object[dto.Configs.Length];

				for (int i = 0; i < dto.Configs.Length; i++)
				{
					configs[i] = FromEnvelope(dto.Configs[i]);
				}
			}

			return configs;
		}

		private static TPayload RequirePayload<TPayload>(
			TPayload payload,
			string kind)
			where TPayload : class
		{
			if (payload == null)
			{
				throw new FormatException(
					$"Pass config of kind '{kind}' carries no payload.");
			}

			return payload;
		}

		#endregion

		#region Wire format plumbing

		private delegate TRuntime DtoReader<TDto, TRuntime>(TDto dto);

		private static bool TryRead<TDto, TRuntime>(
			string text,
			EWireFormat format,
			DtoReader<TDto, TRuntime> reader,
			out TRuntime result)
			where TDto : class
			where TRuntime : class
		{
			result = null;

			if (!TryDeserializeFromString(text, format, out TDto dto)
				|| dto == null)
			{
				return false;
			}

			try
			{
				result = reader(dto);

				return true;
			}
			catch (Exception exception) when (IsWireFailure(exception))
			{
				result = null;

				return false;
			}
		}

		private static bool TryReadDto<TDto>(
			string text,
			EWireFormat format,
			out TDto dto)
			where TDto : class
		{
			if (!TryDeserializeFromString(text, format, out dto))
			{
				dto = null;

				return false;
			}

			return dto != null;
		}

		private static string SerializeToString<TDto>(TDto dto, EWireFormat format)
		{
			switch (format)
			{
				case EWireFormat.Json:
					return JsonSerializer.Serialize(dto, _jsonOptions);

				case EWireFormat.Yaml:
					return _yamlSerializer.Serialize(dto);

				default:
					throw new ArgumentOutOfRangeException(
						nameof(format),
						format,
						"Unknown wire format.");
			}
		}

		private static bool TryDeserializeFromString<TDto>(
			string text,
			EWireFormat format,
			out TDto dto)
		{
			dto = default;

			if (text == null)
			{
				return false;
			}

			try
			{
				switch (format)
				{
					case EWireFormat.Json:
						dto = JsonSerializer.Deserialize<TDto>(text, _jsonOptions);

						return true;

					case EWireFormat.Yaml:
						dto = _yamlDeserializer.Deserialize<TDto>(text);

						return true;

					default:
						return false;
				}
			}
			catch (Exception exception) when (IsWireFailure(exception))
			{
				dto = default;

				return false;
			}
		}

		/// <summary>
		/// Exception filter for malformed wire payloads: parse errors from
		/// either serializer plus the structural validation errors raised
		/// by the DTO → runtime conversion (unknown enum tags, mismatched
		/// parallel arrays, missing payloads, …). Mirrors the Animation
		/// serializer's filter.
		/// </summary>
		private static bool IsWireFailure(Exception exception)
		{
			return exception is JsonException
				|| exception is YamlDotNet.Core.YamlException
				|| exception is FormatException
				|| exception is InvalidCastException
				|| exception is InvalidOperationException
				|| exception is NullReferenceException
				|| exception is ArgumentNullException
				|| exception is ArgumentException;
		}

		#endregion

		#region Vector / quaternion packing

		private static float[] Vec3ToArray(Vector3 value)
		{
			return new[] { value.X, value.Y, value.Z };
		}

		private static float[] Vec3ToArray(Vector3? value)
		{
			return value.HasValue ? Vec3ToArray(value.Value) : null;
		}

		private static Vector3 ArrayToVec3(float[] array, Vector3 fallback)
		{
			if (array == null)
			{
				return fallback;
			}

			if (array.Length != 3)
			{
				throw new FormatException(
					$"Vector3 payload must pack exactly 3 floats, got " +
					$"{array.Length}.");
			}

			return new Vector3(array[0], array[1], array[2]);
		}

		private static Vector3? ArrayToVec3(float[] array)
		{
			if (array == null)
			{
				return null;
			}

			if (array.Length != 3)
			{
				throw new FormatException(
					$"Vector3 payload must pack exactly 3 floats, got " +
					$"{array.Length}.");
			}

			return new Vector3(array[0], array[1], array[2]);
		}

		private static float[] QuatToArray(Quaternion value)
		{
			return new[] { value.X, value.Y, value.Z, value.W };
		}

		private static Quaternion ArrayToQuat(float[] array, Quaternion fallback)
		{
			if (array == null)
			{
				return fallback;
			}

			if (array.Length != 4)
			{
				throw new FormatException(
					$"Quaternion payload must pack exactly 4 floats, got " +
					$"{array.Length}.");
			}

			return new Quaternion(array[0], array[1], array[2], array[3]);
		}

		private static void PackAlignment(
			Dictionary<string, Quaternion> alignment,
			out string[] keys,
			out float[] values)
		{
			if (alignment == null)
			{
				keys = null;
				values = null;

				return;
			}

			keys = new string[alignment.Count];
			values = new float[alignment.Count * 4];

			int i = 0;

			foreach (KeyValuePair<string, Quaternion> pair in alignment)
			{
				keys[i] = pair.Key;

				values[i * 4] = pair.Value.X;
				values[i * 4 + 1] = pair.Value.Y;
				values[i * 4 + 2] = pair.Value.Z;
				values[i * 4 + 3] = pair.Value.W;

				i++;
			}
		}

		private static Dictionary<string, Quaternion> UnpackAlignment(
			string[] keys,
			float[] values,
			string fieldName)
		{
			var result = new Dictionary<string, Quaternion>(
				StringComparer.Ordinal);

			if (keys == null && values == null)
			{
				return result;
			}

			if (keys == null
				|| values == null
				|| values.Length != keys.Length * 4)
			{
				throw new FormatException(
					$"Alignment rotation payload '{fieldName}' is " +
					$"mismatched (keys and values must both be present, " +
					$"values flat-packed with stride 4).");
			}

			for (int i = 0; i < keys.Length; i++)
			{
				result[keys[i]] = new Quaternion(
					values[i * 4],
					values[i * 4 + 1],
					values[i * 4 + 2],
					values[i * 4 + 3]);
			}

			return result;
		}

		#endregion

		#region Enum tags

		private static string ConfidenceToString(EMappingConfidence confidence)
		{
			switch (confidence)
			{
				case EMappingConfidence.Manual: return "Manual";
				case EMappingConfidence.High: return "High";
				case EMappingConfidence.Medium: return "Medium";
				case EMappingConfidence.Low: return "Low";
				case EMappingConfidence.Unmapped: return "Unmapped";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(confidence),
						confidence,
						"Unknown mapping confidence.");
			}
		}

		private static EMappingConfidence ParseConfidence(string confidence)
		{
			switch (confidence)
			{
				case "Manual": return EMappingConfidence.Manual;
				case "High": return EMappingConfidence.High;
				case "Medium": return EMappingConfidence.Medium;
				case "Low": return EMappingConfidence.Low;
				case "Unmapped": return EMappingConfidence.Unmapped;

				default:
					throw new FormatException(
						$"Unknown mapping confidence " +
						$"'{confidence ?? "<null>"}'.");
			}
		}

		private static string RootMotionModeToString(ERootMotionMode mode)
		{
			switch (mode)
			{
				case ERootMotionMode.Keep: return "Keep";
				case ERootMotionMode.InPlace: return "InPlace";
				case ERootMotionMode.ExtractToRoot: return "ExtractToRoot";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(mode),
						mode,
						"Unknown root motion mode.");
			}
		}

		private static ERootMotionMode ParseRootMotionMode(string mode)
		{
			switch (mode)
			{
				case "Keep": return ERootMotionMode.Keep;
				case "InPlace": return ERootMotionMode.InPlace;
				case "ExtractToRoot": return ERootMotionMode.ExtractToRoot;

				default:
					throw new FormatException(
						$"Unknown root motion mode '{mode ?? "<null>"}'.");
			}
		}

		private static string ChainSolverToString(EChainSolver solver)
		{
			switch (solver)
			{
				case EChainSolver.Auto: return "Auto";
				case EChainSolver.TwoBone: return "TwoBone";
				case EChainSolver.Fabrik: return "Fabrik";
				case EChainSolver.Dls: return "Dls";
				case EChainSolver.Ccd: return "Ccd";
				case EChainSolver.GradientDescent: return "GradientDescent";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(solver),
						solver,
						"Unknown chain solver.");
			}
		}

		private static EChainSolver ParseChainSolver(string solver)
		{
			switch (solver)
			{
				case "Auto": return EChainSolver.Auto;
				case "TwoBone": return EChainSolver.TwoBone;
				case "Fabrik": return EChainSolver.Fabrik;
				case "Dls": return EChainSolver.Dls;
				case "Ccd": return EChainSolver.Ccd;
				case "GradientDescent": return EChainSolver.GradientDescent;

				default:
					throw new FormatException(
						$"Unknown chain solver '{solver ?? "<null>"}'.");
			}
		}

		private static string LayerModeToString(ELayerMode mode)
		{
			switch (mode)
			{
				case ELayerMode.OnlyLayer: return "OnlyLayer";
				case ELayerMode.ExcludeLayer: return "ExcludeLayer";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(mode),
						mode,
						"Unknown layer mode.");
			}
		}

		private static ELayerMode ParseLayerMode(string mode)
		{
			switch (mode)
			{
				case "OnlyLayer": return ELayerMode.OnlyLayer;
				case "ExcludeLayer": return ELayerMode.ExcludeLayer;

				default:
					throw new FormatException(
						$"Unknown layer mode '{mode ?? "<null>"}'.");
			}
		}

		private static string ReferenceSourceToString(EReferenceSource source)
		{
			switch (source)
			{
				case EReferenceSource.RestPose: return "RestPose";
				case EReferenceSource.SourceTrack: return "SourceTrack";

				default:
					throw new ArgumentOutOfRangeException(
						nameof(source),
						source,
						"Unknown reference source.");
			}
		}

		private static EReferenceSource ParseReferenceSource(string source)
		{
			switch (source)
			{
				case "RestPose": return EReferenceSource.RestPose;
				case "SourceTrack": return EReferenceSource.SourceTrack;

				default:
					throw new FormatException(
						$"Unknown reference source '{source ?? "<null>"}'.");
			}
		}

		#endregion
	}
}
