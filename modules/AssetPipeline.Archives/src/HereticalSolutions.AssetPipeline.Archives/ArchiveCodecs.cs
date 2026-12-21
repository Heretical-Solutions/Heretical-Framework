using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Pluggable block compression codec. Compression operates on
	/// independent fixed-size blocks so one file read inflates only its own blocks.
	/// Implementations must be deterministic: same input bytes ⇒ same output bytes.
	/// </summary>
	public interface IArchiveCodec
	{
		/// <summary>The id written into the archive header / entries.</summary>
		ArchiveCodecId Id { get; }

		/// <summary>
		/// Compresses one block. Returns the number of valid bytes written into
		/// <paramref name="destination"/>.
		/// </summary>
		int Compress(byte[] source, int sourceOffset, int sourceCount, byte[] destination);

		/// <summary>
		/// Decompresses one block into <paramref name="destination"/>, which is
		/// guaranteed to be at least <paramref name="decompressedCount"/> bytes long.
		/// Returns the number of valid bytes written (must equal
		/// <paramref name="decompressedCount"/>).
		/// </summary>
		int Decompress(byte[] source, int sourceOffset, int sourceCount, byte[] destination, int decompressedCount);
	}

	/// <summary>
	/// Pass-through codec: stored bytes are the raw payload.
	/// </summary>
	public sealed class NoneCodec : IArchiveCodec
	{
		/// <summary>Shared instance.</summary>
		public static readonly NoneCodec Instance = new NoneCodec();

		/// <inheritdoc/>
		public ArchiveCodecId Id
		{
			get { return ArchiveCodecId.None; }
		}

		/// <inheritdoc/>
		public int Compress(byte[] source, int sourceOffset, int sourceCount, byte[] destination)
		{
			Buffer.BlockCopy(source, sourceOffset, destination, 0, sourceCount);

			return sourceCount;
		}

		/// <inheritdoc/>
		public int Decompress(byte[] source, int sourceOffset, int sourceCount, byte[] destination, int decompressedCount)
		{
			if (sourceCount != decompressedCount)
			{
				throw new ArchiveFormatException(string.Format(
					"NoneCodec block size mismatch: stored {0} bytes, expected {1}.",
					sourceCount,
					decompressedCount));
			}

			Buffer.BlockCopy(source, sourceOffset, destination, 0, sourceCount);

			return sourceCount;
		}
	}

	/// <summary>
	/// Resolves codec ids to codec instances at read time (header/entry codec id
	/// selects the codec). Unknown ids are rejected explicitly.
	/// </summary>
	public sealed class ArchiveCodecRegistry
	{
		private readonly Dictionary<byte, IArchiveCodec> _codecs
			= new Dictionary<byte, IArchiveCodec>();

		/// <summary>
		/// The default registry: None and Lz4 (this module declares the
		/// K4os.Compression.LZ4 package, so both codecs are always available).
		/// </summary>
		public static ArchiveCodecRegistry CreateDefault()
		{
			ArchiveCodecRegistry registry = new ArchiveCodecRegistry();

			registry.Register(NoneCodec.Instance);
			registry.Register(new Lz4Codec());

			return registry;
		}

		/// <summary>
		/// Registers a codec by its id.
		/// </summary>
		public void Register(IArchiveCodec codec)
		{
			_codecs[(byte)codec.Id] = codec;
		}

		/// <summary>
		/// Resolves a codec id, throwing a typed exception when unregistered.
		/// </summary>
		public IArchiveCodec Resolve(ArchiveCodecId id)
		{
			IArchiveCodec codec;

			if (_codecs.TryGetValue((byte)id, out codec))
				return codec;

			throw new ArchiveFormatException(string.Format(
				"Archive uses codec id {0} ({1}) which is not registered in this codec registry.",
				(byte)id,
				id));
		}
	}
}
