using System;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Audio error codes.
	/// </summary>
	public enum AudioErrorCode
	{
		None,
		BufferLoadFailed,
		VoiceLimitExceeded,
		DeviceNotFound,
		CodecNotSupported,
		NativeCallFailed,
		InvalidConfiguration,
		CapabilityNotAvailable,
		StreamingFailed,
	}

	/// <summary>
	/// Error severity levels.
	/// </summary>
	public enum AudioErrorSeverity
	{
		None,
		Debug,
		Info,
		Warning,
		Error,
		Fatal,
	}

	/// <summary>
	/// Audio exception class.
	/// </summary>
	public class AudioException : Exception
	{
		/// <summary>
		/// The error code of this exception.
		/// </summary>
		public AudioErrorCode ErrorCode { get; }

		/// <summary>
		/// The severity of this exception.
		/// </summary>
		public AudioErrorSeverity Severity { get; }

		/// <summary>
		/// Creates a new AudioException.
		/// </summary>
		public AudioException(AudioErrorCode code, string message, Exception inner = null)
			: base(message, inner)
		{
			ErrorCode = code;
			Severity = MapSeverity(code);
		}

		/// <summary>
		/// Maps error codes to severity.
		/// </summary>
		private static AudioErrorSeverity MapSeverity(AudioErrorCode code)
		{
			switch (code)
			{
				case AudioErrorCode.InvalidConfiguration:
				case AudioErrorCode.CapabilityNotAvailable:
					return AudioErrorSeverity.Warning;
				case AudioErrorCode.CodecNotSupported:
					return AudioErrorSeverity.Warning;
				case AudioErrorCode.NativeCallFailed:
					return AudioErrorSeverity.Fatal;
				default:
					return AudioErrorSeverity.Error;
			}
		}
	}
}
