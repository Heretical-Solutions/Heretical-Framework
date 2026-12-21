using System;

using UnityEngine;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// Shares inspector-authored entries between a carrier and the carrier
	/// it references. When the reference appears, entries are written to
	/// the referenced board; when it disappears or changes, they are
	/// removed from the previous referenced board.
	/// </summary>
	public class BlackboardCarrierSyncBehaviour
		: MonoBehaviour
	{
		[SerializeField]
		private MonoBehaviour carrierReferenceSource;

		[Tooltip("Entries written to this component's own board while a reference is present.")]
		[SerializeField]
		private SerializedBlackboardEntry[] sharedWithSelfWhileReferenced;

		[Tooltip("Entries written to the referenced carrier's board while the reference is present.")]
		[SerializeField]
		private SerializedBlackboardEntry[] sharedWithReferenceWhileReferenced;

		private IBlackboardCarrierReference carrierReference;

		private IBlackboardCarrier lastReferencedCarrier;

		private void Start()
		{
			carrierReference = carrierReferenceSource as IBlackboardCarrierReference;

			if (carrierReference == null)
			{
				Debug.LogError(
					$"[{nameof(BlackboardCarrierSyncBehaviour)}] CARRIER REFERENCE SOURCE DOES NOT IMPLEMENT {nameof(IBlackboardCarrierReference)}");

				return;
			}

			carrierReference.OnReferenceChanged += OnReferenceChanged;

			ApplyReference(carrierReference.ReferencedCarrier);
		}

		private void OnDestroy()
		{
			if (carrierReference != null)
				carrierReference.OnReferenceChanged -= OnReferenceChanged;

			WithdrawSharedEntries();
		}

		private void OnReferenceChanged(IBlackboardCarrierReference reference)
		{
			ApplyReference(reference.ReferencedCarrier);
		}

		private void ApplyReference(IBlackboardCarrier referencedCarrier)
		{
			WithdrawSharedEntries();

			if (referencedCarrier == null)
			{
				lastReferencedCarrier = null;

				return;
			}

			lastReferencedCarrier = referencedCarrier;

			WriteEntries(
				carrierReference.BlackboardBehaviour,
				sharedWithSelfWhileReferenced);

			WriteEntries(
				referencedCarrier.BlackboardBehaviour,
				sharedWithReferenceWhileReferenced);
		}

		private void WithdrawSharedEntries()
		{
			if (lastReferencedCarrier != null)
			{
				RemoveEntries(
					lastReferencedCarrier.BlackboardBehaviour,
					sharedWithReferenceWhileReferenced);
			}

			if (carrierReference != null)
			{
				RemoveEntries(
					carrierReference.BlackboardBehaviour,
					sharedWithSelfWhileReferenced);
			}
		}

		private static void WriteEntries(
			BlackboardBehaviour behaviour,
			SerializedBlackboardEntry[] entries)
		{
			if (behaviour == null || entries == null)
				return;

			if (!behaviour.IsInitialized)
				behaviour.Initialize();

			var board = behaviour.Board;

			foreach (var entry in entries)
			{
				if (!entry.TryParse(out object value))
				{
					Debug.LogError(
						$"[{nameof(BlackboardCarrierSyncBehaviour)}] CANNOT PARSE ENTRY '{entry.KeyName}' ({entry.ValueType}) = '{entry.Value}' — SKIPPING ENTRY");

					continue;
				}

				board.SetObject(
					BlackboardKeyFactory.Create(
						entry.KeyName,
						entry.ValueType.ToSystemType()),
					value);
			}
		}

		private static void RemoveEntries(
			BlackboardBehaviour behaviour,
			SerializedBlackboardEntry[] entries)
		{
			if (behaviour == null || entries == null)
				return;

			var board = behaviour.Board;

			if (board == null)
				return;

			foreach (var entry in entries)
			{
				if (!string.IsNullOrEmpty(entry.KeyName))
					board.Remove(entry.KeyName);
			}
		}
	}
}
