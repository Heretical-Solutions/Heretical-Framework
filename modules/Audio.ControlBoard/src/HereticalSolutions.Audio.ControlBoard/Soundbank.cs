using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Soundbank implementation — loads its entries through the engine's buffer
	/// cache (which is itself ref-counted; bank references nest cleanly).
	/// </summary>
	public class Soundbank : ISoundbank
	{
		private readonly ControlBoard board;
		private readonly List<string> entries;
		private int refCount = 0;
		private bool disposed;

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IReadOnlyList<string> Entries => entries;

		/// <inheritdoc/>
		public bool IsLoaded => refCount > 0;

		/// <inheritdoc/>
		public int RefCount => refCount;

		/// <summary>Creates the bank.</summary>
		public Soundbank(ControlBoard board, string name, IEnumerable<string> entries)
		{
			this.board = board;
			Name = name;
			this.entries = new List<string>(entries ?? throw new ArgumentNullException(nameof(entries)));
		}

		/// <inheritdoc/>
		public void Acquire()
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(Soundbank));

			refCount++;
			if (refCount == 1)
				LoadAll();
		}

		private void LoadAll()
		{
			var driver = board.Engine.ActiveDriver
				?? throw new InvalidOperationException("Soundbank: no active driver");

			foreach (var entry in entries)
			{
				string e = entry;
				board.Engine.Buffers.GetOrAdd(e, () => driver.CreateBufferFromFile(e, e));
			}
		}

		/// <inheritdoc/>
		public void Release()
		{
			if (refCount <= 0)
				return;

			refCount--;
			if (refCount == 0)
			{
				foreach (var entry in entries)
					board.Engine.Buffers.Release(entry);
			}
		}

		/// <inheritdoc/>
		public IBuffer GetBuffer(string entry)
		{
			if (!IsLoaded)
				throw new InvalidOperationException($"Soundbank '{Name}' is not loaded");

			var driver = board.Engine.ActiveDriver;
			return board.Engine.Buffers.GetOrAdd(entry, () => driver.CreateBufferFromFile(entry, entry));
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;
			refCount = 0;
			foreach (var entry in entries)
				board.Engine.Buffers.Release(entry);
		}
	}
}
