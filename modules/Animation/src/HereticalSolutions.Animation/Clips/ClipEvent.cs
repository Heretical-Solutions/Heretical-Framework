namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// A time-stamped event payload attached to a clip. Events are not
	/// raised by <see cref="ClipSampler"/> — a timeline drains them via
	/// <see cref="ClipSampler.GetEventsBetween"/>.
	/// </summary>
	public sealed class ClipEvent
	{
		/// <summary>Event time in clip-local seconds.</summary>
		public float Time;

		/// <summary>Event identifier.</summary>
		public string Id;

		/// <summary>Optional numeric payload.</summary>
		public float FloatParam;

		/// <summary>Optional string payload.</summary>
		public string StringParam;

		/// <summary>Creates an empty event.</summary>
		public ClipEvent()
		{
		}

		/// <summary>Creates an event with the given payload.</summary>
		public ClipEvent(
			float time,
			string id,
			float floatParam = 0f,
			string stringParam = null)
		{
			Time = time;
			Id = id;
			FloatParam = floatParam;
			StringParam = stringParam;
		}
	}
}
