using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// A recipe product (the byte contract for products): a serialized buffer +
	/// a type tag, never a temp file. Products are immutable; the product store
	/// owns them after a recipe run.
	/// </summary>
	public sealed class Product
	{
		/// <summary>Creates the product.</summary>
		/// <param name="name">Product name (unique inside the owning product set).</param>
		/// <param name="typeTag">Format tag (a DTO serializer tag, "Raw", "Source", "Document").</param>
		/// <param name="data">Serialized payload buffer.</param>
		/// <param name="dto">The typed DTO when the product carries one (null for raw payloads).</param>
		/// <param name="dependencies">
		/// Dependencies on other products in the same set, by product name.
		/// </param>
		public Product(
			string name,
			string typeTag,
			byte[] data,
			DTOs.IDto dto,
			string[] dependencies)
		{
			Name = name ?? string.Empty;
			TypeTag = typeTag ?? string.Empty;
			Data = data ?? throw new ArgumentNullException(nameof(data));
			Dto = dto;
			Dependencies = dependencies != null ? (string[])dependencies.Clone() : new string[0];
		}

		/// <summary>Product name (unique inside the owning product set).</summary>
		public string Name { get; }

		/// <summary>Format tag chosen by the emitting recipe.</summary>
		public string TypeTag { get; }

		/// <summary>Serialized payload buffer (the byte contract).</summary>
		public byte[] Data { get; }

		/// <summary>The typed DTO, or null for raw payloads.</summary>
		public DTOs.IDto Dto { get; }

		/// <summary>Dependencies on other products in the same set, by name.</summary>
		public string[] Dependencies { get; }

		/// <summary>Payload length in bytes (measured at emission).</summary>
		public int Size
		{
			get { return Data.Length; }
		}
	}

	/// <summary>
	/// Product store handed to <see cref="IRecipeContext"/> implementations.
	/// </summary>
	public interface IProductStore
	{
		/// <summary>All products in deterministic (insertion) order.</summary>
		IReadOnlyList<Product> Products { get; }

		/// <summary>Looks up a product by name; null when absent.</summary>
		Product Get(string name);

		/// <summary>
		/// Adds a product. A product added under an existing name REPLACES it in
		/// place (deterministic refinement semantics: transform recipes like
		/// material.resolve consume a product and emit the refined version under
		/// the same name; insertion position is preserved).
		/// </summary>
		void Add(Product product);
	}
}
