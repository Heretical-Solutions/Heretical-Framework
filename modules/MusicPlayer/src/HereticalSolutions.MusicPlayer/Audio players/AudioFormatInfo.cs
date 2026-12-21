using Silk.NET.OpenAL;

namespace HereticalSolutions.MusicPlayer.Audio
{
	/// <summary>
	/// Audio format information structure.
	/// </summary>
	public struct AudioFormatInfo
	{
		public int Channels;

		public int BitsPerSample;

		public int SampleRate;

		public BufferFormat Format;  // OpenAL format code

		public byte[] Data; // PCM audio data
	}
}
