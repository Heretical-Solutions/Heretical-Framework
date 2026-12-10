using System;
using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// A bounded, append-only store of console output messages backed by a ring buffer.
	/// Appending is O(1) amortized; the oldest message is evicted when at capacity.
	/// </summary>
	public interface IConsoleOutput
	{
		/// <summary>
		/// Gets the number of messages currently stored.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Gets the maximum number of messages retained.
		/// </summary>
		int Capacity { get; }

		/// <summary>
		/// Appends a message, evicting the oldest if at capacity.
		/// </summary>
		void Append(ConsoleMessage message);

		/// <summary>
		/// Clears all messages.
		/// </summary>
		void Clear();

		/// <summary>
		/// Returns a read-only snapshot of the current messages, oldest to newest.
		/// </summary>
		IReadOnlyList<ConsoleMessage> Snapshot();

		/// <summary>
		/// Raised after a message is appended.
		/// </summary>
		event Action<ConsoleMessage> OnMessageAppended;

		/// <summary>
		/// Raised after the buffer is cleared.
		/// </summary>
		event Action OnCleared;
	}
}
