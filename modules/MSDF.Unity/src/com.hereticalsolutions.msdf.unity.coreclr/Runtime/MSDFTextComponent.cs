using System.Collections.Generic;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// World-space MSDF text component. Owns exactly one <see cref="Mesh"/> for its
	/// lifetime (rebuilds mutate it in place — no per-rebuild mesh allocation, no
	/// leaks), drives the renderer through a <see cref="MaterialPropertyBlock"/>
	/// (shared material assets are never mutated), and has exactly one invalidation
	/// path: mutations set a dirty flag, <see cref="RebuildIfDirty"/> performs the
	/// rebuild.
	/// </summary>
	[ExecuteAlways]
	[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
	public class MSDFTextComponent : MonoBehaviour
	{
		private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

		private static readonly int PxRangeId = Shader.PropertyToID("_PxRange");

		[Header("Font & Material")]
		[SerializeField] private MSDFFontAsset _fontAsset;
		[SerializeField] private Material _material; // null → shared default from Resources

		[Header("Text Settings")]
		[SerializeField] private string _text = "";
		[SerializeField] private float _fontSize = 0f; // 0 → font design size
		[SerializeField] private Color _color = Color.white;
		[SerializeField] private TextLayoutSettings _layout = TextLayoutSettings.Default;
		[SerializeField] private ETextUpdateMode _updateMode = ETextUpdateMode.OnChange;
		[SerializeField] private bool _richText;
		[SerializeField] private MSDFFontAsset[] _fallbackFonts;
		[SerializeField] private MSDFSpriteAtlasAsset _spriteAtlas;

		[Header("Renderer Passthrough")]
		[SerializeField] private int _sortingOrder;
		[SerializeField] private int _sortingLayerID;

		private MeshFilter _meshFilter;
		private MeshRenderer _meshRenderer;
		private Mesh _ownedMesh;
		private MeshTextMeshWriter _writer;
		private MaterialPropertyBlock _propertyBlock;
		private TextLayouter _layouter;
		private TextMeshBuilder _builder;
		private readonly List<PositionedGlyph> _glyphs = new List<PositionedGlyph>(256);
		private GlyphSinkAdapter _sink;

		private bool _dirty = true;
		private TextLayoutResult _lastResult;

		/// <summary>Result metrics of the last rebuild (width/height/line count).</summary>
		public TextLayoutResult LastLayoutResult => _lastResult;

		public string Text
		{
			get => _text;
			set { _text = value ?? ""; _dirty = true; }
		}

		public Color TextColor
		{
			get => _color;
			set { _color = value; _dirty = true; }
		}

		public float FontSize
		{
			get => _fontSize;
			set { _fontSize = value; _dirty = true; }
		}

		public MSDFFontAsset FontAsset
		{
			get => _fontAsset;
			set { _fontAsset = value; _dirty = true; }
		}

		public TextLayoutSettings LayoutSettings
		{
			get => _layout;
			set { _layout = value; _dirty = true; }
		}

		public ETextUpdateMode UpdateMode
		{
			get => _updateMode;
			set { _updateMode = value; _dirty = true; }
		}

		/// <summary>When true, <see cref="Text"/> is parsed for markup tags.</summary>
		public bool RichText
		{
			get => _richText;
			set { _richText = value; _dirty = true; }
		}

		/// <summary>Font-name resolver for rich-text &lt;font=name&gt; tags.</summary>
		public MSDFFontAsset[] FallbackFonts
		{
			get => _fallbackFonts;
			set { _fallbackFonts = value; _dirty = true; }
		}

		/// <summary>Sprite atlas for inline sprites (<c>&lt;sprite name=...&gt;</c>).</summary>
		public MSDFSpriteAtlasAsset SpriteAtlas
		{
			get => _spriteAtlas;
			set { _spriteAtlas = value; _dirty = true; }
		}

		/// <summary>Marks the component dirty; the rebuild happens on the next pump.</summary>
		public void MarkDirty()
		{
			_dirty = true;
		}

		/// <summary>Sets text and color together — one rebuild, not two.</summary>
		public void SetTextAndColor(string text, Color color)
		{
			_text = text ?? "";
			_color = color;
			_dirty = true;
		}

		private void Awake()
		{
			EnsureInitialized();
		}

		private void LateUpdate()
		{
			if (_updateMode == ETextUpdateMode.EveryFrame)
				_dirty = true;

			RebuildIfDirty();
		}

		private void OnValidate()
		{
			_dirty = true;

			// Inspector edits outside play mode must apply immediately.
			if (!Application.isPlaying)
				RebuildIfDirty();
		}

		public void RebuildIfDirty()
		{
			if (!_dirty)
				return;
			_dirty = false;

			EnsureInitialized();
			Rebuild();
		}

		private void EnsureInitialized()
		{
			if (_meshFilter == null)
				_meshFilter = GetComponent<MeshFilter>();
			if (_meshRenderer == null)
				_meshRenderer = GetComponent<MeshRenderer>();

			if (_layouter == null)
				_layouter = new TextLayouter();
			if (_builder == null)
				_builder = new TextMeshBuilder();
			if (_sink == null)
				_sink = new GlyphSinkAdapter(_glyphs);
			if (_propertyBlock == null)
				_propertyBlock = new MaterialPropertyBlock();

			EnsureOwnedMesh();
			ApplySorting();
			ApplyMaterial();
		}

		private void EnsureOwnedMesh()
		{
			// Domain reloads (and editor recompiles) can leave _ownedMesh pointing at a
			// live mesh while _writer is null, or vice versa. Recover both.
			if (_ownedMesh == null)
			{
				_ownedMesh = new Mesh
				{
					name = "MSDFV2TextMesh",
					hideFlags = HideFlags.DontSave
				};
				_ownedMesh.MarkDynamic();
			}

			if (_writer == null)
				_writer = new MeshTextMeshWriter(_ownedMesh);

			if (_meshFilter.sharedMesh != _ownedMesh)
				_meshFilter.sharedMesh = _ownedMesh;
		}

		private void ApplySorting()
		{
			_meshRenderer.sortingOrder = _sortingOrder;
			_meshRenderer.sortingLayerID = _sortingLayerID;
		}

		private void ApplyMaterial()
		{
			var material = _material != null ? _material : MSDFTextResources.SharedMaterial;
			if (material == null)
				return; // shader not authored yet (Stage 5); stay renderable later

			_propertyBlock.Clear();
			if (_fontAsset != null && _fontAsset.Atlas != null)
			{
				_propertyBlock.SetTexture(MainTexId, _fontAsset.Atlas);
				_propertyBlock.SetFloat(PxRangeId, _fontAsset.PxRange);
			}

			_meshRenderer.sharedMaterial = material;
			_meshRenderer.SetPropertyBlock(_propertyBlock);
		}

		private void Rebuild()
		{
			var font = _fontAsset != null ? _fontAsset.Font : null;

			if (font == null || string.IsNullOrEmpty(_text))
			{
				_writer.Begin(0);
				_writer.End();
				_lastResult = new TextLayoutResult();
				return;
			}

			float fontSize = _fontSize > 0f ? _fontSize : font.DesignSize;

			// Wire the sprite atlas into the layout for this rebuild.
			_layout.SpriteAtlas = _spriteAtlas;

			if (_richText)
			{
				var parser = new RichTextParser();
				if (parser.TryParse(_text, new AssetFontResolver(_fallbackFonts), out var spans, out _))
				{
					_lastResult = _layouter.Layout(spans, font, fontSize, in _layout, _sink);
				}
				else
				{
					_lastResult = _layouter.Layout(_text, font, fontSize, in _layout, _sink);
				}
			}
			else
			{
				_lastResult = _layouter.Layout(_text, font, fontSize, in _layout, _sink);
			}

			var color = new GlyphColor(_color.r, _color.g, _color.b, _color.a);
			_builder.Build(_glyphs, in color, _writer);

			ApplySubmeshMaterials();
		}

		/// <summary>Maps writer bucket keys to per-font / sprite materials.</summary>
		private void ApplySubmeshMaterials()
		{
			var keys = _writer.BucketKeys;
			if (keys.Count == 0)
				return;

			var template = _material != null ? _material : MSDFTextResources.SharedMaterial;
			if (template == null)
				return;

			var materials = new Material[keys.Count];
			for (int i = 0; i < keys.Count; i++)
			{
				if (ReferenceEquals(keys[i], MeshBucketKeys.SpriteAtlas))
				{
					materials[i] = SpriteMaterialCache.Get(_spriteAtlas) ?? template;
					continue;
				}

				// Bucket keys for text are the IReadOnlyMSDFFont instance; resolve the
				// owning asset via the component's font and the fallback list.
				MSDFFontAsset asset = ResolveFontAsset(keys[i] as IReadOnlyMSDFFont);
				materials[i] = FontMaterialCache.Get(template, asset);
			}
			_meshRenderer.sharedMaterials = materials;
		}

		private MSDFFontAsset ResolveFontAsset(IReadOnlyMSDFFont font)
		{
			if (font == null)
				return _fontAsset;
			if (_fontAsset != null && ReferenceEquals(_fontAsset.Font, font))
				return _fontAsset;
			if (_fallbackFonts != null)
			{
				foreach (var asset in _fallbackFonts)
					if (asset != null && ReferenceEquals(asset.Font, font))
						return asset;
			}
			return _fontAsset;
		}

		/// <summary>Resolves font names against the fallback-font list.</summary>
		private sealed class AssetFontResolver : IFontResolver
		{
			private readonly MSDFFontAsset[] _fonts;

			public AssetFontResolver(MSDFFontAsset[] fonts)
			{
				_fonts = fonts;
			}

			public IReadOnlyMSDFFont GetFont(string name)
			{
				if (string.IsNullOrEmpty(name) || _fonts == null)
					return null;
				foreach (var asset in _fonts)
					if (asset != null && asset.Font != null && asset.Font.FontName == name)
						return asset.Font;
				return null;
			}
		}

		private void OnDestroy()
		{
			if (_ownedMesh == null)
				return;

			if (Application.isPlaying)
				Destroy(_ownedMesh);
			else
				DestroyImmediate(_ownedMesh);

			_ownedMesh = null;
		}

		/// <summary>Adapter: layouter sink into the shared positioned-glyph list.</summary>
		private sealed class GlyphSinkAdapter : ITextGlyphSink
		{
			private readonly List<PositionedGlyph> _target;

			public GlyphSinkAdapter(List<PositionedGlyph> target)
			{
				_target = target;
			}

			public void Prepare(int capacityHint)
			{
				_target.Clear();
				if (_target.Capacity < capacityHint)
					_target.Capacity = capacityHint;
			}

			public void Write(in PositionedGlyph glyph)
			{
				_target.Add(glyph);
			}
		}
	}
}
