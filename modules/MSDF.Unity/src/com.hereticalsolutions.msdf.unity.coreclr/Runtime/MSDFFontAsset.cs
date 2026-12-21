using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// ScriptableObject pairing the baked atlas texture with font metadata.
	/// Flat serialized arrays; dictionaries rebuilt on load. The distance range used at
	/// bake time lives here (<see cref="PxRange"/>) so the renderer can never disagree
	/// with the bake (legacy bug: free per-renderer slider).
	/// </summary>
	[CreateAssetMenu(fileName = "MSDFV2Font", menuName = "MSDF V2/Font Asset")]
	public class MSDFFontAsset : ScriptableObject, ISerializationCallbackReceiver
	{
		[Header("Atlas")]
		[SerializeField] private Texture2D _atlas;

		[Header("Metrics (em-space at design size)")]
		[SerializeField] private string _fontName;
		[SerializeField] private float _designSize = 64f;
		[SerializeField] private float _lineHeight = 1.2f;
		[SerializeField] private float _ascender = 0.8f;
		[SerializeField] private float _descender = -0.2f;
		[SerializeField] private float _pxRange = 4f;

		[Header("Bake provenance")]
		[SerializeField] private string _bakeHash;

		[Header("Glyph data (flat arrays; rebuilt on load)")]
		[SerializeField] private GlyphEntryDTO[] _glyphs = System.Array.Empty<GlyphEntryDTO>();
		[SerializeField] private long[] _kerningKeys = System.Array.Empty<long>();
		[SerializeField] private float[] _kerningValues = System.Array.Empty<float>();

		private MSDFFontData _font;

		public Texture2D Atlas => _atlas;

		/// <summary>Immutable runtime font view; null until initialized.</summary>
		public IReadOnlyMSDFFont Font
		{
			get
			{
				EnsureInitialized();
				return _font;
			}
		}

		public float PxRange => _pxRange;

		public string BakeHash => _bakeHash;

		/// <summary>Non-zero when the loaded data contained duplicate entries (malformed bake).</summary>
		public int DuplicatesDropped => _font?.DuplicatesDropped ?? 0;

		private void EnsureInitialized()
		{
			if (_font != null)
				return;

			var glyphs = new GlyphEntry[_glyphs.Length];
			for (int i = 0; i < _glyphs.Length; i++)
				glyphs[i] = _glyphs[i].ToGlyphEntry();

			_font = MSDFFontData.FromArrays(
				_fontName, _designSize, _lineHeight, _ascender, _descender, _pxRange,
				glyphs, _kerningKeys, _kerningValues);

			if (_font.DuplicatesDropped > 0)
			{
				Debug.LogWarning(
					$"[MSDFV2] Font asset '{name}' contained {_font.DuplicatesDropped} " +
					"duplicate glyph/kerning entries (last write won). Re-bake recommended.");
			}
		}

		public void OnAfterDeserialize()
		{
			_font = null; // rebuilt lazily on first access
		}

		public void OnBeforeSerialize()
		{
		}

		/// <summary>
		/// Editor/baking entry point: replaces the asset's content with built data.
		/// </summary>
		public void SetData(Texture2D atlas, IReadOnlyMSDFFont data, string bakeHash)
		{
			_atlas = atlas;
			_fontName = data.FontName;
			_designSize = data.DesignSize;
			_lineHeight = data.LineHeight;
			_ascender = data.Ascender;
			_descender = data.Descender;
			_pxRange = data.PxRange;
			_bakeHash = bakeHash;

			var raw = data.ToGlyphArray();
			_glyphs = new GlyphEntryDTO[raw.Length];
			for (int i = 0; i < raw.Length; i++)
				_glyphs[i] = new GlyphEntryDTO(raw[i]);

			data.ToKerningArrays(out _kerningKeys, out _kerningValues);
			_font = data as MSDFFontData;
		}
	}
}
