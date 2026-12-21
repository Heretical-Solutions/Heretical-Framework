using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Default <see cref="IBoneMapper"/>: heuristic auto-mapping between two
	/// skeletons plus profile validation.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Heuristics run in this exact priority order; the first hit wins per
	/// source bone:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>Preset seed: entries copied from the preset profile
	/// (confidence preserved); preset entries whose bone ids do not exist
	/// on either skeleton are dropped.</description>
	/// </item>
	/// <item>
	/// <description>Exact name match → <see cref="EMappingConfidence.High"/>.
	/// </description>
	/// </item>
	/// <item>
	/// <description>Normalized match → <see cref="EMappingConfidence.High"/>:
	/// lowercase; split on the separators <c>' '</c>, <c>'_'</c>,
	/// <c>'.'</c>, <c>':'</c>, <c>'-'</c>; drop the known rig prefixes
	/// <c>mixamorig</c>, <c>mixamorig1</c>, <c>bip01</c>, <c>bip001</c>,
	/// <c>bip</c>; unify side tokens (<c>left</c>/<c>l</c> → a canonical
	/// leading <c>l</c> prefix, likewise <c>right</c>/<c>r</c> → <c>r</c>).
	/// </description>
	/// </item>
	/// <item>
	/// <description>Synonym table → <see cref="EMappingConfidence.Medium"/>:
	/// hips/pelvis; the spine chain (spine/spine0..n/chest/upperchest);
	/// neck/neck0..n; head; clavicle vs shoulder (clavicle sense);
	/// upperarm/arm/shoulder (arm sense); forearm/elbow/lowerarm;
	/// hand/wrist; thigh/upleg/upperleg; calf/shin/knee/lowerleg;
	/// foot/ankle; ball/toe/toes; fingers (thumb/index/middle/ring/pinky ×
	/// proximal/intermediate/distal × numbered variants like
	/// thumb1/index01). Numbered chain entries (spine2, neck1, finger
	/// links) only match the same chain level across rigs; cross-level
	/// guesses are deliberately not made.</description>
	/// </item>
	/// <item>
	/// <description>Structural → <see cref="EMappingConfidence.Low"/>: a
	/// strict single-child chain between two confidently mapped bones maps
	/// in order.</description>
	/// </item>
	/// </list>
		/// <para>
		/// Clavicle-vs-arm "shoulder" disambiguation is topological, checked
		/// in this order (first hit wins): (1) parent is a spine-chain bone →
		/// clavicle sense; (2) parent is an ambiguous "shoulder" itself →
		/// arm sense (the upper arm hangs off the shoulder blade); (3) an
		/// upperarm or forearm child → arm sense; (4) no hint → the clavicle
		/// sense is preferred per spec, the match is downgraded to
		/// <see cref="EMappingConfidence.Low"/>, and a note is recorded in
		/// the ambiguity list.
		/// </para>
	/// <para>
	/// Duplicate target collisions (two source bones wanting the same target
	/// bone) keep the higher-confidence mapping; the loser is marked
	/// <see cref="EMappingConfidence.Unmapped"/> and the collision is
	/// recorded in the ambiguity list.
	/// </para>
	/// <para>
	/// The mapper never throws on odd input (stray preset ids, duplicate
	/// normalized names, unknown or null profile content): oddities are
	/// dropped or reported through the profile / validation report.
	/// </para>
	/// <para>
	/// Ambiguity notes from the most recent <see cref="AutoMap"/> call are
	/// retained on the instance and folded into the next
	/// <see cref="Validate"/> report. The mapper is not thread-safe; mapping
	/// is an editor-time operation, so the DI registration is a singleton.
	/// </para>
	/// </remarks>
	public sealed class BoneMapper : IBoneMapper
	{
		/// <summary>Separators that split a bone name into tokens.</summary>
		private static readonly char[] _separators =
			{ ' ', '_', '.', ':', '-' };

		/// <summary>
		/// Known rig prefixes, dropped from the token list during
		/// normalization.
		/// </summary>
		private static readonly HashSet<string> _prefixTokens =
			new HashSet<string>(StringComparer.Ordinal)
			{
				"mixamorig",
				"mixamorig1",
				"bip01",
				"bip001",
				"bip"
			};

		private static readonly HashSet<string> _hipsSet =
			Set("hips", "pelvis");

		private static readonly HashSet<string> _headSet =
			Set("head");

		private static readonly HashSet<string> _clavicleSet =
			Set("clavicle");

		private static readonly HashSet<string> _upperarmSet =
			Set("upperarm", "arm");

		private static readonly HashSet<string> _forearmSet =
			Set("forearm", "elbow", "lowerarm");

		private static readonly HashSet<string> _handSet =
			Set("hand", "wrist");

		private static readonly HashSet<string> _thighSet =
			Set("thigh", "upleg", "upperleg");

		private static readonly HashSet<string> _calfSet =
			Set("calf", "shin", "knee", "lowerleg");

		// Note: the bare "leg" token is deliberately NOT a calf synonym —
		// unguessable limb segments stay unmapped per the never-guess rule.

		private static readonly HashSet<string> _footSet =
			Set("foot", "ankle");

		private static readonly HashSet<string> _ballSet =
			Set("ball", "toe", "toes", "toebase");

		// Finger segment families in proximal→distal order; the array index
		// is the chain level used for same-level matching.
		private static readonly string[][] _fingerSegmentSets =
		{
			new[] { "proximal", "1", "01" },
			new[] { "intermediate", "2", "02" },
			new[] { "distal", "3", "03" }
		};

		private static readonly string[] _fingerNames =
			{ "thumb", "index", "middle", "ring", "pinky" };

		private readonly List<string> _lastAmbiguities = new List<string>();

		#region IBoneMapper

		/// <inheritdoc/>
		public BoneMappingProfile AutoMap(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile preset = null)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			_lastAmbiguities.Clear();

			// --- Target-side indices ---

			var targetIndexByName =
				new Dictionary<string, int>(target.BoneCount, StringComparer.Ordinal);

			var targetIndexByNormalized =
				new Dictionary<string, int>(target.BoneCount, StringComparer.Ordinal);

			var targetConcepts = new BoneConcept[target.BoneCount];

			for (int i = 0; i < target.BoneCount; i++)
			{
				string name = ResolveName(target.Bones[i]);

				if (!targetIndexByName.ContainsKey(name))
				{
					targetIndexByName.Add(name, i);
				}

				string normalized = NormalizeName(name);

				if (normalized.Length > 0
					&& !targetIndexByNormalized.ContainsKey(normalized))
				{
					targetIndexByNormalized.Add(normalized, i);
				}

				targetConcepts[i] = IdentifyConcept(name);
			}

			// --- Per-bone mapping pass (one entry per source bone) ---

			int boneCount = source.BoneCount;

			var entries = new BoneMappingEntry[boneCount];

			for (int i = 0; i < boneCount; i++)
			{
				entries[i] = new BoneMappingEntry
				{
					SourceBoneId = source.Bones[i].Id,
					TargetBoneId = null,
					Confidence = EMappingConfidence.Unmapped,
					Weight = 1f
				};
			}

			// Reverse index: which source bone currently owns which target
			// bone (target bone index → source bone index), for the
			// duplicate target collision resolution.
			var ownerByTargetIndex = new Dictionary<int, int>();

			for (int sourceIndex = 0; sourceIndex < boneCount; sourceIndex++)
			{
				BoneDefinition sourceBone = source.Bones[sourceIndex];

				// 1. Preset seed.
				BoneMappingEntry? presetEntry =
					FindPresetEntry(preset, sourceBone.Id);

				if (presetEntry.HasValue
					&& presetEntry.Value.TargetBoneId != null
					&& source.IndexOf(presetEntry.Value.SourceBoneId) >= 0
					&& target.IndexOf(presetEntry.Value.TargetBoneId) >= 0)
				{
					TryClaim(
						source,
						target,
						sourceIndex,
						target.IndexOf(presetEntry.Value.TargetBoneId),
						presetEntry.Value.Confidence,
						presetEntry.Value.Weight,
						entries,
						ownerByTargetIndex);

					continue;
				}

				string sourceName = ResolveName(sourceBone);

				// 2. Exact name match.
				if (targetIndexByName.TryGetValue(sourceName, out int targetIndex))
				{
					TryClaim(
						source,
						target,
						sourceIndex,
						targetIndex,
						EMappingConfidence.High,
						1f,
						entries,
						ownerByTargetIndex);

					continue;
				}

				// 3. Normalized match.
				string normalized = NormalizeName(sourceName);

				if (normalized.Length > 0
					&& targetIndexByNormalized.TryGetValue(normalized, out targetIndex))
				{
					TryClaim(
						source,
						target,
						sourceIndex,
						targetIndex,
						EMappingConfidence.High,
						1f,
						entries,
						ownerByTargetIndex);

					continue;
				}

				// 4. Synonym table.
				BoneConcept sourceConcept = IdentifyConcept(sourceName);

				if (!sourceConcept.IsKnown)
				{
					continue;
				}

				EMappingConfidence confidence = EMappingConfidence.Medium;

				bool recordedShoulderNote = false;

				targetIndex = -1;

				for (int i = 0; i < target.BoneCount; i++)
				{
					EMappingConfidence candidateConfidence = confidence;

					bool candidateShoulderNote = false;

					if (!ConceptsEquivalent(
							sourceConcept,
							source,
							sourceIndex,
							targetConcepts[i],
							target,
							i,
							ref candidateConfidence,
							ref candidateShoulderNote))
					{
						continue;
					}

					targetIndex = i;
					confidence = candidateConfidence;
					recordedShoulderNote = candidateShoulderNote;

					break;
				}

				if (targetIndex < 0)
				{
					continue;
				}

				if (recordedShoulderNote)
				{
					_lastAmbiguities.Add(
						$"Ambiguous 'shoulder' name: no topology hint for " +
						$"the clavicle-vs-arm sense while matching source bone " +
						$"'{sourceBone.Id}' against target " +
						$"'{target.Bones[targetIndex].Id}'; matched at Low " +
						$"confidence per the prefer-clavicle rule.");
				}

				TryClaim(
					source,
					target,
					sourceIndex,
					targetIndex,
					confidence,
					1f,
					entries,
					ownerByTargetIndex);
			}

			// 5. Structural: strict single-child chains between confidently
			// mapped endpoints map in order.
			ApplyStructuralMatching(
				source,
				target,
				entries,
				ownerByTargetIndex);

			// --- Assemble the profile ---

			float hipScale = 1f;

			if (source.HipsRestHeight > 0f && target.HipsRestHeight > 0f)
			{
				hipScale = target.HipsRestHeight / source.HipsRestHeight;
			}

			return new BoneMappingProfile
			{
				Name = $"{source.RootBoneId} -> {target.RootBoneId}",
				SourceSkeletonFingerprint =
					BoneMappingProfile.ComputeFingerprint(source),
				TargetSkeletonFingerprint =
					BoneMappingProfile.ComputeFingerprint(target),
				Entries = entries,
				RootMotion = new RootMotionSettings(),
				HipTranslationScale = hipScale,
				OverrideHipScale = false,
				ChainMappings = new ChainMapping[0]
			};
		}

		/// <inheritdoc/>
		public MappingValidationReport Validate(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			var conflicts = new List<string>();

			var unmappedDeforming = new List<string>();

			// Per-source-bone lookup of the winning entry. Stray or
			// duplicated ids are reported and skipped.
			var targetIndexBySourceIndex = new Dictionary<int, int>();

			BoneMappingEntry[] profileEntries =
				profile.Entries ?? new BoneMappingEntry[0];

			for (int i = 0; i < profileEntries.Length; i++)
			{
				BoneMappingEntry entry = profileEntries[i];

				int sourceIndex =
					entry.SourceBoneId != null
						? source.IndexOf(entry.SourceBoneId)
						: -1;

				if (sourceIndex < 0)
				{
					conflicts.Add(
						$"Entry #{i} references unknown source bone " +
						$"'{entry.SourceBoneId ?? "<null>"}'.");

					continue;
				}

				if (targetIndexBySourceIndex.ContainsKey(sourceIndex))
				{
					conflicts.Add(
						$"Duplicate entries for source bone " +
						$"'{entry.SourceBoneId}'.");

					continue;
				}

				if (entry.TargetBoneId == null)
				{
					continue;
				}

				int targetIndex = target.IndexOf(entry.TargetBoneId);

				if (targetIndex < 0)
				{
					conflicts.Add(
						$"Source bone '{entry.SourceBoneId}' maps to unknown " +
						$"target bone '{entry.TargetBoneId}'.");

					continue;
				}

				targetIndexBySourceIndex.Add(sourceIndex, targetIndex);
			}

			// Coverage + unmapped deforming bones.
			int mappedCount = 0;

			for (int i = 0; i < source.BoneCount; i++)
			{
				if (targetIndexBySourceIndex.ContainsKey(i))
				{
					mappedCount++;
				}
				else
				{
					BoneDefinition bone = source.Bones[i];

					if (bone.Role == BoneRole.Deforming
						&& bone.RetargetEnabled)
					{
						unmappedDeforming.Add(bone.Id);
					}
				}
			}

			float coverage = source.BoneCount == 0
				? 100f
				: 100f * mappedCount / source.BoneCount;

			// Hierarchy conflicts (conservative, precise definition): for
			// each mapped source bone S (→ target T), walk S's ancestors to
			// the NEAREST one A that is also mapped (→ TA). When T does not
			// descend from TA, the two mapped pairs contradict each other.
			// Only direct ancestor relations are checked: the descendant
			// relation is transitive along a chain, so a consistent
			// per-pair mapping implies a consistent whole, and unmapped
			// intermediate bones never flag.
			foreach (KeyValuePair<int, int> pair in targetIndexBySourceIndex)
			{
				int sourceIndex = pair.Key;
				int targetIndex = pair.Value;

				int nearestMappedAncestorSource = -1;
				int nearestMappedAncestorTarget = -1;

				foreach (int ancestor in source.Ancestors(sourceIndex))
				{
					if (targetIndexBySourceIndex.TryGetValue(
							ancestor,
							out int ancestorTarget))
					{
						nearestMappedAncestorSource = ancestor;
						nearestMappedAncestorTarget = ancestorTarget;

						break;
					}
				}

				if (nearestMappedAncestorSource < 0)
				{
					continue;
				}

				if (!target.IsDescendantOf(
						targetIndex,
						nearestMappedAncestorTarget))
				{
					conflicts.Add(
						$"Hierarchy conflict: source bone " +
						$"'{source.Bones[sourceIndex].Id}' maps to " +
						$"'{target.Bones[targetIndex].Id}', but its nearest " +
						$"mapped source ancestor " +
						$"'{source.Bones[nearestMappedAncestorSource].Id}' " +
						$"maps to " +
						$"'{target.Bones[nearestMappedAncestorTarget].Id}', " +
						$"which is not an ancestor of the bone's target.");
				}
			}

			return new MappingValidationReport
			{
				Coverage = coverage,
				UnmappedDeformingBones = unmappedDeforming.ToArray(),
				AmbiguousMatches = _lastAmbiguities.ToArray(),
				CyclesOrHierarchyConflicts = conflicts.ToArray()
			};
		}

		#endregion

		#region Preset seed

		private static BoneMappingEntry? FindPresetEntry(
			BoneMappingProfile preset,
			string sourceBoneId)
		{
			if (preset == null || preset.Entries == null)
			{
				return null;
			}

			foreach (BoneMappingEntry entry in preset.Entries)
			{
				if (entry.SourceBoneId == sourceBoneId)
				{
					return entry;
				}
			}

			return null;
		}

		#endregion

		#region Duplicate target collision resolution

		/// <summary>
		/// Attempts to map <paramref name="sourceIndex"/> to
		/// <paramref name="targetIndex"/>, resolving duplicate target
		/// collisions by confidence (higher wins; on a tie the earlier
		/// source bone wins). The loser is (or stays) unmapped and the
		/// collision is recorded.
		/// </summary>
		private void TryClaim(
			SkeletonModel source,
			SkeletonModel target,
			int sourceIndex,
			int targetIndex,
			EMappingConfidence confidence,
			float weight,
			BoneMappingEntry[] entries,
			Dictionary<int, int> ownerByTargetIndex)
		{
			if (ownerByTargetIndex.TryGetValue(targetIndex, out int ownerIndex))
			{
				BoneMappingEntry ownerEntry = entries[ownerIndex];

				// A challenger loses the collision outright when its target
				// is already owned by that target's own exact/normalized
				// twin: the name-identical pairing has maximum precedence
				// over any cross-name heuristic (preset, synonym,
				// structural). The twin itself is not subject to this rule
				// (it claims with the exact/normalized rule's precedence).
				bool ownerIsNameTwin = ownerEntry.TargetBoneId != null
					&& ownerIndex != sourceIndex
					&& NormalizeName(ResolveName(source.Bones[ownerIndex]))
						== NormalizeName(ResolveName(target.Bones[targetIndex]));

				if (ownerIsNameTwin
					&& confidence > ownerEntry.Confidence)
				{
					return;
				}

				// A shoulder-ambiguity fallback owner (Low) yields to any
				// challenger: the prefer-clavicle default is a guess, not a
				// claim. (Detected by confidence: every Low at claim time is
				// either the noted shoulder fallback or a structural fill,
				// both of which yield.)
				bool ownerIsLowGuess =
					ownerEntry.Confidence == EMappingConfidence.Low;

				bool newMappingWins =
					confidence < ownerEntry.Confidence
					|| ownerIsLowGuess;

				int winnerIndex = newMappingWins ? sourceIndex : ownerIndex;
				int loserIndex = newMappingWins ? ownerIndex : sourceIndex;

				EMappingConfidence winnerConfidence =
					newMappingWins ? confidence : ownerEntry.Confidence;

				_lastAmbiguities.Add(
					$"Duplicate target collision: source bones " +
					$"'{source.Bones[winnerIndex].Id}' and " +
					$"'{source.Bones[loserIndex].Id}' both map to target bone " +
					$"'{target.Bones[targetIndex].Id}'; kept the " +
					$"{winnerConfidence} confidence mapping, " +
					$"'{source.Bones[loserIndex].Id}' is left unmapped.");

				if (!newMappingWins)
				{
					// The incumbent stays; the challenger is already
					// unmapped in the entries array.
					return;
				}

				// Evict the incumbent.
				entries[ownerIndex].TargetBoneId = null;
				entries[ownerIndex].Confidence = EMappingConfidence.Unmapped;
			}

			entries[sourceIndex].TargetBoneId = target.Bones[targetIndex].Id;
			entries[sourceIndex].Confidence = confidence;
			entries[sourceIndex].Weight = weight;

			ownerByTargetIndex[targetIndex] = sourceIndex;
		}

		#endregion

		#region Normalization

		/// <summary>
		/// Normalized form of a bone name: lowercase, split on separators,
		/// known rig prefix tokens dropped, a single leading OR trailing side
		/// token (<c>left</c>/<c>l</c> or <c>right</c>/<c>r</c>) unified to
		/// the canonical <c>l</c>/<c>r</c> prefix, the remaining tokens
		/// concatenated.
		/// </summary>
		private static string NormalizeName(string name)
		{
			string side;
			string body;

			Tokenize(name, out side, out body);

			return side + body;
		}

		/// <summary>
		/// Splits a bone name into the canonical side prefix
		/// (<c>"l"</c>/<c>"r"</c>/<c>""</c>) and the concatenated body tokens.
		/// </summary>
		/// <remarks>
		/// Side markers are recognized as a leading or trailing token
		/// (<c>left arm</c>, <c>arm.l</c>) and as a leading <c>left</c>/
		/// <c>right</c> prefix fused into the first body token (the
		/// separator-less Mixamo form <c>leftupleg</c>). A lone side token
		/// is a body, not a side marker.
		/// </remarks>
		private static void Tokenize(
			string name,
			out string side,
			out string body)
		{
			side = string.Empty;
			body = string.Empty;

			if (string.IsNullOrEmpty(name))
			{
				return;
			}

			string[] tokens = name
				.ToLowerInvariant()
				.Split(_separators, StringSplitOptions.RemoveEmptyEntries);

			var bodyTokens = new List<string>(tokens.Length);

			foreach (string token in tokens)
			{
				if (_prefixTokens.Contains(token))
				{
					continue;
				}

				bodyTokens.Add(token);
			}

			if (bodyTokens.Count == 0)
			{
				return;
			}

			string first = bodyTokens[0];
			string last = bodyTokens[bodyTokens.Count - 1];

			if (bodyTokens.Count > 1 && IsSideToken(first, out side))
			{
				bodyTokens.RemoveAt(0);
			}
			else if (bodyTokens.Count > 1 && IsSideToken(last, out side))
			{
				bodyTokens.RemoveAt(bodyTokens.Count - 1);
			}
			else if (TryStripFusedSidePrefix(ref first, out side))
			{
				bodyTokens[0] = first;
			}

			body = string.Concat(bodyTokens);
		}

		/// <summary>
		/// Strips a leading <c>left</c>/<c>right</c> prefix fused into a
		/// token (e.g. <c>"leftupleg"</c> → side <c>"l"</c>, token
		/// <c>"upleg"</c>).
		/// </summary>
		private static bool TryStripFusedSidePrefix(ref string token, out string side)
		{
			if (token.Length > "left".Length
				&& token.StartsWith("left", StringComparison.Ordinal))
			{
				token = token.Substring("left".Length);
				side = "l";

				return true;
			}

			if (token.Length > "right".Length
				&& token.StartsWith("right", StringComparison.Ordinal))
			{
				token = token.Substring("right".Length);
				side = "r";

				return true;
			}

			side = string.Empty;

			return false;
		}

		private static bool IsSideToken(string token, out string side)
		{
			switch (token)
			{
				case "left":
				case "l":
					side = "l";
					return true;

				case "right":
				case "r":
					side = "r";
					return true;

				default:
					side = string.Empty;
					return false;
			}
		}

		#endregion

		#region Synonym concepts

		/// <summary>
		/// Semantic concept of a bone for the synonym table.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <c>Family</c>: concept family (hips, spine chain, arm segment,
		/// finger, …) or <c>null</c> when the bone name is unknown to the
		/// table.
		/// </para>
		/// <para>
		/// <c>Level</c>: chain level within numbered families (spine chain,
		/// neck chain, finger segments); -1 for unnumbered families.
		/// Cross-level matching is deliberately not attempted.
		/// </para>
		/// <para>
		/// <c>Side</c>: 'l', 'r', or '\0' for side-less (axial) bones.
		/// </para>
		/// <para>
		/// <c>ShoulderAmbiguousSense</c>: the token was the ambiguous bare
		/// "shoulder": its clavicle-vs-arm sense is unresolved until
		/// topology is consulted.
		/// </para>
		/// </remarks>
		private readonly struct BoneConcept
		{
			public readonly string Family;
			public readonly int Level;
			public readonly char Side;
			public readonly bool ShoulderAmbiguousSense;

			public BoneConcept(
				string family,
				int level,
				char side,
				bool shoulderAmbiguousSense)
			{
				Family = family;
				Level = level;
				Side = side;
				ShoulderAmbiguousSense = shoulderAmbiguousSense;
			}

			public bool IsKnown
			{
				get => Family != null;
			}
		}

		private static HashSet<string> Set(params string[] values)
		{
			return new HashSet<string>(values, StringComparer.Ordinal);
		}

		/// <summary>
		/// Identifies the synonym concept of a bone name, or an unknown
		/// concept when the name is not in the table.
		/// </summary>
		private static BoneConcept IdentifyConcept(string name)
		{
			string sideToken;
			string body;

			Tokenize(name, out sideToken, out body);

			if (body.Length == 0)
			{
				return default;
			}

			char side = sideToken.Length > 0 ? sideToken[0] : '\0';

			string normalized = body;

			// Axial concepts.
			if (side == '\0')
			{
				if (_hipsSet.Contains(normalized))
				{
					return new BoneConcept("hips", -1, '\0', false);
				}

				if (_headSet.Contains(normalized))
				{
					return new BoneConcept("head", -1, '\0', false);
				}

				int chainLevel = ChainLevel(normalized, "spine", "chest", "upperchest");

				if (chainLevel >= 0)
				{
					return new BoneConcept("spinechain", chainLevel, '\0', false);
				}

				chainLevel = ChainLevel(normalized, "neck");

				if (chainLevel >= 0)
				{
					return new BoneConcept("neckchain", chainLevel, '\0', false);
				}
			}

			// The ambiguous bare "shoulder": sense resolved by topology at
			// match time.
			if (normalized == "shoulder")
			{
				return new BoneConcept("shoulder", -1, side, true);
			}

			if (side != '\0')
			{
				if (_clavicleSet.Contains(normalized))
				{
					return new BoneConcept("clavicle", -1, side, false);
				}

				if (_upperarmSet.Contains(normalized))
				{
					return new BoneConcept("upperarm", -1, side, false);
				}

				if (_forearmSet.Contains(normalized))
				{
					return new BoneConcept("forearm", -1, side, false);
				}

				if (_handSet.Contains(normalized))
				{
					return new BoneConcept("hand", -1, side, false);
				}

				if (_thighSet.Contains(normalized))
				{
					return new BoneConcept("thigh", -1, side, false);
				}

				if (_calfSet.Contains(normalized))
				{
					return new BoneConcept("calf", -1, side, false);
				}

				if (_footSet.Contains(normalized))
				{
					return new BoneConcept("foot", -1, side, false);
				}

				if (_ballSet.Contains(normalized))
				{
					return new BoneConcept("ball", -1, side, false);
				}

				// Numbered variant: "toe0", "toe1" (Biped "L Toe0").
				if (normalized.StartsWith("toe", StringComparison.Ordinal)
					&& normalized.Length > "toe".Length
					&& int.TryParse(normalized.Substring("toe".Length), out _))
				{
					return new BoneConcept("ball", -1, side, false);
				}

				BoneConcept finger = IdentifyFinger(normalized, side);

				if (finger.IsKnown)
				{
					return finger;
				}
			}

			return default;
		}

		/// <summary>
		/// Chain level of a numbered axial chain token
		/// (<c>spine0..n</c>/<c>chest</c>/<c>upperchest</c> and
		/// <c>neck0..n</c>); -1 when the token is not part of the chain.
		/// </summary>
		/// <remarks>
		/// Levels: bare "spine" = 0, "spine" + digits = the parsed number,
		/// "chest" = 2, "upperchest" = 3 (the conventional Mixamo ordering
		/// Spine/Spine1/Spine2 ≡ chest). "neck" = 0, "neck" + digits = the
		/// parsed number.
		/// </remarks>
		private static int ChainLevel(
			string token,
			string baseName,
			string aliasLevel2 = null,
			string aliasLevel3 = null)
		{
			if (token == baseName)
			{
				return 0;
			}

			if (aliasLevel2 != null && token == aliasLevel2)
			{
				return 2;
			}

			if (aliasLevel3 != null && token == aliasLevel3)
			{
				return 3;
			}

			if (token.StartsWith(baseName, StringComparison.Ordinal)
				&& token.Length > baseName.Length)
			{
				string digits = token.Substring(baseName.Length);

				if (int.TryParse(digits, out int level))
				{
					return level;
				}
			}

			return -1;
		}

		/// <summary>
		/// Finger concept: an optional "hand" prefix (the Mixamo
		/// "lefthandthumb1" form), then one of thumb/index/middle/ring/pinky,
		/// then a segment token: proximal/intermediate/distal, a numbered
		/// variant (1/01/2/02/3/03), or a trailing digit group ("thumb01" ≡
		/// intermediate). Biped-style <c>finger0..n</c> tokens map to the
		/// generic "finger" family (which matches any named finger at the
		/// same level — the digit distinguishes the finger, which the table
		/// deliberately ignores).
		/// </summary>
		private static BoneConcept IdentifyFinger(string token, char side)
		{
			// Biped-style "finger0..4" tokens (any segment level 0).
			if (token.StartsWith("finger", StringComparison.Ordinal)
				&& token.Length > "finger".Length
				&& int.TryParse(token.Substring("finger".Length), out _))
			{
				return new BoneConcept("finger", 0, side, false);
			}

			// Mixamo "…handthumb…" form.
			if (token.StartsWith("hand", StringComparison.Ordinal)
				&& token.Length > "hand".Length)
			{
				token = token.Substring("hand".Length);
			}

			foreach (string finger in _fingerNames)
			{
				if (!token.StartsWith(finger, StringComparison.Ordinal)
					|| token.Length == finger.Length)
				{
					continue;
				}

				string segment = token.Substring(finger.Length);

				for (int level = 0; level < _fingerSegmentSets.Length; level++)
				{
					foreach (string segmentToken in _fingerSegmentSets[level])
					{
						if (segment == segmentToken)
						{
							return new BoneConcept(
								"finger:" + finger,
								level,
								side,
								false);
						}
					}
				}

				// Trailing digit group: "thumb01", "index2".
				if (segment.Length > 0
					&& int.TryParse(segment, out int digitLevel)
					&& digitLevel >= 1
					&& digitLevel <= _fingerSegmentSets.Length)
				{
					return new BoneConcept(
						"finger:" + finger,
						digitLevel - 1,
						side,
						false);
				}
			}

			return default;
		}

		/// <summary>
		/// Synonym equivalence between a source concept and a target
		/// concept, applying the clavicle-vs-arm "shoulder" topology rule on
		/// both sides.
		/// </summary>
		/// <remarks>
		/// Shoulder rule: see <see cref="ResolveShoulderSense"/> for the
		/// clavicle-vs-arm topology rule. Numbered chains (spine chain, neck
		/// chain, finger segments) only match the same level.
		/// </remarks>
		private static bool ConceptsEquivalent(
			BoneConcept source,
			SkeletonModel sourceSkeleton,
			int sourceIndex,
			BoneConcept target,
			SkeletonModel targetSkeleton,
			int targetIndex,
			ref EMappingConfidence confidence,
			ref bool recordedShoulderNote)
		{
			if (!source.IsKnown || !target.IsKnown)
			{
				return false;
			}

			// Side must match — except that a sideless ambiguous "shoulder"
			// token (bare "Shoulder" with no L/R marker) may pair with a
			// sided counterpart: the topology rule resolves the
			// clavicle-vs-arm sense, and the sided side provides the side
			// (the ambiguity being resolved is clavicle-vs-arm, not
			// left-vs-right; ResolveShoulderSense inherits side for its
			// topology hints the same way).
			bool sidesCompatible =
				source.Side == target.Side
				|| (source.Side == '\0' && source.ShoulderAmbiguousSense)
				|| (target.Side == '\0' && target.ShoulderAmbiguousSense);

			if (!sidesCompatible)
			{
				return false;
			}

			string sourceFamily = ResolveShoulderSense(
				source,
				sourceSkeleton,
				sourceIndex,
				ref confidence,
				ref recordedShoulderNote);

			if (sourceFamily == null)
			{
				return false;
			}

			string targetFamily = ResolveShoulderSense(
				target,
				targetSkeleton,
				targetIndex,
				ref confidence,
				ref recordedShoulderNote);

			if (targetFamily == null)
			{
				return false;
			}

			if (!FamiliesEquivalent(sourceFamily, targetFamily))
			{
				return false;
			}

			if (source.Level != target.Level)
			{
				return false;
			}

			return true;
		}

		/// <summary>
		/// Family equivalence: exact equality, plus the Biped-style generic
		/// "finger" concept (from <c>finger0..n</c> tokens, which do not
		/// distinguish thumb/index/…) matching any named
		/// <c>finger:&lt;name&gt;</c> concept at the same level.
		/// </summary>
		private static bool FamiliesEquivalent(string sourceFamily, string targetFamily)
		{
			if (sourceFamily == targetFamily)
			{
				return true;
			}

			return (sourceFamily == "finger"
					&& targetFamily.StartsWith("finger:", StringComparison.Ordinal))
				|| (targetFamily == "finger"
					&& sourceFamily.StartsWith("finger:", StringComparison.Ordinal));
		}

		/// <summary>
		/// Resolves the effective family of a concept, applying the
		/// clavicle-vs-arm topology rule to ambiguous "shoulder" tokens.
		/// Returns <c>null</c> when the concept cannot participate.
		/// </summary>
		private static string ResolveShoulderSense(
			BoneConcept concept,
			SkeletonModel skeleton,
			int index,
			ref EMappingConfidence confidence,
			ref bool recordedShoulderNote)
		{
			if (!concept.ShoulderAmbiguousSense)
			{
				return concept.Family;
			}

			// A bare "shoulder" token may carry no side token at all
			// (e.g. "Shoulder" hanging under "mixamorig:LeftShoulder"). For
			// the topology rules below, a sideless ambiguous bone inherits
			// its sided relatives' side — the ambiguity to resolve is
			// clavicle-vs-arm, not left-vs-right.
			bool SideMatches(char otherSide)
			{
				return concept.Side == '\0'
					|| otherSide == '\0'
					|| otherSide == concept.Side;
			}

			// Topology rule, clavicle-vs-arm "shoulder" (first hit wins):
			// 1. parent is a spine-chain bone → clavicle sense (e.g. the
			//    Mixamo "LeftShoulder" hangs off "Spine2");
			// 2. parent is an ambiguous "shoulder" itself → arm sense (the
			//    upper arm hangs off the shoulder blade);
			// 3. an upperarm or forearm child → arm sense (the bone drives
			//    the arm below it);
			// 4. no hint → prefer clavicle (per spec), downgrade to Low and
			//    record an ambiguity note.

			int parentIndex = skeleton.Bones[index].ParentIndex;

			if (parentIndex >= 0)
			{
				BoneConcept parentConcept =
					IdentifyConcept(ResolveName(skeleton.Bones[parentIndex]));

				if (parentConcept.IsKnown
					&& parentConcept.Family == "spinechain")
				{
					return "clavicle";
				}

				if (parentConcept.IsKnown
					&& parentConcept.ShoulderAmbiguousSense
					&& SideMatches(parentConcept.Side))
				{
					return "upperarm";
				}
			}

			foreach (int descendant in skeleton.Descendants(index))
			{
				if (skeleton.Bones[descendant].ParentIndex != index)
				{
					continue;
				}

				BoneConcept childConcept =
					IdentifyConcept(ResolveName(skeleton.Bones[descendant]));

				if (childConcept.IsKnown
					&& !childConcept.ShoulderAmbiguousSense
					&& (childConcept.Family == "upperarm"
						|| childConcept.Family == "forearm")
					&& SideMatches(childConcept.Side))
				{
					return "upperarm";
				}
			}

			confidence = EMappingConfidence.Low;
			recordedShoulderNote = true;

			return "clavicle";
		}

		#endregion

		#region Structural matching

		/// <summary>
		/// Structural pass: maps strict single-child chains that lie between
		/// two confidently mapped bones (manual or high confidence), in
		/// order, at <see cref="EMappingConfidence.Low"/> confidence.
		/// </summary>
		/// <remarks>
		/// For every confidently mapped source bone A (→ TA), descendants
		/// are walked in topological order; whenever a mapped descendant B
		/// (→ TB) is reached, the interiors of the paths frontier→B and
		/// its-target→TB are paired when both are strict single-child chains
		/// with at least one unmapped bone on each side. Surplus bones on
		/// the longer side stay unmapped (they are chain-fill material).
		/// The walk then continues from B, so runs of consecutive chains
		/// (spine1→spine2→neck…) each get their own structural pass.
		/// </remarks>
		private void ApplyStructuralMatching(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingEntry[] entries,
			Dictionary<int, int> ownerByTargetIndex)
		{
			for (int a = 0; a < source.BoneCount; a++)
			{
				if (!IsConfidentlyMapped(entries[a]))
				{
					continue;
				}

				int ta = target.IndexOf(entries[a].TargetBoneId);

				if (ta < 0)
				{
					continue;
				}

				// Current mapped frontier on this descendant walk.
				int frontierSource = a;
				int frontierTarget = ta;

				foreach (int b in source.Descendants(a))
				{
					if (entries[b].TargetBoneId == null)
					{
						continue;
					}

					int tb = target.IndexOf(entries[b].TargetBoneId);

					if (tb < 0)
					{
						continue;
					}

					TryMatchChainBetween(
						source,
						target,
						entries,
						ownerByTargetIndex,
						frontierSource,
						frontierTarget,
						b,
						tb);

					frontierSource = b;
					frontierTarget = tb;
				}
			}
		}

		/// <summary>
		/// Maps the strict single-child interiors between two mapped
		/// endpoint pairs when both sides have the required shape.
		/// </summary>
		/// <remarks>
		/// Deviation from the strictest reading of the spec: the chain
		/// interiors map in MIN-LENGTH order (a longer target interior is
		/// chain-fill material and its surplus stays unmapped); a strict
		/// equal-lengths-only rule would make the pass nearly useless on
		/// real rigs.
		/// </remarks>
		private void TryMatchChainBetween(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingEntry[] entries,
			Dictionary<int, int> ownerByTargetIndex,
			int sourceStart,
			int targetStart,
			int sourceEnd,
			int targetEnd)
		{
			if (sourceStart == sourceEnd || targetStart == targetEnd)
			{
				return;
			}

			var sourceInterior = CollectStrictChainInterior(
				source,
				sourceStart,
				sourceEnd);

			if (sourceInterior == null || sourceInterior.Count == 0)
			{
				// No strict source chain, or direct parent→child endpoints.
				return;
			}

			var targetInterior = CollectStrictChainInterior(
				target,
				targetStart,
				targetEnd);

			if (targetInterior == null || targetInterior.Count == 0)
			{
				return;
			}

			// Pair the interiors in order, skipping already-mapped bones
			// (a manual preset may own part of a chain).
			int pairCount = System.Math.Min(sourceInterior.Count, targetInterior.Count);

			for (int i = 0; i < pairCount; i++)
			{
				int sourceIndex = sourceInterior[i];

				if (entries[sourceIndex].TargetBoneId != null)
				{
					continue;
				}

				TryClaim(
					source,
					target,
					sourceIndex,
					targetInterior[i],
					EMappingConfidence.Low,
					1f,
					entries,
					ownerByTargetIndex);
			}
		}

		/// <summary>
		/// The bones strictly between <paramref name="start"/> (exclusive)
		/// and <paramref name="end"/> (exclusive) when the path start→end is
		/// a strict single-child chain that actually reaches
		/// <paramref name="end"/>; <c>null</c> otherwise.
		/// </summary>
		private static List<int> CollectStrictChainInterior(
			SkeletonModel skeleton,
			int start,
			int end)
		{
			var interior = new List<int>();

			int current = start;

			while (true)
			{
				int child = SingleChildOf(skeleton, current);

				if (child < 0)
				{
					return null;
				}

				if (child == end)
				{
					return interior;
				}

				if (!skeleton.IsDescendantOf(end, child))
				{
					// The single-child line walks away from end.
					return null;
				}

				interior.Add(child);

				current = child;
			}
		}

		/// <summary>
		/// Index of the single child of <paramref name="boneIndex"/>, or -1
		/// when the bone has zero or multiple children.
		/// </summary>
		private static int SingleChildOf(SkeletonModel skeleton, int boneIndex)
		{
			int child = -1;

			foreach (int descendant in skeleton.Descendants(boneIndex))
			{
				if (skeleton.Bones[descendant].ParentIndex != boneIndex)
				{
					continue;
				}

				if (child >= 0)
				{
					return -1;
				}

				child = descendant;
			}

			return child;
		}

		private static bool IsConfidentlyMapped(BoneMappingEntry entry)
		{
			return entry.TargetBoneId != null
				&& (entry.Confidence == EMappingConfidence.Manual
					|| entry.Confidence == EMappingConfidence.High);
		}

		#endregion

		private static string ResolveName(BoneDefinition bone)
		{
			return bone.Name ?? bone.Id ?? string.Empty;
		}
	}
}
