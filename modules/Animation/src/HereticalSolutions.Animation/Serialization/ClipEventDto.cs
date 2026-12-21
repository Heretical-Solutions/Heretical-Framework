using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a <see cref="HereticalSolutions.Animation.Clips.ClipEvent"/>:
	/// a time-stamped event payload. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class ClipEventDto
	{
		/// <summary>Event time in clip-local seconds.</summary>
		public float Time;

		/// <summary>Event identifier.</summary>
		public string Id;

		/// <summary>Optional numeric payload.</summary>
		public float FloatParam;

		/// <summary>Optional string payload.</summary>
		public string StringParam;
	}
}
