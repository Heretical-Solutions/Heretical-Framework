using System;

namespace HereticalSolutions.VideoPlayer.ImGui
{
	/// <summary>
	/// Pure fit math for <see cref="EVideoFitMode"/>. Given a display region and
	/// the video aspect, computes the draw rect (region-relative) and UV rect.
	/// No ImGui or engine dependencies; fully unit-tested.
	/// </summary>
	public static class VideoFitUtility
	{
		/// <summary>Fallback aspect when the player reports no dimensions.</summary>
		public const float DefaultAspect = 16f / 9f;

		/// <summary>
		/// Computes the draw rect (region-relative origin + size) and UV rect.
		/// </summary>
		/// <param name="regionWidth">Region width in pixels.</param>
		/// <param name="regionHeight">Region height in pixels.</param>
		/// <param name="videoAspect">Video width/height; ≤ 0 falls back to 16:9.</param>
		/// <param name="mode">Fit mode.</param>
		public static void Compute(
			float regionWidth,
			float regionHeight,
			float videoAspect,
			EVideoFitMode mode,
			out float drawX,
			out float drawY,
			out float drawW,
			out float drawH,
			out float uvX,
			out float uvY,
			out float uvW,
			out float uvH)
		{
			if (videoAspect <= 0f)
				videoAspect = DefaultAspect;

			float regionAspect = regionHeight > 0f
				? regionWidth / regionHeight
				: DefaultAspect;

			switch (mode)
			{
				case EVideoFitMode.Stretch:
					drawX = 0f;
					drawY = 0f;
					drawW = regionWidth;
					drawH = regionHeight;
					uvX = 0f;
					uvY = 0f;
					uvW = 1f;
					uvH = 1f;
					return;

				case EVideoFitMode.Crop:
				{
					// Fill the region; crop the long axis via UVs.
					drawX = 0f;
					drawY = 0f;
					drawW = regionWidth;
					drawH = regionHeight;

					if (videoAspect > regionAspect)
					{
						// Video wider than region: crop left/right.
						float visibleW = regionAspect / videoAspect;

						uvX = (1f - visibleW) * 0.5f;
						uvY = 0f;
						uvW = visibleW;
						uvH = 1f;
					}
					else
					{
						// Video taller than region: crop top/bottom.
						float visibleH = videoAspect / regionAspect;

						uvX = 0f;
						uvY = (1f - visibleH) * 0.5f;
						uvW = 1f;
						uvH = visibleH;
					}

					return;
				}

				case EVideoFitMode.Letterbox:
				default:
				{
					// Fit inside the region; bars on the short axis.
					if (videoAspect > regionAspect)
					{
						// Video wider: full width, letterbox top/bottom.
						drawW = regionWidth;
						drawH = regionWidth / videoAspect;
						drawX = 0f;
						drawY = (regionHeight - drawH) * 0.5f;
					}
					else
					{
						// Video taller: full height, pillarbox left/right.
						drawH = regionHeight;
						drawW = regionHeight * videoAspect;
						drawX = (regionWidth - drawW) * 0.5f;
						drawY = 0f;
					}

					uvX = 0f;
					uvY = 0f;
					uvW = 1f;
					uvH = 1f;
					return;
				}
			}
		}
	}
}
