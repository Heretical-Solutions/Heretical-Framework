using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Tests for <see cref="DefaultJobTicket{TTicketID}"/>: the default
	/// mutable job ticket must start in the NONE status with a default ticket
	/// id, and its ID/Status members must round-trip.
	/// </summary>
	[TestFixture]
	public sealed class DefaultJobTicketTests
	{
		[Test]
		public void ConstructorDefaultsToNoneStatusAndDefaultId()
		{
			DefaultJobTicket<int> ticket = new DefaultJobTicket<int>();

			Assert.That(ticket.ID, Is.EqualTo(default(int)));
			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.NONE));
		}

		[Test]
		public void PropertiesRoundTrip()
		{
			DefaultJobTicket<int> ticket = new DefaultJobTicket<int>
			{
				ID = 7,
				Status = EJobTicketStatus.PENDING,
			};

			Assert.That(ticket.ID, Is.EqualTo(7));
			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.PENDING));

			ticket.Status = EJobTicketStatus.SUCCESS;

			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));

			IJobTicket<int> asContract = ticket;

			Assert.That(asContract.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));
		}
	}
}