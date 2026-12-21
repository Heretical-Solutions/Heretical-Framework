using UnityEngine;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// Materializes <see cref="MaterialDto"/> payloads into
	/// <see cref="Material"/> instances (spec §4.4): shader lookup by name with
	/// fallback, then typed property and texture-slot application.
	///
	/// <para>Shader selection: the first <see cref="EMaterialPropertyType.Text"/>
	/// property named <c>"shader"</c> names the shader (a
	/// <c>MaterialResolveRecipe</c>-side convention); when absent, not found, or
	/// not requested, the configurable fallback shader is used
	/// (<c>"Standard"</c> by default).</para>
	///
	/// <para>Properties are applied by <see cref="Material.HasProperty(int)"/>:
	/// a property the resolved shader does not expose is skipped silently —
	/// the DTO carries the full imported property set and materialization must
	/// not fail on shader-version drift.</para>
	///
	/// <para>Texture slots: slot names map to shader properties (<c>albedo</c> →
	/// <c>_MainTex</c>, <c>normal</c> → <c>_BumpMap</c>; an already
	/// <c>_</c>-prefixed slot is passed through). Textures are acquired through
	/// the context runtime by name (chainlink-aware) — never deserialized
	/// directly (the materializer seam's "no resolver bypass" property).</para>
	/// </summary>
	public sealed class MaterialMaterializer : IAssetMaterializer<IMaterialDto, Material>
	{
		/// <summary>Name of the text property that carries the shader name.</summary>
		public const string ShaderPropertyName = "shader";

		private readonly string _fallbackShaderName;

		/// <summary>
		/// Creates the materializer. <paramref name="fallbackShaderName"/> is the
		/// shader used when the DTO does not name one (or names one that cannot
		/// be found); <c>"Standard"</c> when null.
		/// </summary>
		public MaterialMaterializer(string fallbackShaderName = null)
		{
			_fallbackShaderName = string.IsNullOrEmpty(fallbackShaderName)
				? "Standard"
				: fallbackShaderName;
		}

		/// <inheritdoc/>
		public string TypeTag
		{
			get { return DtoBinarySerializer.TypeTagFor(EDtoKind.Material); }
		}

		/// <inheritdoc/>
		public Material Materialize(IMaterialDto dto, IMaterializeContext context)
		{
			if (dto == null)
				throw new System.ArgumentNullException(nameof(dto));

			string shaderName = FindShaderName(dto);

			if (string.IsNullOrEmpty(shaderName))
				shaderName = _fallbackShaderName;

			Shader shader = Shader.Find(shaderName);

			if (shader == null && shaderName != _fallbackShaderName)
			{
				Debug.LogWarning(
					"[AssetPipeline] Material '" + (dto.Name ?? string.Empty)
					+ "': shader '" + shaderName + "' not found; falling back to '"
					+ _fallbackShaderName + "'.");

				shader = Shader.Find(_fallbackShaderName);
			}

			if (shader == null)
			{
				throw new AssetRuntimeException(
					"Material '" + (dto.Name ?? string.Empty)
					+ "': neither shader '" + shaderName + "' nor the fallback shader '"
					+ _fallbackShaderName + "' could be found.");
			}

			Material material = new Material(shader);

			material.name = string.IsNullOrEmpty(dto.Name) ? "Material" : dto.Name;

			ApplyProperties(material, dto);

			ApplyTextureSlots(material, dto, context);

			return material;
		}

		private static string FindShaderName(IMaterialDto dto)
		{
			for (int i = 0; i < dto.Properties.Length; i++)
			{
				MaterialPropertyDto property = dto.Properties[i];

				if (property.Type == EMaterialPropertyType.Text
					&& string.Equals(property.Name, ShaderPropertyName, System.StringComparison.Ordinal)
					&& !string.IsNullOrEmpty(property.Text))
				{
					return property.Text;
				}
			}

			return null;
		}

		private static void ApplyProperties(Material material, IMaterialDto dto)
		{
			for (int i = 0; i < dto.Properties.Length; i++)
			{
				MaterialPropertyDto property = dto.Properties[i];

				if (string.IsNullOrEmpty(property.Name)
					|| property.Type == EMaterialPropertyType.Text)
				{
					continue;
				}

				int propertyId = Shader.PropertyToID(property.Name);

				if (!material.HasProperty(propertyId))
					continue;

				switch (property.Type)
				{
					case EMaterialPropertyType.Scalar:
						material.SetFloat(propertyId, property.Scalar);
						break;

					case EMaterialPropertyType.Color:
						material.SetColor(
							propertyId,
							new Color(property.X, property.Y, property.Z, property.W));
						break;

					case EMaterialPropertyType.Vector:
						material.SetVector(
							propertyId,
							new Vector4(property.X, property.Y, property.Z, property.W));
						break;
				}
			}
		}

		private static void ApplyTextureSlots(
			Material material,
			IMaterialDto dto,
			IMaterializeContext context)
		{
			for (int i = 0; i < dto.TextureSlots.Length; i++)
			{
				TextureSlotDto slot = dto.TextureSlots[i];

				if (string.IsNullOrEmpty(slot.Slot) || string.IsNullOrEmpty(slot.TextureName))
					continue;

				string propertyName = ResolveSlotName(slot.Slot);

				int propertyId = Shader.PropertyToID(propertyName);

				if (!material.HasProperty(propertyId))
					continue;

				// Acquire the texture through the runtime (chainlink-aware name
				// resolution) — never deserialize it directly.
				IAssetRef<Texture2D> textureRef =
					context.Runtime.Acquire<Texture2D>(slot.TextureName);

				if (textureRef == null)
				{
					Debug.LogWarning(
						"[AssetPipeline] Material '" + (dto.Name ?? string.Empty)
						+ "': texture '" + slot.TextureName + "' for slot '" + slot.Slot
						+ "' is not registered; the slot stays unbound.");

					continue;
				}

				// Peek — the lease is released immediately. The refcount keeps
				// the texture alive through this materialization; afterwards the
				// material holds a Unity object reference and the runtime's
				// cached payload is ref-counted by whoever holds the material's
				// asset ref.
				using (textureRef)
				{
					material.SetTexture(propertyId, textureRef.Value);
				}
			}
		}

		private static string ResolveSlotName(string slot)
		{
			if (slot.StartsWith("_", System.StringComparison.Ordinal))
				return slot;

			switch (slot)
			{
				case "albedo":
					return "_MainTex";

				case "normal":
					return "_BumpMap";

				case "metallic":
					return "_MetallicGlossMap";

				case "emission":
					return "_EmissionMap";

				case "occlusion":
					return "_OcclusionMap";

				default:
					return "_" + slot;
			}
		}
	}
}
