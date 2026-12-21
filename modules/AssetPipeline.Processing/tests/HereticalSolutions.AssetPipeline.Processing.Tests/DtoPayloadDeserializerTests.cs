using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Typed-DTO payload deserializer tests: the runtime deserializer seam
	/// (DtoPayloadDeserializer implements the landed IPayloadDeserializer
	/// contract): typed round-trips through the type-tag surface, short-stream
	/// failure, Raw-payload and truncated-body rejection, and the stateless
	/// off-main-thread declaration.
	/// </summary>
	[TestFixture]
	public class DtoPayloadDeserializerTests
	{
		[Test]
		public void Deserialize_TexturePayload_ReturnsTextureDto()
		{
			var texture = new TextureDto("tex", 2, 1, 3, "none", new byte[] { 1, 2, 3, 4, 5, 6 });

			byte[] payload = DtoBinarySerializer.Serialize(texture);

			object result = DtoPayloadDeserializer.Instance.Deserialize(
				new MemoryStream(payload, false),
				DtoBinarySerializer.TypeTagFor(EDtoKind.Texture));

			var back = result as TextureDto;

			Assert.IsNotNull(back);
			Assert.AreEqual("tex", back.Name);
			Assert.AreEqual(2, back.Width);
			Assert.AreEqual(6, back.Pixels.Length);
			Assert.AreEqual("none", back.Codec);
		}

		[Test]
		public void Deserialize_MaterialPayload_ReturnsMaterialDto()
		{
			var material = new MaterialDto(
				"mat",
				new[] { MaterialPropertyDto.CreateColor("albedo", 0.5f, 0.25f, 0f, 1f) },
				new[] { new TextureSlotDto("albedo", "tex") });

			byte[] payload = DtoBinarySerializer.Serialize(material);

			object result = DtoPayloadDeserializer.Instance.Deserialize(
				new MemoryStream(payload, false),
				DtoBinarySerializer.TypeTagFor(EDtoKind.Material));

			var back = result as MaterialDto;

			Assert.IsNotNull(back);
			Assert.AreEqual("mat", back.Name);
			Assert.AreEqual(1, back.Properties.Length);
			Assert.AreEqual("albedo", back.TextureSlots[0].Slot);
			Assert.AreEqual("tex", back.TextureSlots[0].TextureName);
		}

		[Test]
		public void Deserialize_RawPayload_ThrowsDtoFormatException()
		{
			// A Raw-kind payload (kind tag 0): Raw payloads are not serialized DTOs.
			byte[] payload;

			using (MemoryStream stream = new MemoryStream())
			using (BinaryWriter writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
			{
				writer.Write(new byte[] { (byte)'A', (byte)'P', (byte)'D', (byte)'3' });
				writer.Write((uint)0); // EDtoKind.Raw
				writer.Write(1);       // schema version
				writer.Write((byte)7); // body
				payload = stream.ToArray();
			}

			DtoFormatException exception = Assert.Throws<DtoFormatException>(() =>
				DtoPayloadDeserializer.Instance.Deserialize(new MemoryStream(payload, false), "Raw"));

			StringAssert.Contains("Raw payloads are not serialized DTOs.", exception.Message);
		}

		[Test]
		public void Deserialize_ShortStream_ThrowsDtoFormatException()
		{
			// The stream reports more bytes than it can deliver: the deserializer
			// must fail loudly instead of deserializing a partial payload.
			byte[] payload = DtoBinarySerializer.Serialize(
				new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 }));

			DtoFormatException exception = Assert.Throws<DtoFormatException>(() =>
				DtoPayloadDeserializer.Instance.Deserialize(
					new ShortStream(payload, 10, 64), "Texture"));

			StringAssert.Contains("stream ended early", exception.Message);
		}

		[Test]
		public void Deserialize_TruncatedBody_ThrowsDtoFormatException()
		{
			byte[] payload = DtoBinarySerializer.Serialize(
				new TextureDto("tex", 4, 4, 3, "none", new byte[48]));

			byte[] truncated = new byte[payload.Length - 3];

			Array.Copy(payload, truncated, truncated.Length);

			DtoFormatException exception = Assert.Throws<DtoFormatException>(() =>
				DtoPayloadDeserializer.Instance.Deserialize(new MemoryStream(truncated, false), "Texture"));

			StringAssert.Contains("truncated inside the body", exception.Message);
		}

		[Test]
		public void Instance_IsShared_And_OffMainThreadSafe()
		{
			Assert.AreSame(DtoPayloadDeserializer.Instance, DtoPayloadDeserializer.Instance);
			Assert.IsTrue(
				DtoPayloadDeserializer.Instance.CanDeserializeOffMainThread,
				"the stateless deserializer declares itself safe to run off the main thread");
		}

		/// <summary>
		/// A stream that reports <see cref="Stream.Length"/> larger than the bytes
		/// it can deliver (delivering at most <c>deliverBytes</c>, in small chunks).
		/// </summary>
		private sealed class ShortStream : Stream
		{
			private readonly byte[] data;
			private readonly long declaredLength;
			private int position;

			public ShortStream(byte[] data, int deliverBytes, long declaredLength)
			{
				this.data = new byte[deliverBytes];
				Array.Copy(data, this.data, deliverBytes);
				this.declaredLength = declaredLength;
			}

			public override bool CanRead
			{
				get { return true; }
			}

			public override bool CanSeek
			{
				get { return false; }
			}

			public override bool CanWrite
			{
				get { return false; }
			}

			public override long Length
			{
				get { return declaredLength; }
			}

			public override long Position
			{
				get { return position; }
				set { throw new NotSupportedException(); }
			}

			public override int Read(byte[] buffer, int offset, int count)
			{
				int chunk = Math.Min(count, Math.Min(data.Length - position, 4));

				if (chunk <= 0)
					return 0;

				Array.Copy(data, position, buffer, offset, chunk);
				position += chunk;

				return chunk;
			}

			public override void Flush()
			{
			}

			public override long Seek(long offset, SeekOrigin origin)
			{
				throw new NotSupportedException();
			}

			public override void SetLength(long value)
			{
				throw new NotSupportedException();
			}

			public override void Write(byte[] buffer, int offset, int count)
			{
				throw new NotSupportedException();
			}
		}
	}
}