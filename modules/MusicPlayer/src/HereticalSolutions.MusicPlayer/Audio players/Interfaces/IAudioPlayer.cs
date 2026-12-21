namespace HereticalSolutions.MusicPlayer.Audio
{
	public interface IAudioPlayer
	{
		/// <summary>
		/// Gets or sets the current playback position in seconds.
		/// </summary>
		float CurrentPosition { get; set; }

		/// <summary>
		/// Gets the total duration of the current audio file in seconds.
		/// </summary>
		float TotalDuration { get; }

		/// <summary>
		/// Gets or sets the volume (0.0-1.0).
		/// </summary>
		float Volume { get; set; }

		/// <summary>
		/// Gets a value indicating whether gets whether audio is currently playing.
		/// </summary>
		bool IsPlaying { get; }

		/// <summary>
		/// Gets a value indicating whether gets whether audio is currently paused.
		/// </summary>
		bool IsPaused { get; }

		/// <summary>
		/// Gets the currently loaded file path.
		/// </summary>
		string CurrentFilePath { get; }

		/// <summary>
		/// Gets the waveform data for the entire audio file.
		/// </summary>
		float[] FullWaveformData { get; }

		/// <summary>
		/// Gets frequency data for visualization.
		/// </summary>
		float[] FFTData { get; }

		/// <summary>
		/// Gets or sets the FFT size (number of samples for FFT analysis).
		/// Must be a power of 2. Default is 1024.
		/// Changing this will reinitialize the FFT analyzer.
		/// </summary>
		int FFTSize { get; set; }

		/// <summary>
		/// Initializes the audio player.
		/// </summary>
		/// <returns>True if initialization was successful.</returns>
		bool Initialize();

		/// <summary>
		/// Loads an audio file.
		/// </summary>
		/// <param name="filePath">Path to the audio file.</param>
		/// <returns>True if loading was successful.</returns>
		bool LoadAudioFile(
			string filePath);

		/// <summary>
		/// Plays the loaded audio.
		/// </summary>
		void Play();

		/// <summary>
		/// Pauses the audio playback.
		/// </summary>
		void Pause();

		/// <summary>
		/// Stops the audio playback.
		/// </summary>
		void Stop();

		/// <summary>
		/// Seeks to a specific position.
		/// </summary>
		/// <param name="position">Position in seconds.</param>
		void SeekTo(
			float position);

		/// <summary>
		/// Updates frequency data for visualization based on current playback position.
		/// </summary>
		void UpdateFrequencyData();

		/// <summary>
		/// Gets waveform data for the entire audio file (downsampled for visualization).
		/// </summary>
		/// <param name="sampleCount">Number of samples to extract (determines visualization resolution).</param>
		/// <returns>Array of amplitude values (0.0-1.0), or null if no file is loaded.</returns>
		float[] GetWaveformData(
			int sampleCount,
			bool useRMS = true,
			float peakWeight = 0.7f,
			float rmsWeight = 0.3f);
	}
}
