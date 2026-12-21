using System.IO;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// Default <see cref="IPayloadDeserializer"/>: passes the raw payload through
	/// as a byte array. Used for entries whose type tag has no
	/// registered deserializer. Hosts that need typed DTO payloads register a
	/// format-tag deserializer through
	/// <see cref="AssetRuntime.RegisterDeserializer(string, IPayloadDeserializer)"/>.
	/// </summary>
	public sealed class RawBytesDeserializer : IPayloadDeserializer
	{
		/// <summary>Shared instance (stateless).</summary>
		public static readonly RawBytesDeserializer Instance = new RawBytesDeserializer();

		private RawBytesDeserializer()
		{
		}

		/// <inheritdoc/>
		public bool CanDeserializeOffMainThread
		{
			get { return true; } // stateless; touches only the passed-in stream
		}

		/// <inheritdoc/>
		public object Deserialize(Stream payload, string typeTag)
		{
			int length = (int)payload.Length;

			byte[] bytes = new byte[length];

			int read = 0;

			while (read < length)
			{
				int chunk = payload.Read(bytes, read, length - read);

				if (chunk <= 0)
					break;

				read += chunk;
			}

			if (read != length)
			{
				byte[] truncated = new byte[read];
				System.Buffer.BlockCopy(bytes, 0, truncated, 0, read);
				return truncated;
			}

			return bytes;
		}
	}
}
