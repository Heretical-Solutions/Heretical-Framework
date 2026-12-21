using HereticalSolutions.AssetPipeline.ResourceHandling;

namespace HereticalSolutions.WorkerThreads.Tickets
{
	public interface ITicketWorkerThreadController<TTicketID, TJobTicket>
		where TTicketID : struct
		where TJobTicket : class, IReadOnlyJobTicket<TTicketID>
	{
		ETicketWorkerThreadState WorkerThreadState { get; }

		IResourceHandleRegistry<TJobTicket, TTicketID>
			JobTicketRegistry
		{ get; }

		void StartWorkerThread();

		void PauseWorkerThread();

		void ResumeWorkerThread();

		void StopWorkerThread();
	}
}
