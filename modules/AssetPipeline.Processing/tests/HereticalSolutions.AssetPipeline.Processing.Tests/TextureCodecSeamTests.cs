using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Texture codec seam tests: the shipped none codec's identity and codec-id
	/// normalization, and a registered custom codec selected by the recipe
	/// parameter (encode path + recorded id) versus the hint-disabled
	/// pass-through. (The unregistered-codec loud failure is covered by the
	/// re-hosted engine tests.)
	/// </summary>
	[TestFixture]
	public class TextureCodecSeamTests
	{
		[Test]
		public void NoneCodec_AlreadyNone_ReturnsSameInstance()
		{
			var texture = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 });

			ITextureDto result = NoneTextureCodec.Instance.Encode(texture);

			Assert.AreSame(texture, result);
		}

		[Test]
		public void NoneCodec_OtherCodecId_NormalizesToNone()
		{
			var texture = new TextureDto("tex", 1, 1, 3, "bc7", new byte[] { 1, 2, 3 });

			ITextureDto result = NoneTextureCodec.Instance.Encode(texture);

			Assert.AreNotSame(texture, result);
			Assert.AreEqual("none", result.Codec);
			Assert.AreEqual(1, result.Pixels[0]);
			Assert.AreEqual(3, result.Pixels.Length);
		}

		[Test]
		public void CustomCodec_SelectedByParameter_EncodesAndRecordsId()
		{
			var recording = new RecordingCodec();

			var codecs = new Dictionary<string, ITextureCodec>(StringComparer.Ordinal);
			codecs.Add(recording.CodecId, recording);

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(new TextureDto("tex", 1, 1, 3, "none", new byte[] { 5, 6, 7 })), "seed");
			graph.Add(new TextureCompressRecipe(codecs, hintEnabled: true), "compress", new[] { "seed" }, "codec=fake");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(
				graph, Source(new byte[] { 1 }), null, null);

			Assert.IsTrue(result.Success);
			Assert.AreEqual(1, recording.EncodeCount);

			var output = result.Products[result.Products.Count - 1].Dto as TextureDto;

			Assert.IsNotNull(output);
			Assert.AreEqual("fake", output.Codec);
			Assert.AreEqual(5, output.Pixels[0], "the codec received and re-emitted the source pixels");
		}

		[Test]
		public void CustomCodec_HintDisabled_PassesThroughUnencoded()
		{
			var recording = new RecordingCodec();

			var codecs = new Dictionary<string, ITextureCodec>(StringComparer.Ordinal);
			codecs.Add(recording.CodecId, recording);

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(new TextureDto("tex", 1, 1, 3, "none", new byte[] { 5, 6, 7 })), "seed");
			graph.Add(new TextureCompressRecipe(codecs, hintEnabled: false), "compress", new[] { "seed" }, "codec=fake");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(
				graph, Source(new byte[] { 1 }), null, null);

			Assert.IsTrue(result.Success);
			Assert.AreEqual(0, recording.EncodeCount);

			var output = result.Products[result.Products.Count - 1].Dto as TextureDto;

			Assert.IsNotNull(output);
			Assert.AreEqual("none", output.Codec);
		}

		private static ImportSource Source(byte[] bytes)
		{
			return new ImportSource(
				"/src/asset.bin",
				new MemoryStream(bytes, false),
				ArchiveTestHelpers.DeterministicGuid(941));
		}

		private sealed class RecordingCodec : ITextureCodec
		{
			public int EncodeCount;

			public string CodecId
			{
				get { return "fake"; }
			}

			public ITextureDto Encode(ITextureDto texture)
			{
				EncodeCount++;

				return new TextureDto(
					texture.Name,
					texture.Width,
					texture.Height,
					texture.Channels,
					CodecId,
					texture.Pixels);
			}
		}

		private sealed class SeedProductRecipe : IRecipe
		{
			private readonly IDto dto;

			public SeedProductRecipe(IDto dto)
			{
				this.dto = dto;
			}

			public string Id
			{
				get { return "test.seed"; }
			}

			public int Version
			{
				get { return 1; }
			}

			public IReadOnlyList<RecipeInput> Inputs
			{
				get { return new RecipeInput[0]; }
			}

			public IReadOnlyList<Product> Run(IRecipeContext context)
			{
				byte[] payload = DtoBinarySerializer.Serialize(dto);

				var product = new Product(
					dto.Name,
					DtoBinarySerializer.TypeTagFor(dto.Kind),
					payload,
					dto,
					dto.DependencyNames);

				context.Products.Add(product);

				return new[] { product };
			}
		}
	}
}