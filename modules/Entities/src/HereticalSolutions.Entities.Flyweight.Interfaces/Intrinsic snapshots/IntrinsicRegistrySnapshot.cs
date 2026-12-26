using System;

using System.Text.Json;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// The captured semantic state of one intrinsic registry: the component
	/// catalog (every registration at capture time), every published record
	/// with its exact definition identity, revision, component values, and
	/// pinned content hash, and the registry allocator state (slot count, the
	/// generation of every slot ever issued, and the free-slot stack, top of
	/// stack first). Operational state is deliberately absent: live reference
	/// counts, outstanding leases, and table row indices are reconstructed at
	/// restore, never serialized. The record payloads are captured verbatim
	/// (records are deeply immutable, so captured values are shared safely);
	/// the pinned content hash lets a restore verify that every payload
	/// reproduces its declared identity before anything is written.
	/// </summary>
	public sealed class IntrinsicRegistrySnapshot
	{
		/// <summary>
		/// The schema version stamped into every captured registry snapshot
		/// and required by every restore. A snapshot carrying any other version
		/// is rejected before any write.
		/// </summary>
		public const int CurrentSchemaVersion = 1;

		private static readonly JsonSerializerOptions PayloadCodecOptions = new JsonSerializerOptions
		{
			IncludeFields = true
		};

		/// <summary>The flyweight snapshot schema version.</summary>
		public int SchemaVersion;

		/// <summary>The issuing registry's epoch (its stable instance identity).</summary>
		public uint RegistryEpoch;

		/// <summary>The captured component registrations, sorted by component schema id.</summary>
		public IntrinsicComponentRegistrationSnapshot[] Registrations;

		/// <summary>The captured published records, sorted by slot.</summary>
		public IntrinsicRecordSnapshot[] Records;

		/// <summary>The slot count at capture time (slots 0 through SlotCount - 1).</summary>
		public int SlotCount;

		/// <summary>The generation of every slot ever issued, indexed by slot.</summary>
		public uint[] Generations;

		/// <summary>The free slots at capture time, top of stack first.</summary>
		public int[] FreeSlots;

		/// <summary>
		/// Encode the snapshot's record component values into the versioned
		/// persistence representation: a JSON array parallel to
		/// <see cref="Records"/>, whose entries are JSON string arrays parallel
		/// to each record's component schema ids, every leaf being the JSON of
		/// one component value serialized through its runtime type. The encoded
		/// string is opaque metadata of the save format; decoding resolves each
		/// leaf through the target registry's own component registrations.
		/// </summary>
		public static string EncodeComponentValues(IntrinsicRegistrySnapshot snapshot)
		{
			if (snapshot == null)
				throw new ArgumentNullException(nameof(snapshot));

			var records = snapshot.Records ?? Array.Empty<IntrinsicRecordSnapshot>();
			var encoded = new string[records.Length][];

			for (int i = 0; i < records.Length; i++)
			{
				var componentIds = records[i].ComponentIds ?? Array.Empty<uint>();
				var values = records[i].ComponentValues;
				var leaves = new string[componentIds.Length];

				for (int j = 0; j < componentIds.Length; j++)
				{
					var value = values != null && j < values.Length ? values[j] : null;

					leaves[j] = value == null
						? "null"
						: JsonSerializer.Serialize(value, value.GetType(), PayloadCodecOptions);
				}

				encoded[i] = leaves;
			}

			return JsonSerializer.Serialize(encoded, PayloadCodecOptions);
		}

		/// <summary>
		/// Decode a persisted component-value encoding into this snapshot's
		/// record component values: every leaf is deserialized through the
		/// component type the supplied resolver returns for its component
		/// schema id (the target registry resolves its own registrations). The
		/// snapshot's records must be mutated in place; the caller supplies a
		/// freshly materialized snapshot. A shape mismatch, an unresolvable
		/// component, or a decoding failure returns false with the honest
		/// reason; nothing is left partially decoded that a later validation
		/// could mistake for complete.
		/// </summary>
		public bool TryDecodeComponentValues(
			string encodedComponentValues,
			Func<uint, Type> resolveComponentType,
			out string failureReason)
		{
			failureReason = null;

			if (resolveComponentType == null)
			{
				failureReason = "A component-type resolver must be supplied to decode snapshot record values.";
				return false;
			}

			if (encodedComponentValues == null)
			{
				failureReason = "The encoded snapshot component values are null.";
				return false;
			}

			string[][] encoded;

			try
			{
				encoded = JsonSerializer.Deserialize<string[][]>(encodedComponentValues, PayloadCodecOptions);
			}
			catch (JsonException exception)
			{
				failureReason = $"The encoded snapshot component values are not valid JSON: {exception.Message}";
				return false;
			}

			var records = Records ?? Array.Empty<IntrinsicRecordSnapshot>();

			if (encoded == null || encoded.Length != records.Length)
			{
				failureReason = $"The encoded snapshot component values carry {encoded?.Length ?? 0} record payload(s); the snapshot declares {records.Length}.";
				return false;
			}

			for (int i = 0; i < records.Length; i++)
			{
				var componentIds = records[i].ComponentIds ?? Array.Empty<uint>();
				var leaves = encoded[i];

				if (leaves == null || leaves.Length != componentIds.Length)
				{
					failureReason = $"Record slot {records[i].Slot} declares {componentIds.Length} component(s) but carries {leaves?.Length ?? 0} encoded payload(s).";
					return false;
				}

				var values = new object[componentIds.Length];

				for (int j = 0; j < componentIds.Length; j++)
				{
					var componentType = resolveComponentType(componentIds[j]);

					if (componentType == null)
					{
						failureReason = $"Component schema id {componentIds[j]} of record slot {records[i].Slot} is not resolvable in the target registry.";
						return false;
					}

					object value = null;

					if (leaves[j] != null)
					{
						try
						{
							value = JsonSerializer.Deserialize(leaves[j], componentType, PayloadCodecOptions);
						}
						catch (JsonException exception)
						{
							failureReason = $"Component schema id {componentIds[j]} of record slot {records[i].Slot} could not be decoded as '{componentType}': {exception.Message}";
							return false;
						}
						catch (NotSupportedException exception)
						{
							failureReason = $"Component schema id {componentIds[j]} of record slot {records[i].Slot} cannot be decoded as '{componentType}': {exception.Message}";
							return false;
						}
					}

					values[j] = value;
				}

				records[i].ComponentValues = values;
			}

			return true;
		}
	}

	/// <summary>
	/// One captured component registration: the component schema id, the
	/// component type name (full name when available), the registration
	/// ordinal, the owning component-ownership domain, and whether a
	/// deep-freeze/canonicalization payload policy was registered. A restore
	/// requires every captured registration to exist identically in the target
	/// registry — the catalog compatibility check.
	/// </summary>
	public sealed class IntrinsicComponentRegistrationSnapshot
	{
		/// <summary>The component schema id (1-based; 0 is reserved).</summary>
		public uint ComponentId;

		/// <summary>The component type name the registration was captured under.</summary>
		public string ComponentType;

		/// <summary>The registration ordinal at capture time.</summary>
		public int Ordinal;

		/// <summary>The owning component-ownership domain.</summary>
		public string OwningDomain;

		/// <summary>Whether a deep-freeze/canonicalization policy was registered.</summary>
		public bool HasPayloadPolicy;
	}

	/// <summary>
	/// One captured published record: the slot and generation of its registry
	/// handle, its exact definition identity and revision, its component
	/// schema ids (sorted ascending) with the captured component values
	/// (parallel), its pinned content hash over the canonical component
	/// encoding, and its owning component-ownership domain.
	/// </summary>
	public sealed class IntrinsicRecordSnapshot
	{
		/// <summary>The registry slot holding the record.</summary>
		public int Slot;

		/// <summary>The slot's generation at capture time.</summary>
		public uint Generation;

		/// <summary>The record's intrinsic definition identity value.</summary>
		public string DefinitionId;

		/// <summary>The record's revision.</summary>
		public uint Revision;

		/// <summary>The record's component schema ids, sorted ascending.</summary>
		public uint[] ComponentIds;

		/// <summary>The captured component values, parallel to ComponentIds.</summary>
		public object[] ComponentValues;

		/// <summary>The pinned SHA-256 content hash over the canonical encoding.</summary>
		public byte[] ContentHash;

		/// <summary>The record's owning component-ownership domain.</summary>
		public string OwningDomain;
	}
}