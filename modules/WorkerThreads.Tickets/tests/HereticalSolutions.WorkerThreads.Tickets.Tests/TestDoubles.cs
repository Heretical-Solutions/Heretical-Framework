using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.ResourceHandling;
using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// A mutable job ticket for the test doubles — the shape
	/// <see cref="DefaultJobTicket{TTicketID}"/> implements.
	/// </summary>
	public sealed class TestTicket : IJobTicket<int>
	{
		public int ID { get; set; }

		public EJobTicketStatus Status { get; set; }
	}

	/// <summary>
	/// A ticket that satisfies only the read-only contract — it has no
	/// setters, so it is not an <see cref="IJobTicket{TTicketID}"/>. Used to
	/// exercise the worker's InvalidCastException guard paths.
	/// </summary>
	public sealed class TestReadOnlyTicket : IReadOnlyJobTicket<int>
	{
		private readonly int id;

		private readonly EJobTicketStatus status;

		public TestReadOnlyTicket(
			int id,
			EJobTicketStatus status)
		{
			this.id = id;
			this.status = status;
		}

		public int ID => id;

		public EJobTicketStatus Status => status;
	}

	/// <summary>
	/// In-memory resource-handle registry double over int handles, with an
	/// injectable per-handle factory. Members are virtual so a fixture can
	/// override the enumeration with a failing one.
	/// </summary>
	public class TestTicketRegistry<TResource> : IResourceHandleRegistry<TResource, int>
		where TResource : class
	{
		private readonly Dictionary<int, TResource> entries = new Dictionary<int, TResource>();

		private readonly Func<int, TResource> factory;

		private int nextHandle;

		public TestTicketRegistry(
			Func<int, TResource> factory)
		{
			this.factory = factory;
		}

		public virtual bool Has(
			int handle)
		{
			return entries.ContainsKey(handle);
		}

		public virtual TResource Get(
			int handle)
		{
			return entries[handle];
		}

		public virtual bool TryGet(
			int handle,
			out TResource resource)
		{
			return entries.TryGetValue(handle, out resource);
		}

		public virtual bool TryAllocate(
			out int handle,
			out TResource resource)
		{
			nextHandle += 1;

			handle = nextHandle;

			resource = factory(handle);

			entries.Add(handle, resource);

			return true;
		}

		public virtual void Remove(
			int handle)
		{
			entries.Remove(handle);
		}

		public virtual bool TryRemove(
			int handle)
		{
			return entries.Remove(handle);
		}

		public virtual IEnumerable<int> AllHandles => entries.Keys;

		public virtual IEnumerable<TResource> AllResources => entries.Values;
	}

	/// <summary>
	/// A registry double whose enumeration fails, exercising the worker's and
	/// controller's registry-copy error paths.
	/// </summary>
	public sealed class ThrowingTicketRegistry : TestTicketRegistry<TestTicket>
	{
		public ThrowingTicketRegistry()
			: base(handle => new TestTicket())
		{
		}

		public override IEnumerable<TestTicket> AllResources =>
			throw new InvalidOperationException("REGISTRY UNAVAILABLE");
	}

	/// <summary>
	/// Controller double that records the lifecycle calls and exposes a
	/// settable worker-thread state, so the worker's Synchronize branches can
	/// be driven without a real thread.
	/// </summary>
	public sealed class TestTicketWorkerThreadController<TJobTicket>
		: ITicketWorkerThreadController<int, TJobTicket>
		where TJobTicket : class, IReadOnlyJobTicket<int>
	{
		public ETicketWorkerThreadState WorkerThreadState { get; set; }

		public IResourceHandleRegistry<TJobTicket, int> JobTicketRegistry { get; }

		public int StartCount { get; private set; }

		public int PauseCount { get; private set; }

		public int ResumeCount { get; private set; }

		public int StopCount { get; private set; }

		public TestTicketWorkerThreadController(
			IResourceHandleRegistry<TJobTicket, int> jobTicketRegistry,
			ETicketWorkerThreadState initialState = ETicketWorkerThreadState.STOPPED)
		{
			JobTicketRegistry = jobTicketRegistry;
			WorkerThreadState = initialState;
		}

		public void StartWorkerThread()
		{
			StartCount += 1;
			WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;
		}

		public void PauseWorkerThread()
		{
			PauseCount += 1;
			WorkerThreadState = ETicketWorkerThreadState.IDLE;
		}

		public void ResumeWorkerThread()
		{
			ResumeCount += 1;
			WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;
		}

		public void StopWorkerThread()
		{
			StopCount += 1;
			WorkerThreadState = ETicketWorkerThreadState.STOPPED;
		}
	}

	/// <summary>
	/// Polling helper for the real-thread controller tests: waits until a
	/// condition holds or the test fails with a timeout. The generous window
	/// absorbs transient machine stalls; the mechanism it waits on (thread
	/// scheduling, cancellation observation in the manual-reset wait) is
	/// otherwise sub-100ms in practice.
	/// </summary>
	public static class TestTiming
	{
		public static void WaitUntil(
			Func<bool> condition,
			string message)
		{
			DateTime deadline = DateTime.UtcNow.AddSeconds(30);

			while (DateTime.UtcNow < deadline)
			{
				if (condition())
				{
					return;
				}

				System.Threading.Thread.Sleep(20);
			}

			Assert.Fail("Timed out: " + message);
		}
	}
}