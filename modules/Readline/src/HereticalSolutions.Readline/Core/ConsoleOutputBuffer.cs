using System;
using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Ring-buffer-backed bounded store of console output messages.
	/// Append is O(1) amortized; the oldest message is evicted when at capacity.
	/// </summary>
	public class ConsoleOutputBuffer
		: IConsoleOutput
	{
		private readonly ConsoleMessage[] buffer;

		private int head;

		private int count;

		public ConsoleOutputBuffer(int capacity)
		{
			if (capacity <= 0)
			{
				throw new ArgumentOutOfRangeException(
					nameof(capacity),
					"Capacity must be positive.");
			}

			Capacity = capacity;

			buffer = new ConsoleMessage[capacity];
		}

		/// <inheritdoc/>
		public int Count => count;

		/// <inheritdoc/>
		public int Capacity { get; }

		/// <inheritdoc/>
		public event Action<ConsoleMessage> OnMessageAppended;

		/// <inheritdoc/>
		public event Action OnCleared;

		/// <inheritdoc/>
		public void Append(ConsoleMessage message)
		{
			if (message == null)
			{
				return;
			}

			int writeIndex = (head + count) % Capacity;

			buffer[writeIndex] = message;

			if (count == Capacity)
			{
				// Full: evict oldest by advancing head.
				head = (head + 1) % Capacity;
			}
			else
			{
				count++;
			}

			OnMessageAppended?.Invoke(message);
		}

		/// <inheritdoc/>
		public void Clear()
		{
			if (count == 0)
			{
				return;
			}

			Array.Clear(buffer, 0, buffer.Length);

			head = 0;

			count = 0;

			OnCleared?.Invoke();
		}

		/// <inheritdoc/>
		public IReadOnlyList<ConsoleMessage> Snapshot()
		{
			var result = new ConsoleMessage[count];

			for (int i = 0; i < count; i++)
			{
				result[i] = buffer[(head + i) % Capacity];
			}

			return result;
		}
	}
}
