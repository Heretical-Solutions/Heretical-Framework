using System;
using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// One pinned background thread per attached machine.
	/// The thread is the machine's single writer; it ticks with a budget and
	/// backs off when idle. For long-running background processes.
	/// </summary>
	public sealed class DiligentDedicatedThreadScheduler : IDiligentScheduler, IDisposable
	{
		private sealed class Entry
		{
			public DiligentStackMachine Machine;

			public Thread Thread;

			public volatile bool Stop;
		}

		private readonly List<Entry> entries = new List<Entry>();

		private readonly int budgetPerTick;

		private readonly int idleDelayMs;

		private bool disposed;

		public DiligentDedicatedThreadScheduler(int budgetPerTick = 500, int idleDelayMs = 1)
		{
			this.budgetPerTick = budgetPerTick;

			this.idleDelayMs = idleDelayMs;
		}

		public IReadOnlyList<DiligentStackMachine> Machines
		{
			get
			{
				lock (entries)
				{
					var result = new DiligentStackMachine[entries.Count];

					for (int i = 0; i < entries.Count; i++)
						result[i] = entries[i].Machine;

					return result;
				}
			}
		}

		public void Attach(DiligentStackMachine machine)
		{
			var entry = new Entry { Machine = machine };

			entry.Thread = new Thread(() => DriveLoop(entry))
			{
				IsBackground = true,
				Name = $"DiligentVM-{machine.Handle}"
			};

			lock (entries)
				entries.Add(entry);

			entry.Thread.Start();
		}

		public bool Detach(DiligentStackMachine machine)
		{
			Entry entry = null;

			lock (entries)
			{
				for (int i = 0; i < entries.Count; i++)
				{
					if (entries[i].Machine == machine)
					{
						entry = entries[i];

						entries.RemoveAt(i);

						break;
					}
				}
			}

			if (entry == null)
				return false;

			entry.Stop = true;

			entry.Thread.Join(TimeSpan.FromSeconds(2));

			return true;
		}

		private void DriveLoop(Entry entry)
		{
			while (!entry.Stop)
			{
				int spent;

				try
				{
					spent = entry.Machine.Tick(budgetPerTick);
				}
				catch (Exception)
				{
					spent = 0; // faulted machine surfaces via its own OnFault
				}

				if (spent == 0)
					Thread.Sleep(idleDelayMs);
			}
		}

		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			Entry[] snapshot;

			lock (entries)
			{
				snapshot = entries.ToArray();

				entries.Clear();
			}

			foreach (var entry in snapshot)
			{
				entry.Stop = true;

				entry.Thread.Join(TimeSpan.FromSeconds(2));
			}
		}
	}
}
