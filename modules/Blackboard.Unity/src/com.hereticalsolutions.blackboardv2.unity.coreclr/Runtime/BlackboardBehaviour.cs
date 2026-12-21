using System;

using UnityEngine;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// Inspector-authored blackboard. Entries are materialized into a pure
	/// C# <see cref="Blackboard"/> on <see cref="Initialize"/>. The board is
	/// exposed as <see cref="IBlackboard"/> + <see cref="IBlackboardWriter"/>
	/// so AI, quests, and tests never touch MonoBehaviour.
	/// <see cref="Initialize"/> is idempotent; repeated calls log a warning
	/// and do nothing.
	/// </summary>
	public class BlackboardBehaviour
		: MonoBehaviour
	{
		[SerializeField]
		private SerializedBlackboardEntry[] serializedEntries;

		[Tooltip("When true, this behaviour creates a scope over the nearest parent BlackboardBehaviour in the hierarchy.")]
		[SerializeField]
		private bool inheritFromParentHierarchy;

		private Blackboard board;

		public bool IsInitialized { get; private set; }

		/// <summary>
		/// The materialized board. Null until <see cref="Initialize"/>.
		/// </summary>
		public Blackboard Board => board;

		/// <summary>
		/// Materializes the inspector entries. Idempotent — subsequent
		/// calls log a warning and do nothing.
		/// </summary>
		public void Initialize()
		{
			if (IsInitialized)
			{
				Debug.LogWarning(
					$"[{nameof(BlackboardBehaviour)}] ALREADY INITIALIZED — IGNORING REPEATED INITIALIZE CALL");

				return;
			}

			Blackboard parent = null;

			if (inheritFromParentHierarchy)
			{
				var parentBehaviour = GetComponentInParent<BlackboardBehaviour>();

				if (parentBehaviour != null && parentBehaviour != this)
				{
					if (!parentBehaviour.IsInitialized)
						parentBehaviour.Initialize();

					parent = parentBehaviour.Board;
				}
			}

			board = parent != null
				? new BlackboardScope(parent)
				: new Blackboard();

			if (serializedEntries != null)
			{
				foreach (var entry in serializedEntries)
				{
					if (!entry.TryParse(out object value))
					{
						Debug.LogError(
							$"[{nameof(BlackboardBehaviour)}] CANNOT PARSE ENTRY '{entry.KeyName}' ({entry.ValueType}) = '{entry.Value}' — SKIPPING ENTRY");

						continue;
					}

					var key = BlackboardKeyFactory.Create(
						entry.KeyName,
						entry.ValueType.ToSystemType());

					board.SetObject(key, value);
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
