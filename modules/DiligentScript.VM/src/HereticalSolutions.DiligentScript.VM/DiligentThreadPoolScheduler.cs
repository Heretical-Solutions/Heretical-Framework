using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Background scheduler: K worker tasks on the thread pool, machines
	/// pinned to exactly one worker (single-writer rule; a machine never runs
	/// concurrently and never migrates mid-tick). Workers tick their machines
	/// round-robin and back off when idle.
	///
	/// Work-stealing note: machines are pinned, not stolen — at this scale a
	/// full work-stealing fiber queue is unnecessary; it would become a
	/// separate framework module if a future load case demands it (C11).
	/// </summary>
	public sealed class DiligentThreadPoolScheduler : IDiligentScheduler, IDisposable
	{
		private readonly List<DiligentStackMachine>[] machinesByWorker;

		private readonly Task[] workers;

		private readonly CancellationTokenSource cancellation = new CancellationTokenSource();

		private readonly int budgetPerTick;

		private readonly int idleDelayMs;

		private int attachCounter;

		private bool disposed;

		public DiligentThreadPoolScheduler(
			int workerCount = 1,
			int budgetPerTick = 500,
			int idleDelayMs = 1)
		{
			if (workerCount < 1)
				workerCount = 1;

			this.budgetPerTick = budgetPerTick;

			this.idleDelayMs = idleDelayMs;

			machinesByWorker = new List<DiligentStackMachine>[workerCount];

			workers = new Task[workerCount];

			for (int w = 0; w < workerCount; w++)
			{
				machinesByWorker[w] = new List<DiligentStackMachine>(2);

				int workerIndex = w;

				workers[w] = Task.Run(() => WorkerLoop(workerIndex, cancellation.Token));
			}
		}

		public IReadOnlyList<DiligentStackMachine> Machines
		{
			get
			{
				lock (machinesByWorker)
				{
					var all = new List<DiligentStackMachine>();

					foreach (var list in machinesByWorker)
						all.AddRange(list);

					return all;
				}
			}
		}

		public void Attach(DiligentStackMachine machine)
		{
			lock (machinesByWorker)
			{
				int workerIndex = attachCounter++ % machinesByWorker.Length;

				machinesByWorker[workerIndex].Add(machine);
			}
		}

		public bool Detach(DiligentStackMachine machine)
		{
			lock (machinesByWorker)
			{
				foreach (var list in machinesByWorker)
				{
					if (list.Remove(machine))
						return true;
				}

				return false;
			}
		}

		private async Task WorkerLoop(int workerIndex, CancellationToken token)
		{
			while (!token.IsCancellationRequested)
			{
				int spent = 0;

				DiligentStackMachine[] snapshot;

				lock (machinesByWorker)
					snapshot = machinesByWorker[workerIndex].ToArray();

				for (int i = 0; i < snapshot.Length; i++)
				{
					try
					{
						spent += snapshot[i].Tick(budgetPerTick);
					}
					catch (Exception)
					{
						// A faulted machine surfaces via its own OnFault;
						// the worker must not die with it.
					}
				}

				if (spent == 0)
					await Task.Delay(idleDelayMs, token).ConfigureAwait(false);
				else
					await Task.Yield();
			}
		}

		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			cancellation.Cancel();

			try
			{
				Task.WaitAll(workers, TimeSpan.FromSeconds(2));
			}
			catch
			{
				// best-effort shutdown
			}

			cancellation.Dispose();
		}
	}
}
