namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// A material with named typed properties and texture references by slot name.
	/// Depends on the referenced textures by name.
	/// </summary>
	public interface IMaterialDto : IDto
	{
		/// <summary>
		/// Named material properties (colors, scalars, vectors), ordinal-ordered.
		/// </summary>
		MaterialPropertyDto[] Properties { get; }

		/// <summary>
		/// Texture slot name → texture node name references, ordinal-ordered by slot.
		/// </summary>
		TextureSlotDto[] TextureSlots { get; }
	}

	/// <summary>
	/// One named material property with a typed value. Exactly one of the value
	/// fields is populated, selected by <see cref="Type"/>.
	/// </summary>
	public readonly struct MaterialPropertyDto
	{
		/// <summary>Property name (e.g. a shader uniform name).</summary>
		public readonly string Name;

		/// <summary>Value kind.</summary>
		public readonly EMaterialPropertyType Type;

		/// <summary>Scalar value (when <see cref="Type"/> is Scalar).</summary>
		public readonly float Scalar;

		/// <summary>Red / first component (Color or Vector).</summary>
		public readonly float X;

		/// <summary>Green / second component (Color or Vector).</summary>
		public readonly float Y;

		/// <summary>Blue / third component (Color or Vector).</summary>
		public readonly float Z;

		/// <summary>Alpha / fourth component (Color or Vector).</summary>
		public readonly float W;

		/// <summary>Text value (when <see cref="Type"/> is Text).</summary>
		public readonly string Text;

		private MaterialPropertyDto(
			string name,
			EMaterialPropertyType type,
			float scalar,
			float x,
			float y,
			float z,
			float w,
			string text)
		{
			Name = name;
			Type = type;
			Scalar = scalar;
			X = x;
			Y = y;
			Z = z;
			W = w;
			Text = text;
		}

		/// <summary>Creates a scalar property.</summary>
		public static MaterialPropertyDto CreateScalar(string name, float value)
		{
			return new MaterialPropertyDto(name, EMaterialPropertyType.Scalar, value, 0f, 0f, 0f, 0f, null);
		}

		/// <summary>Creates an RGBA color property.</summary>
		public static MaterialPropertyDto CreateColor(string name, float r, float g, float b, float a)
		{
			return new MaterialPropertyDto(name, EMaterialPropertyType.Color, 0f, r, g, b, a, null);
		}

		/// <summary>Creates a 4-component vector property.</summary>
		public static MaterialPropertyDto CreateVector(string name, float x, float y, float z, float w)
		{
			return new MaterialPropertyDto(name, EMaterialPropertyType.Vector, 0f, x, y, z, w, null);
		}

		/// <summary>Creates a text property (e.g. a shader name).</summary>
		public static MaterialPropertyDto CreateText(string name, string value)
		{
			return new MaterialPropertyDto(name, EMaterialPropertyType.Text, 0f, 0f, 0f, 0f, 0f, value);
		}
	}

	/// <summary>Value kind of a <see cref="MaterialPropertyDto"/>.</summary>
	public enum EMaterialPropertyType
	{
		/// <summary>Single float.</summary>
		Scalar = 0,

		/// <summary>RGBA color.</summary>
		Color = 1,

		/// <summary>4-component vector.</summary>
		Vector = 2,

		/// <summary>String value.</summary>
		Text = 3,
	}

	/// <summary>
	/// One texture slot binding: slot name → texture node name.
	/// </summary>
	public readonly struct TextureSlotDto
	{
		/// <summary>Slot name (e.g. <c>albedo</c>, <c>normal</c>).</summary>
		public readonly string Slot;

		/// <summary>Name of the texture node bound to the slot.</summary>
		public readonly string TextureName;

		/// <summary>Creates the binding.</summary>
		public TextureSlotDto(string slot, string textureName)
		{
			Slot = slot;
			TextureName = textureName;
		}
	}

	/// <summary>
	/// Immutable material DTO. Serialized schema v1.
	/// </summary>
	public sealed class MaterialDto : IMaterialDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Creates the DTO; arrays are cloned.</summary>
		public MaterialDto(
			string name,
			MaterialPropertyDto[] properties,
			TextureSlotDto[] textureSlots)
			: this(CurrentSchemaVersion, name, properties, textureSlots)
		{
		}

		internal MaterialDto(
			int schemaVersion,
			string name,
			MaterialPropertyDto[] properties,
			TextureSlotDto[] textureSlots)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			Properties = properties != null
				? (MaterialPropertyDto[])properties.Clone()
				: new MaterialPropertyDto[0];
			TextureSlots = textureSlots != null
				? (TextureSlotDto[])textureSlots.Clone()
				: new TextureSlotDto[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Material; }
		}

		/// <inheritdoc/>
		public MaterialPropertyDto[] Properties { get; }

		/// <inheritdoc/>
		public TextureSlotDto[] TextureSlots { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get
			{
				if (TextureSlots.Length == 0)
					return EmptyDependencies;

				string[] result = new string[TextureSlots.Length];

				for (int i = 0; i < TextureSlots.Length; i++)
					result[i] = TextureSlots[i].TextureName;

				return result;
			}
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
