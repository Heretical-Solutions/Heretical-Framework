using NUnit.Framework;

using HereticalSolutions.VideoPlayer.ImGui;

namespace HereticalSolutions.VideoPlayer.ImGui.Tests
{
	[TestFixture]
	public sealed class VideoFitUtilityTests
	{
		#region Letterbox

		[Test]
		public void Letterbox_WideVideo_InTallRegion_FitsWidth()
		{
			// 16:9 video in a square region: full width, letterboxed top/bottom.
			VideoFitUtility.Compute(
				400f, 400f, 16f / 9f, EVideoFitMode.Letterbox,
				out float dx, out float dy, out float dw, out float dh,
				out float ux, out float uy, out float uw, out float uh);

			Assert.AreEqual(400f, dw, 0.01f);
			Assert.AreEqual(225f, dh, 0.01f);          // 400 / (16/9)
			Assert.AreEqual(0f, dx, 0.01f);
			Assert.AreEqual((400f - 225f) / 2f, dy, 0.01f);

			Assert.AreEqual(0f, ux, 0.001f);
			Assert.AreEqual(0f, uy, 0.001f);
			Assert.AreEqual(1f, uw, 0.001f);
			Assert.AreEqual(1f, uh, 0.001f);
		}

		[Test]
		public void Letterbox_TallVideo_InWideRegion_FitsHeight()
		{
			// 9:16 video in a 16:9 region: full height, pillarboxed left/right.
			VideoFitUtility.Compute(
				1600f, 900f, 9f / 16f, EVideoFitMode.Letterbox,
				out float dx, out float dy, out float dw, out float dh,
				out float ux, out float uy, out float uw, out float uh);

			Assert.AreEqual(900f, dh, 0.01f);
			Assert.AreEqual(900f * (9f / 16f), dw, 0.01f); // 506.25
			Assert.AreEqual((1600f - dw) / 2f, dx, 0.01f);
			Assert.AreEqual(0f, dy, 0.01f);

			Assert.AreEqual(1f, uw, 0.001f);
			Assert.AreEqual(1f, uh, 0.001f);
		}

		[Test]
		public void Letterbox_MatchingAspect_FillsRegion()
		{
			VideoFitUtility.Compute(
				800f, 450f, 16f / 9f, EVideoFitMode.Letterbox,
				out float dx, out float dy, out float dw, out float dh,
				out _, out _, out _, out _);

			Assert.AreEqual(800f, dw, 0.01f);
			Assert.AreEqual(450f, dh, 0.01f);
			Assert.AreEqual(0f, dx, 0.01f);
			Assert.AreEqual(0f, dy, 0.01f);
		}

		#endregion

		#region Stretch

		[Test]
		public void Stretch_FillsRegion_FullUV()
		{
			VideoFitUtility.Compute(
				1600f, 900f, 4f / 3f, EVideoFitMode.Stretch,
				out float dx, out float dy, out float dw, out float dh,
				out float ux, out float uy, out float uw, out float uh);

			Assert.AreEqual(1600f, dw, 0.01f);
			Assert.AreEqual(900f, dh, 0.01f);
			Assert.AreEqual(0f, dx, 0.01f);
			Assert.AreEqual(0f, dy, 0.01f);

			Assert.AreEqual(0f, ux, 0.001f);
			Assert.AreEqual(0f, uy, 0.001f);
			Assert.AreEqual(1f, uw, 0.001f);
			Assert.AreEqual(1f, uh, 0.001f);
		}

		#endregion

		#region Crop

		[Test]
		public void Crop_WideVideo_InTallRegion_CropsSides()
		{
			// 16:9 video in a square region: fill height, crop left/right via UV.
			VideoFitUtility.Compute(
				400f, 400f, 16f / 9f, EVideoFitMode.Crop,
				out float dx, out float dy, out float dw, out float dh,
				out float ux, out float uy, out float uw, out float uh);

			Assert.AreEqual(400f, dw, 0.01f);
			Assert.AreEqual(400f, dh, 0.01f);
			Assert.AreEqual(0f, dx, 0.01f);
			Assert.AreEqual(0f, dy, 0.01f);

			// visibleW = regionAspect / videoAspect = 1 / (16/9) = 0.5625
			Assert.AreEqual(0.5625f, uw, 0.001f);
			Assert.AreEqual(1f, uh, 0.001f);
			Assert.AreEqual((1f - 0.5625f) / 2f, ux, 0.001f);
			Assert.AreEqual(0f, uy, 0.001f);
		}

		[Test]
		public void Crop_TallVideo_InWideRegion_CropsTopBottom()
		{
			// 9:16 video in a 16:9 region: fill width, crop top/bottom via UV.
			VideoFitUtility.Compute(
				1600f, 900f, 9f / 16f, EVideoFitMode.Crop,
				out _, out _, out _, out _,
				out float ux, out float uy, out float uw, out float uh);

			// visibleH = videoAspect / regionAspect = (9/16) / (16/9) = 0.3164
			float expectedH = (9f / 16f) / (16f / 9f);

			Assert.AreEqual(1f, uw, 0.001f);
			Assert.AreEqual(expectedH, uh, 0.001f);
			Assert.AreEqual(0f, ux, 0.001f);
			Assert.AreEqual((1f - expectedH) / 2f, uy, 0.001f);
		}

		#endregion

		#region Edge cases

		[Test]
		public void ZeroAspect_FallsBackTo16By9()
		{
			VideoFitUtility.Compute(
				1600f, 900f, 0f, EVideoFitMode.Letterbox,
				out float dx, out float dy, out float dw, out float dh,
				out _, out _, out _, out _);

			// With the 16:9 fallback in a 16:9 region, the video fills exactly.
			Assert.AreEqual(1600f, dw, 0.01f);
			Assert.AreEqual(900f, dh, 0.01f);
			Assert.AreEqual(0f, dx, 0.01f);
			Assert.AreEqual(0f, dy, 0.01f);
		}

		[Test]
		public void Stretch_MatchesLegacyWorldspaceAppearance()
		{
			// Normative: Stretch reproduces the legacy worldspace renderer exactly (full region, full UV).
			VideoFitUtility.Compute(
				1920f, 1080f, 2.35f, EVideoFitMode.Stretch,
				out float dx, out float dy, out float dw, out float dh,
				out float ux, out float uy, out float uw, out float uh);

			Assert.AreEqual(1920f, dw, 0.01f);
			Assert.AreEqual(1080f, dh, 0.01f);
			Assert.AreEqual(1f, uw, 0.001f);
			Assert.AreEqual(1f, uh, 0.001f);
		}

		#endregion
	}
}
