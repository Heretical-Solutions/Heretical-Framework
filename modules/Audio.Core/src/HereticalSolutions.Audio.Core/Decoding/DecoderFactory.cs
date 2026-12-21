using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Dispatchers decoders by file format.
	/// </summary>
	public static class DecoderFactory
	{
		private static readonly List<IDecoder> decoders = new List<IDecoder>
		{
			new WavDecoder(),
			new OggDecoder(),
			new Mp3Decoder(),
		};

		/// <summary>
		/// Registers an additional decoder (e.g., OggDecoder, Mp3Decoder).
		/// </summary>
		public static void Register(IDecoder decoder)
		{
			if (decoder == null) throw new ArgumentNullException(nameof(decoder));
			lock (decoders)
				decoders.Add(decoder);
		}

		/// <summary>
		/// Decodes a file using the first capable registered decoder.
		/// Throws AudioException when no decoder can handle the file.
		/// </summary>
		public static IBufferContent Decode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath))
				throw new ArgumentNullException(nameof(filePath));

			lock (decoders)
			{
				foreach (var decoder in decoders)
				{
					if (decoder.CanDecode(filePath))
						return decoder.Decode(filePath);
				}
			}

			throw new AudioException(
				AudioErrorCode.CodecNotSupported,
				$"No decoder available for '{filePath}'");
		}

		/// <summary>
		/// Whether any registered decoder can handle the file.
		/// </summary>
		public static bool CanDecode(string filePath)
		{
			if (string.IsNullOrEmpty(filePath)) return false;
			lock (decoders)
			{
				foreach (var decoder in decoders)
					if (decoder.CanDecode(filePath))
						return true;
			}
			return false;
		}
	}
}
