using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Scores and picks the best driver for a given capability set.
	/// </summary>
	public static class DriverSelector
	{
		/// <summary>
		/// Discover all registered drivers.
		/// </summary>
		public static IAudioDriver[] DiscoverDrivers()
		{
			return DriverCatalog.DiscoverDrivers();
		}

		/// <summary>
		/// Select the best driver from candidates by capability score.
		/// Candidates must already be initialized.
		/// </summary>
		public static IAudioDriver SelectBest(IReadOnlyList<IAudioDriver> candidates, AudioSettings requirements)
		{
			IAudioDriver best = null;
			int bestScore = -1;

			foreach (var candidate in candidates)
			{
				if (candidate == null) continue;
				if (!candidate.IsInitialized) continue;

				int score = Score(candidate, requirements);
				if (score > bestScore)
				{
					bestScore = score;
					best = candidate;
				}
			}

			if (best == null)
				throw new AudioException(AudioErrorCode.InvalidConfiguration, "No suitable driver found among initialized candidates");

			return best;
		}

		static int Score(IAudioDriver driver, AudioSettings req)
		{
			int score = 0;
			var caps = driver.Capabilities;

			if (req.RequireHRTF && (caps & AudioDriverCapabilities.HRTF) != 0) score += 100;
			if (req.RequireOcclusion && (caps & AudioDriverCapabilities.Occlusion) != 0) score += 50;
			if ((caps & AudioDriverCapabilities.Ambisonics) != 0) score += 30;
			if ((caps & AudioDriverCapabilities.DeviceEnum) != 0) score += 10;
			if ((caps & AudioDriverCapabilities.Streaming) != 0) score += 5;

			return score;
		}
	}
}