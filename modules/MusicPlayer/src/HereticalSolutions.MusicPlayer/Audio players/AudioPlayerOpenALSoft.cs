using System;
using System.IO;

// using System.Text;
using HereticalSolutions.Logging;

using Silk.NET.OpenAL;

namespace HereticalSolutions.MusicPlayer.Audio
{
	/// <summary>
	/// Handles audio file playback using OpenAL.
	/// </summary>
	public class AudioPlayerOpenALSoft
		: IAudioPlayer,
		  IDisposable
	{
		// Default FFT size (can be changed via FFTSize property)
		private const int DEFAULTFFTSIZE = 1024;

		// Current FFT size for analysis
		private int fftSize = DEFAULTFFTSIZE;

		private readonly ILogger logger;

		private AL al; // You can call me by my nickname, AL

		// private OpenALContext context;
		private AudioContext context;

		private uint sourceId;

		private uint bufferId;

		private bool isInitialized = false;

		private bool isDisposed = false;

		private float[] audioPcmData;

		private float[] fullWaveformData;

		private int audioSampleRate;

		private int audioChannels;

		// Track position when stopped (OpenAL resets position when stopped)
		private float stoppedPosition = 0f;

		private float[] frequencyData;

		private IFFTAnalyzer fftAnalyzer;

		/// <summary>
		/// Initializes a new instance of the <see cref="AudioPlayerOpenALSoft"/> class.
		/// Creates a new audio player instance.
		/// </summary>
		public AudioPlayerOpenALSoft(
			ILogger logger)
		{
			this.logger = logger;

			al = AL.GetApi(/*true*/);

			// context = new OpenALContext();

			// Initialize audio buffers with default FFT size
			frequencyData = new float[fftSize / 2];  // Spectrum is half FFT size (symmetric)

			audioPcmData = new float[fftSize];

			fullWaveformData = new float[0]; // Empty by default

			// Initialize audio properties
			audioSampleRate = 44100; // Default sample rate

			audioChannels = 2;       // Default channels (stereo)

			// Create FFT analyzer
			fftAnalyzer = new FFTAnalyzer(
				fftSize,
				logger);
		}

		#region IAudioPlayer

		/// <summary>
		/// Gets or sets the current playback position in seconds.
		/// </summary>
		public float CurrentPosition
		{
			get
			{
				if (!isInitialized)
				{
					return 0f;
				}

				// If stopped, return our tracked position
				al.GetSourceProperty(
					sourceId,
					GetSourceInteger.SourceState,
					out int state);

				if (state == (int)SourceState.Stopped)
				{
					return stoppedPosition;
				}

				al.GetSourceProperty(
					sourceId,
					SourceFloat.SecOffset,
					out float position);

				return position;
			}

			set
			{
				if (!isInitialized)
				{
					return;
				}

				// Track position for stopped state
				stoppedPosition = value;

				al.SetSourceProperty(
					sourceId,
					SourceFloat.SecOffset,
					value);
			}
		}

		/// <summary>
		/// Gets the total duration of the current audio file in seconds.
		/// </summary>
		public float TotalDuration { get; private set; }

		/// <summary>
		/// Gets or sets the volume (0.0-1.0).
		/// </summary>
		public float Volume
		{
			get
			{
				if (!isInitialized)
				{
					return 0f;
				}

				// OpenALBindings.alGetSourcef(
				//    sourceId,
				//    OpenALBindings.AL_GAIN,
				//    out float volume);
				al.GetSourceProperty(
					sourceId,
					SourceFloat.Gain,
					out float volume);

				return volume;
			}

			set
			{
				if (!isInitialized)
				{
					return;
				}

				// Clamp volume between 0 and 1
				float clampedVolume = Math.Clamp(
					value,
					0f,
					1f); // Mathf.Clamp01(value);

				// OpenALBindings.alSourcef(
				//    sourceId,
				//    OpenALBindings.AL_GAIN,
				//    clampedVolume);
				al.SetSourceProperty(
					sourceId,
					SourceFloat.Gain,
					clampedVolume);
			}
		}

		/// <summary>
		/// Gets a value indicating whether gets whether audio is currently playing.
		/// </summary>
		public bool IsPlaying
		{
			get
			{
				if (!isInitialized)
				{
					return false;
				}

				// OpenALBindings.alGetSourcei(
				//    sourceId,
				//    OpenALBindings.AL_SOURCE_STATE,
				//    out int state);
				al.GetSourceProperty(
					sourceId,
					GetSourceInteger.SourceState,
					out int state);

				// return state == OpenALBindings.AL_PLAYING;
				return state == (int)SourceState.Playing;
			}
		}

		/// <summary>
		/// Gets a value indicating whether gets whether audio is currently paused.
		/// </summary>
		public bool IsPaused
		{
			get
			{
				if (!isInitialized)
				{
					return false;
				}

				// OpenALBindings.alGetSourcei(
				//    sourceId,
				//    OpenALBindings.AL_SOURCE_STATE,
				//    out int state);
				al.GetSourceProperty(
					sourceId,
					GetSourceInteger.SourceState,
					out int state);

				// return state == OpenALBindings.AL_PAUSED;
				return state == (int)SourceState.Paused;
			}
		}

		/// <summary>
		/// Gets the currently loaded file path.
		/// </summary>
		public string CurrentFilePath { get; private set; }

		public float[] FullWaveformData => fullWaveformData;

		/// <summary>
		/// Gets frequency data for visualization.
		/// </summary>
		public float[] FFTData => frequencyData;

		/// <summary>
		/// Gets or sets the FFT size (number of samples for FFT analysis).
		/// Must be a power of 2. Default is 1024.
		/// Changing this will reinitialize the FFT analyzer.
		/// </summary>
		public int FFTSize
		{
			get => fftSize;
			set
			{
				if (!IsPowerOfTwo(value))
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							$"FFT size must be a power of 2. Provided: {value}");

					return;
				}

				if (fftSize == value)
				{
					return;
				}

				fftSize = value;

				// Reinitialize buffers
				frequencyData = new float[fftSize / 2];  // Spectrum is half FFT size (symmetric)

				audioPcmData = new float[fftSize];

				// Reinitialize FFT analyzer
				fftAnalyzer = new FFTAnalyzer(
					fftSize,
					logger);

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"FFT size changed to {fftSize}");
			}
		}

		/// <summary>
		/// Initializes the audio player.
		/// </summary>
		/// <returns>True if initialization was successful.</returns>
		public bool Initialize()
		{
			if (isInitialized)
			{
				return true;
			}

			try
			{
				// Initialize the OpenAL context
				// if (!context.Initialize())
				// {
				//    logger.LogError(
				//        GetType(),
				//        "Failed to initialize OpenAL context");
				//
				//    return false;
				// }

				// MakeCurrent() is called inside, no need to worry about it
				context = new AudioContext();

				// Create source and buffer
				CreateSource();

				CreateBuffer();

				// Check for errors

				// int error = context.GetLastError();
				// if (error != OpenALBindings.AL_NO_ERROR)
				var error = context.CurrentError;

				if (error != ContextError.NoError)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							$"OpenAL error during initialization: {context.CurrentError}");

					Dispose();

					return false;
				}

				// Set default properties
				Volume = 1.0f;

				isInitialized = true;

				return true;
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						ex.Message);

				Dispose();

				return false;
			}
		}

		/// <summary>
		/// Loads an audio file.
		/// </summary>
		/// <param name="filePath">Path to the audio file.</param>
		/// <returns>True if loading was successful.</returns>
		public bool LoadAudioFile(
			string filePath)
		{
			if (!isInitialized)
			{
				if (!Initialize())
				{
					return false;
				}
			}

			try
			{
				// Get file extension
				string extension = Path
					.GetExtension(filePath)
					.ToLower();

				// Create audio format info based on file type
				AudioFormatInfo formatInfo;

				try
				{
					switch (extension)
					{
						case ".wav":
							formatInfo = AudioDecoder.DecodeWavFile(filePath);
							break;

						case ".ogg":
							formatInfo = AudioDecoder.DecodeOggFile(filePath);
							break;

						case ".mp3":
							formatInfo = AudioDecoder.DecodeMp3File(filePath);
							break;

						default:
							logger
								.Prepare(
									GetType(),
									ESeverity.ERROR)
								.LogError(
									$"Unsupported audio format: {extension}");

							return false;
					}
				}
				catch (Exception ex)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							$"Error decoding audio file: {ex.Message}");

					return false;
				}

				if (BufferInitialized
					&& SourceInitialized)
				{
					// Detach existing buffer from source
					DetachBufferFromSource(
						bufferId);

					// Let's see if we can reuse the buffer

					// Delete existing buffer
					// DestroyBuffer();

					// Create a new buffer
					// CreateBuffer();
				}

				// Buffer the audio data
				BufferData(
					formatInfo);

				AttachBufferToSource();

				// Check for errors

				// int error = context.GetLastError();
				// if (error != OpenALBindings.AL_NO_ERROR)
				// {
				//    logger.LogError(
				//        GetType(),
				//        $"OpenAL error when loading audio: {context.GetErrorString(error)}");
				//    return false;
				// }
				var error = context.CurrentError;

				if (error != ContextError.NoError)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							$"OpenAL error when loading audio: {context.CurrentError}");

					return false;
				}

				CurrentFilePath = filePath;

				TotalDuration = CalculateDuration(
					formatInfo
						.Data
						.Length,
					formatInfo.SampleRate,
					formatInfo.Format);

				// Reset position for new file
				stoppedPosition = 0f;

				// Extract full waveform data from the audio file
				ExtractFullWaveformData(
					formatInfo.Data,
					formatInfo.BitsPerSample,
					formatInfo.Channels);

				// Initialize the PCM window buffer with the beginning of the audio
				InitializePCMWindow();

				UpdateFrequencyData();

				return true;
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						ex.Message);

				return false;
			}
		}

		/// <summary>
		/// Plays the loaded audio.
		/// </summary>
		public void Play()
		{
			if (!isInitialized)
			{
				return;
			}

			// OpenALBindings.alSourcePlay(sourceId);
			al.SourcePlay(
				sourceId);
		}

		/// <summary>
		/// Pauses the audio playback.
		/// </summary>
		public void Pause()
		{
			if (!isInitialized)
			{
				return;
			}

			// OpenALBindings.alSourcePause(sourceId);
			al.SourcePause(
				sourceId);
		}

		/// <summary>
		/// Stops the audio playback.
		/// </summary>
		public void Stop()
		{
			if (!isInitialized)
			{
				return;
			}

			try
			{
				// Check if already stopped to avoid redundant calls
				al.GetSourceProperty(
					sourceId,
					GetSourceInteger.SourceState,
					out int state);

				if (state != (int)SourceState.Stopped)
				{
					al.SourceStop(sourceId);

					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log(
							"Audio source stopped");
				}

				// Reset position to beginning
				stoppedPosition = 0f;

				al.SetSourceProperty(
					sourceId,
					SourceFloat.SecOffset,
					0f);
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Error stopping audio: {ex.Message}");
			}
		}

		/// <summary>
		/// Seeks to a specific position.
		/// </summary>
		/// <param name="position">Position in seconds.</param>
		public void SeekTo(
			float position)
		{
			if (!isInitialized)
			{
				return;
			}

			// Ensure position is within bounds
			position = Math.Clamp(
				position,
				0f,
				TotalDuration);

			CurrentPosition = position;
		}

		/// <summary>
		/// Updates frequency data for visualization based on current playback position.
		/// </summary>
		public void UpdateFrequencyData()
		{
			if (!isInitialized)
			{
				return;
			}

			// If no file loaded, return zeroed frequency data
			if (string.IsNullOrEmpty(CurrentFilePath))
			{
				Array.Clear(
					frequencyData,
					0,
					frequencyData.Length);

				return;
			}

			// Update even when paused/stopped so scrubbing works

			// Get the current playback position in samples
			float currentPositionSec = CurrentPosition;

			// Get PCM data at current position
			GetPCMDataAtPosition(
				currentPositionSec);

			// Use the updated PCM data for FFT analysis
			fftAnalyzer.Analyze(
				audioPcmData,
				frequencyData);

			// Make sure we don't have NaN values
			for (int i = 0; i < frequencyData.Length; i++)
			{
				if (float.IsNaN(frequencyData[i])
					|| float.IsInfinity(frequencyData[i]))
				{
					frequencyData[i] = 0f;
				}
			}

			/*
			StringBuilder pcmStringBuilder = new StringBuilder();

			pcmStringBuilder.Append("PCM Data: [");
			for (int i = 0; i < audioPcmData.Length; i++)
			{
				pcmStringBuilder.Append(audioPcmData[i].ToString("F2"));
				if (i < audioPcmData.Length - 1)
					pcmStringBuilder.Append(", ");
			}
			pcmStringBuilder.Append("]");

			StringBuilder frequencyStringBuilder = new StringBuilder();

			frequencyStringBuilder.Append("Frequency Data: [");
			for (int i = 0; i < frequencyData.Length; i++)
			{
				frequencyStringBuilder.Append(frequencyData[i].ToString("F2"));
				if (i < frequencyData.Length - 1)
					frequencyStringBuilder.Append(", ");
			}
			frequencyStringBuilder.Append("]");

			logger.Log(
				$"Updated frequency data at position {currentPositionSec}s\n{frequencyStringBuilder.ToString()}\n{pcmStringBuilder.ToString()}");
			*/
		}

		#endregion

		private void CheckForErrors()
		{
			// Check for errors

			// int error = context.GetLastError();
			// if (error != OpenALBindings.AL_NO_ERROR)
			var error = context.CurrentError;

			if (error != ContextError.NoError)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"OpenAL error during initialization: {context.CurrentError}");
			}
		}

		private bool BufferInitialized => bufferId != 0;

		private void CreateBuffer()
		{
			// uint[] buffers = new uint[1];
			// OpenALBindings.alGenBuffers(1, buffers);
			uint[] buffers = al.GenBuffers(
				1);

			CheckForErrors();

			bufferId = buffers[0];
		}

		private void BufferData(
			AudioFormatInfo formatInfo)
		{
			// OpenALBindings.alBufferData(
			//    bufferId,
			//    formatInfo.Format,
			//    formatInfo.Data,
			//    formatInfo.Data.Length,
			//    formatInfo.SampleRate);
			al.BufferData<byte>(
				bufferId,
				(BufferFormat)formatInfo.Format,
				formatInfo.Data,
				formatInfo.SampleRate);

			CheckForErrors();
		}

		private void DestroyBuffer()
		{
			uint[] buffers = new uint[] { bufferId };

			// OpenALBindings.alDeleteBuffers(1, buffers);
			al.DeleteBuffers(
				buffers);

			CheckForErrors();
		}

		private bool SourceInitialized => sourceId != 0;

		private void CreateSource()
		{
			// uint[] sources = new uint[1];
			// OpenALBindings.alGenSources(1, sources);
			uint[] sources = al.GenSources(
				1);

			CheckForErrors();

			sourceId = sources[0];
		}

		private void AttachBufferToSource()
		{
			// OpenALBindings.alSourcei(
			//    sourceId,
			//    OpenALBindings.AL_BUFFER,
			//    (int)bufferId);
			al.SetSourceProperty(
				sourceId,
				SourceInteger.Buffer,
				(int)bufferId);

			CheckForErrors();
		}

		private void DetachBufferFromSource(
			uint bufferId)
		{
			// OpenALBindings.alSourcei(
			//    sourceId,
			//    OpenALBindings.AL_BUFFER,
			//    (int)bufferId);
			al.SetSourceProperty(
				sourceId,
				SourceInteger.Buffer,
				0);

			CheckForErrors();
		}

		private void DestroySource()
		{
			uint[] sources = new uint[] { sourceId };

			// OpenALBindings.alDeleteSources(1, sources);
			al.DeleteSources(
				sources);

			CheckForErrors();
		}

		/// <summary>
		/// Extracts the full waveform data from raw audio bytes.
		/// Converts all audio samples to normalized float values (-1.0 to 1.0).
		/// </summary>
		private void ExtractFullWaveformData(
			byte[] audioData,
			int bitsPerSample,
			int channels)
		{
			// Store audio format parameters
			audioChannels = channels;

			// Calculate total samples in the audio data
			int totalSamples = audioData.Length / (bitsPerSample / 8);

			// Allocate storage for the complete audio data
			fullWaveformData = new float[totalSamples];

			/*
			Note on audio formats:
			- 16-bit PCM is stored as signed integers (-32768 to +32767)
			- 8-bit PCM is traditionally stored as unsigned integers (0 to 255)

			Both get normalized to -1.0 to 1.0 range for processing.
			*/

			// Extract PCM data based on bit depth
			if (bitsPerSample == 16)
			{
				for (int i = 0; i < totalSamples && i * 2 < audioData.Length - 1; i++)
				{
					// Convert bytes to 16-bit sample and normalize to -1.0 to 1.0
					short sample = (short)(
						(audioData[(i * 2) + 1] << 8) | audioData[i * 2]);

					// Store in the complete audio data buffer
					fullWaveformData[i] = sample / 32768.0f;
				}
			}
			else if (bitsPerSample == 8)
			{
				for (int i = 0; i < totalSamples && i < audioData.Length; i++)
				{
					// Convert 8-bit sample and normalize to -1.0 to 1.0
					fullWaveformData[i] = (audioData[i] - 128) / 128.0f;
				}
			}
		}

		/// <summary>
		/// Initializes the PCM window buffer with the beginning of the audio data.
		/// This buffer is used as a sliding window for FFT analysis.
		/// </summary>
		private void InitializePCMWindow()
		{
			// Clear the PCM window buffer
			Array.Clear(
				audioPcmData,
				0,
				audioPcmData.Length);

			// If we have full waveform data, copy the first samples to the window buffer
			if (fullWaveformData != null
				&& fullWaveformData.Length > 0)
			{
				int copyLength = Math.Min(
					fftSize,
					fullWaveformData.Length);

				Array.Copy(
					fullWaveformData,
					audioPcmData,
					copyLength);
			}
		}

		/// <summary>
		/// Gets PCM data at the specified playback position.
		/// </summary>
		/// <param name="positionSec">Position in seconds.</param>
		private void GetPCMDataAtPosition(
			float positionSec)
		{
			try
			{
				// Make sure we have audio data to sample from
				if (fullWaveformData == null
					|| fullWaveformData.Length == 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							"No audio data available to sample from");

					return;
				}

				// Get the current buffer settings from OpenAL
				al.GetBufferProperty(
					bufferId,
					GetBufferInteger.Frequency,
					out int frequency);

				audioSampleRate = frequency; // Store for future use

				// Calculate the sample offset based on the current position
				// This gives us the starting point in the audio buffer
				// Audio data is interleaved for multi-channel (e.g. LRLRLR for stereo)
				int samplesPerSec = frequency * audioChannels;

				int sampleOffset = (int)(positionSec * samplesPerSec);

				// Clear the PCM window buffer
				Array.Clear(
					audioPcmData,
					0,
					audioPcmData.Length);

				// Sample audio data for our window, mixing channels if necessary
				for (int i = 0; i < fftSize; i++)
				{
					float mixedSample = 0f;

					int sampleCount = 0;

					// For each channel of the current sample
					for (int channel = 0; channel < audioChannels; channel++)
					{
						// Calculate position for this channel
						int position = sampleOffset + (i * audioChannels) + channel;

						// Make sure we're in bounds of the array
						if (position < fullWaveformData.Length)
						{
							// Add this channel's sample to the mix
							mixedSample += fullWaveformData[position];

							sampleCount++;
						}
					}

					// Average the channels and store in the PCM buffer
					if (sampleCount > 0)
					{
						audioPcmData[i] = mixedSample / sampleCount;
					}
					else
					{
						// We've reached the end of the audio data
						break;
					}
				}

				/*
				// Log some stats about the PCM data for debugging
				float pcmMin = float.MaxValue;
				float pcmMax = float.MinValue;
				float pcmSum = 0;

				for (int i = 0; i < fftSize; i++)
				{
					pcmMin = Mathf.Min(pcmMin, audioPcmData[i]);
					pcmMax = Mathf.Max(pcmMax, audioPcmData[i]);
					pcmSum += Mathf.Abs(audioPcmData[i]);
				}

				logger.Log(
					GetType(),
					$"PCM stats - Min: {pcmMin:F3}, Max: {pcmMax:F3}, Avg magnitude: {pcmSum/fftSize:F3}");
				*/
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Error getting PCM data at position {positionSec}: {ex.Message}");
			}
		}

		/// <summary>
		/// Calculates the duration of audio based on format parameters.
		/// </summary>
		private float CalculateDuration(
			int dataSize,
			int sampleRate,
			BufferFormat format)
		{
			int channels = 0;

			int bitsPerSample = 0;

			switch (format)
			{
				// case OpenALBindings.AL_FORMAT_MONO8:
				case BufferFormat.Mono8:
					channels = 1;
					bitsPerSample = 8;
					break;

				case BufferFormat.Mono16:
					channels = 1;
					bitsPerSample = 16;
					break;

				case BufferFormat.Stereo8:
					channels = 2;
					bitsPerSample = 8;
					break;

				case BufferFormat.Stereo16:
					channels = 2;
					bitsPerSample = 16;
					break;
			}

			// Duration = bytes / (sample_rate * channels * bits_per_sample / 8)
			float bytesPerSecond = sampleRate * channels * (bitsPerSample / 8f);

			return dataSize / bytesPerSecond;
		}

		/// <summary>
		/// Disposes resources.
		/// </summary>
		public void Dispose()
		{
			if (isDisposed)
			{
				return;
			}

			Stop();

			if (isInitialized)
			{
				if (SourceInitialized)
				{
					DestroySource();
				}

				if (BufferInitialized)
				{
					DestroyBuffer();
				}
			}

			context?.Dispose();

			isInitialized = false;

			isDisposed = true;
		}

		/// <summary>
		/// Gets waveform data for the entire audio file (downsampled for visualization).
		/// </summary>
		/// <param name="sampleCount">Number of samples to extract (determines visualization resolution).</param>
		/// <returns>Array of amplitude values (0.0-1.0), or null if no file is loaded.</returns>
		public float[] GetWaveformData(
			int sampleCount,
			bool useRMS = true,
			float peakWeight = 0.7f,
			float rmsWeight = 0.3f)
		{
			if (fullWaveformData == null
				|| fullWaveformData.Length == 0)
			{
				return null;
			}

			float[] waveform = new float[sampleCount];

			int samplesPerPoint = fullWaveformData.Length / sampleCount;

			if (samplesPerPoint <= 0)
			{
				samplesPerPoint = 1;
			}

			for (int i = 0; i < sampleCount; i++)
			{
				int startSample = i * samplesPerPoint;

				int endSample = Math.Min(
					startSample + samplesPerPoint,
					fullWaveformData.Length);

				// Calculate RMS (root mean square) and peak for this window
				float sum = 0f;

				float peak = 0f;

				for (int j = startSample; j < endSample; j++)
				{
					float sample = fullWaveformData[j];

					sum += sample * sample;

					peak = Math.Max(
						peak,
						Math.Abs(sample));
				}

				if (!useRMS)
				{
					// Just use peak value
					waveform[i] = peak;

					continue;
				}

				// Use RMS for smoother waveform, peak for more detail
				float rms = (float)Math.Sqrt(sum / (endSample - startSample));

				// Combine peak and RMS for visual appeal (70% peak, 30% RMS)
				waveform[i] = (peak * peakWeight) + (rms * rmsWeight);
			}

			return waveform;
		}

		/// <summary>
		/// Finalizes an instance of the <see cref="AudioPlayerOpenALSoft"/> class.
		/// Finalizer to ensure resources are cleaned up
		/// </summary>
		~AudioPlayerOpenALSoft()
		{
			Dispose();
		}

		/// <summary>
		/// Check if a number is a power of 2.
		/// </summary>
		/// <param name="x">Number to check.</param>
		/// <returns>True if the number is a power of 2.</returns>
		private bool IsPowerOfTwo(int x)
		{
			return (x != 0)
				&& ((x & (x - 1)) == 0);
		}
	}
}
