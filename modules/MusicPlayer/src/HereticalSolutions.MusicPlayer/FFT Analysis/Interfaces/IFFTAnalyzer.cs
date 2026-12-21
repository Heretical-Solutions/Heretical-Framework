namespace HereticalSolutions.MusicPlayer.Audio
{
	/// <summary>
	/// Utility for FFT analysis of audio data using MathNet.Numerics.
	/// </summary>
	public interface IFFTAnalyzer
	{
		float[] CreateSimulatedSpectrum();

		float[] Analyze(
			float[] audioPcmData);

		void Analyze(
			float[] audioPcmData,
			float[] spectrum);

		void ApplyHannWindow(
			float[] data);
	}
}
