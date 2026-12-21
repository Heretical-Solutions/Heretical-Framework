using System.IO;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing
{
	/// <summary>
	/// <see cref="IPayloadDeserializer"/> for typed DTO payloads: dispatches on
	/// the entry's type tag to <see cref="DtoBinarySerializer"/> and returns the
	/// typed DTO (<see cref="MeshDto"/>, <see cref="MaterialDto"/>, …). Register
	/// one instance per DTO type tag at the runtime composition root so
	/// <c>Acquire&lt;MeshDto&gt;</c> returns real data out of a mounted archive.
	///
	/// <para>The serializer behind these tags is a documented seam: an
	/// alternative serializer implementation can replace the payload bodies
	/// without touching the runtime.</para>
	/// </summary>
	public sealed class DtoPayloadDeserializer : IPayloadDeserializer
	{
		/// <summary>Shared instance (stateless).</summary>
		public static readonly DtoPayloadDeserializer Instance = new DtoPayloadDeserializer();

		private DtoPayloadDeserializer()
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
				throw new DtoFormatException(
					"DTO payload stream ended early (" + read + " of " + length + " bytes).");
			}

			return DtoBinarySerializer.Deserialize(bytes);
		}
	}
}
