using System;

using UnityEngine;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// Watches a <see cref="BlackboardBehaviour"/>'s board and fires
	/// <see cref="OnTriggered"/> once every serialized condition is
	/// satisfied. Latching: once triggered, stays triggered. Subscribes to
	/// the board's change notifications instead of polling, so conditions
	/// are re-evaluated only when something actually changes.
	/// </summary>
	public class BlackboardTriggerBehaviour
		: MonoBehaviour
	{
		[SerializeField]
		private BlackboardBehaviour blackboardBehaviour;

		[SerializeField]
		private SerializedBlackboardCondition[] conditions;

		public bool Triggered { get; private set; }

		public event Action<BlackboardTriggerBehaviour> OnTriggered;

		private void Start()
		{
			if (blackboardBehaviour == null)
			{
				Debug.LogError(
					$"[{nameof(BlackboardTriggerBehaviour)}] BLACKBOARD BEHAVIOUR IS NULL");

				return;
			}

			if (!blackboardBehaviour.IsInitialized)
				blackboardBehaviour.Initialize();

			var board = blackboardBehaviour.Board;

			board.OnChanged += OnBoardChanged;

			Evaluate();
		}

		private void OnDestroy()
		{
			var board = blackboardBehaviour != null
				? blackboardBehaviour.Board
				: null;

			if (board != null)
				board.OnChanged -= OnBoardChanged;
		}

		private void OnBoardChanged(BlackboardChange change)
		{
			Evaluate();
		}

		private void Evaluate()
		{
			if (Triggered)
				return;

			var board = blackboardBehaviour.Board;

			if (board == null)
				return;

			if (conditions != null)
			{
				foreach (var condition in conditions)
				{
					bool satisfied;

					try
					{
						satisfied = condition.TryEvaluate(board);
					}
					catch (BlackboardException exception)
					{
						Debug.LogError(
							$"[{nameof(BlackboardTriggerBehaviour)}] CONDITION EVALUATION FAILED: {exception.Message}");

						return;
					}

					if (!satisfied)
						return;
				}
			}

			Triggered = true;

			OnTriggered?.Invoke(this);
		}
	}
}
