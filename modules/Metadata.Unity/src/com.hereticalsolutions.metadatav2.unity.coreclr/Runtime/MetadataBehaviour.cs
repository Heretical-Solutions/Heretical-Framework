using System;

using UnityEngine;

namespace HereticalSolutions.Metadata.Unity
{
	/// <summary>
	/// Inspector-authored metadata container. Entries are materialized into
	/// a <see cref="TypeKeyedMetadata"/> on <see cref="Initialize"/>.
	/// <see cref="Initialize"/> is idempotent; repeated calls log a warning
	/// and do nothing.
	/// </summary>
	public class MetadataBehaviour
		: MonoBehaviour
	{
		[SerializeField]
		private SerializedMetadataEntry[] serializedEntries;

		private TypeKeyedMetadata metadata;

		public bool IsInitialized { get; private set; }

		/// <summary>
		/// The materialized container. Null until <see cref="Initialize"/>.
		/// </summary>
		public IMetadata Metadata => metadata;

		/// <summary>
		/// Materializes the inspector entries. Idempotent — subsequent
		/// calls log a warning and do nothing.
		/// </summary>
		public void Initialize()
		{
			if (IsInitialized)
			{
				Debug.LogWarning(
					$"[{nameof(MetadataBehaviour)}] ALREADY INITIALIZED — IGNORING REPEATED INITIALIZE CALL");

				return;
			}

			metadata = new TypeKeyedMetadata(
				serializedEntries?.Length ?? 0);

			if (serializedEntries != null)
			{
				foreach (var entry in serializedEntries)
				{
					if (string.IsNullOrEmpty(entry.TypeName))
						continue;

					var type = Type.GetType(entry.TypeName);

					if (type == null)
					{
						Debug.LogError(
							$"[{nameof(MetadataBehaviour)}] CANNOT RESOLVE TYPE '{entry.TypeName}' — SKIPPING ENTRY");

						continue;
					}

					object value;

					try
					{
						value = Activator.CreateInstance(type);
					}
					catch (Exception exception)
					{
						Debug.LogError(
							$"[{nameof(MetadataBehaviour)}] CANNOT INSTANTIATE '{entry.TypeName}': {exception.Message} — SKIPPING ENTRY");

						continue;
					}

					metadata.Set(type, value);
				}
			}

			IsInitialized = true;
		}

		private void Awake()
		{
			if (!IsInitialized)
				Initialize();
		}
	}
}
