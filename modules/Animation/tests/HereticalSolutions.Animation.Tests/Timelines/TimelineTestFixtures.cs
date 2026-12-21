using HereticalSolutions.Animation.Clips;

namespace HereticalSolutions.Animation.Tests.Timelines
{
	/// <summary>
	/// Shared builders for the timeline tests.
	/// </summary>
	public static class TimelineTestFixtures
	{
		/// <summary>
		/// Builds a clip library with the given id → clip registrations.
		/// </summary>
		public static AnimationClipLibrary MakeLibrary(
			params (string Id, AnimationClipData Clip)[] entries)
		{
			var library = new AnimationClipLibrary();

			for (int i = 0; i < entries.Length; i++)
			{
				library.Register(entries[i].Id, entries[i].Clip);
			}

			return library;
		}
	}
}
