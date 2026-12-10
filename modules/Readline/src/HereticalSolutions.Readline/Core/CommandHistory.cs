using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Ring-buffer-backed command history with cursor navigation and search.
	/// Adding is O(1) amortized; the oldest entry is evicted when at capacity.
	/// </summary>
	public class CommandHistory
		: ICommandHistory
	{
		private readonly string[] buffer;

		private int head;

		private int count;

		// -1 means the cursor is "past the end" (not navigating).
		private int cursor = -1;

		public CommandHistory(int capacity)
		{
			if (capacity <= 0)
			{
				throw new System.ArgumentOutOfRangeException(
					nameof(capacity),
					"Capacity must be positive.");
			}

			Capacity = capacity;

			buffer = new string[capacity];
		}

		/// <inheritdoc/>
		public int Count => count;

		/// <summary>
		/// Gets the maximum number of entries retained.
		/// </summary>
		public int Capacity { get; }

		/// <inheritdoc/>
		public void Add(string command)
		{
			if (string.IsNullOrWhiteSpace(command))
			{
				return;
			}

			// Skip consecutive duplicates.
			if (count > 0
				&& Get(count - 1) == command)
			{
				ResetCursor();

				return;
			}

			int writeIndex = (head + count) % Capacity;

			buffer[writeIndex] = command;

			if (count == Capacity)
			{
				head = (head + 1) % Capacity;
			}
			else
			{
				count++;
			}

			ResetCursor();
		}

		/// <inheritdoc/>
		public bool TryGetPrevious(out string command)
		{
			if (count == 0)
			{
				command = null;

				return false;
			}

			if (cursor == -1)
			{
				cursor = count - 1;
			}
			else if (cursor > 0)
			{
				cursor--;
			}

			command = Get(cursor);

			return true;
		}

		/// <inheritdoc/>
		public bool TryGetNext(out string command)
		{
			if (count == 0
				|| cursor == -1)
			{
				command = null;

				return false;
			}

			cursor++;

			if (cursor >= count)
			{
				ResetCursor();

				command = null;

				return false;
			}

			command = Get(cursor);

			return true;
		}

		/// <inheritdoc/>
		public void ResetCursor()
		{
			cursor = -1;
		}

		/// <inheritdoc/>
		public void Clear()
		{
			System.Array.Clear(buffer, 0, buffer.Length);

			head = 0;

			count = 0;

			ResetCursor();
		}

		/// <inheritdoc/>
		public string[] GetAll()
		{
			var result = new string[count];

			for (int i = 0; i < count; i++)
			{
				result[i] = Get(i);
			}

			return result;
		}

		/// <inheritdoc/>
		public string[] Search(string searchTerm)
		{
			if (string.IsNullOrEmpty(searchTerm))
			{
				return new string[0];
			}

			var matches = new List<string>();

			for (int i = 0; i < count; i++)
			{
				var entry = Get(i);

				if (entry != null
					&& entry.Contains(searchTerm))
				{
					matches.Add(entry);
				}
			}

			return matches.ToArray();
		}

		private string Get(int logicalIndex)
		{
			return buffer[(head + logicalIndex) % Capacity];
		}
	}
}
