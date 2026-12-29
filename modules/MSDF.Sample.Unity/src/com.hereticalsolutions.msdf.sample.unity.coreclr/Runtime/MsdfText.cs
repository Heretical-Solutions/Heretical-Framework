using System;
using UnityEngine;

namespace Heretical.Msdf
{
    [AddComponentMenu("MSDF/MSDF Text")]
    [ExecuteAlways]
    [HelpURL("https://github.com/ExtraBinoss/MSDFGen-Sharp")]
    public sealed class MsdfText : MonoBehaviour
    {
        [SerializeField, TextArea(3, 30)] string text = "MSDF Text";
        [SerializeField] MsdfFontAsset fontAsset;
        [SerializeField] Material materialOverride;

        [Header("Typography")]
        [SerializeField, Min(0.01f)] float fontSize = 1f;
        [SerializeField] MsdfFontStyle fontStyle = MsdfFontStyle.Regular;
        [SerializeField] Color color = Color.white;
        [SerializeField, Tooltip("Underline and strikethrough are emitted as extra quads using the font's own metrics.")]
        bool underline, strikethrough;

        [Header("Outline")]
        [SerializeField, Range(0f, 0.25f), Tooltip("Outline width in em units (fraction of font size).")]
        float outlineWidthEm;
        [SerializeField] Color outlineColor = Color.black;

        [Header("Layout")]
        [SerializeField] Vector2 rectSize = new Vector2(10f, 4f);
        [SerializeField] bool wrapEnabled = true;
        [SerializeField] MsdfOverflowModes overflow = MsdfOverflowModes.Overflow;
        [SerializeField] MsdfAlignmentOptions alignment = MsdfAlignmentOptions.TopLeft;
        [SerializeField, Tooltip("Extra space between baselines, in em units.")] float lineSpacing;
        [SerializeField, Tooltip("Extra space between hard line breaks (paragraphs), in em units.")] float paragraphSpacing;
        [SerializeField, Tooltip("Added to every glyph advance, in local units.")] float characterSpacing;
        [SerializeField, Tooltip("Added to every space character advance, in local units.")] float wordSpacing;
        [SerializeField] Vector4 padding = new Vector4(0f, 0f, 0f, 0f);

        [Header("Rendering")]
        [SerializeField] int sortingOrder;
        [SerializeField] bool applySortingOrder;
        [SerializeField, Tooltip("Rebuild during editing in the scene view as well as in play mode.")]
        bool liveEdit = true;

        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        Mesh mesh;
        MaterialPropertyBlock block;
        bool dirty = true;
        MsdfMeshData lastData;

        public string Text { get => text; set { if (text != value) { text = value; dirty = true; } } }
        public MsdfFontAsset FontAsset { get => fontAsset; set { fontAsset = value; dirty = true; } }
        public float FontSize { get => fontSize; set { fontSize = Mathf.Max(0.01f, value); dirty = true; } }
        public Color Color { get => color; set { color = value; dirty = true; } }
        public MsdfAlignmentOptions Alignment { get => alignment; set { alignment = value; dirty = true; } }
        public bool WrapEnabled { get => wrapEnabled; set { wrapEnabled = value; dirty = true; } }
        public Vector2 RectSize { get => rectSize; set { rectSize = value; dirty = true; } }
        public MsdfMeshData LastMeshData => lastData;

        public MsdfFontStyle Style
        {
            get => fontStyle;
            set { fontStyle = value; dirty = true; }
        }

        public float LineSpacing
        {
            get => lineSpacing;
            set { lineSpacing = value; dirty = true; }
        }

        public float CharacterSpacing
        {
            get => characterSpacing;
            set { characterSpacing = value; dirty = true; }
        }

        public float WordSpacing
        {
            get => wordSpacing;
            set { wordSpacing = value; dirty = true; }
        }

        public Vector4 Padding
        {
            get => padding;
            set { padding = value; dirty = true; }
        }

        public MsdfOverflowModes Overflow
        {
            get => overflow;
            set { overflow = value; dirty = true; }
        }

        public void SetStyle(MsdfFontStyle style) { fontStyle = style; dirty = true; }
        public void SetUnderline(bool on) { underline = on; dirty = true; }
        public void SetStrikethrough(bool on) { strikethrough = on; dirty = true; }

        public void SetOutline(float widthEm, Color color)
        {
            outlineWidthEm = Mathf.Clamp(widthEm, 0f, 0.25f);
            outlineColor = color;
            dirty = true;
        }

        public void SetMaterialOverride(Material material)
        {
            materialOverride = material;
            dirty = true;
        }

        public float PreferredWidth => lastData.contentWidth;
        public float PreferredHeight => lastData.contentHeight;
        public float MinWidth => 0f;
        public float MinHeight => fontAsset != null && fontAsset.samplePointSize > 0
            ? fontAsset.metrics.lineHeight * fontSize
            : fontSize * 1.2f;

        public bool IsDirty { get => dirty; }

        void OnEnable()
        {
            EnsureRenderers();
            dirty = true;
        }

        void OnDisable()
        {
            if (meshRenderer != null) meshRenderer.enabled = false;
        }

        void OnDestroy()
        {
            if (mesh != null)
            {
                // [ExecuteAlways] means this runs during edit-mode teardown too, where Destroy
                // throws "Destroy may not be called from edit mode".
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
                mesh = null;
            }
        }

        void OnValidate()
        {
            fontSize = Mathf.Max(0.01f, fontSize);
            dirty = true;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying && !liveEdit) return;
            if (dirty) Rebuild();
        }

#if UNITY_EDITOR
        void OnDidApplyAnimationProperties() => dirty = true;
#endif

        public void Rebuild()
        {
            dirty = false;
            EnsureRenderers();
            if (fontAsset == null)
            {
                ClearMesh();
                return;
            }

            var input = new MsdfTextInput
            {
                text = text,
                font = fontAsset,
                fontSize = fontSize,
                style = fontStyle,
                color = color,
                paddingLeft = padding.x,
                paddingRight = padding.y,
                paddingTop = padding.z,
                paddingBottom = padding.w,
                rectWidth = rectSize.x,
                rectHeight = rectSize.y,
                wrapEnabled = wrapEnabled,
                overflow = overflow,
                alignment = alignment,
                lineSpacing = lineSpacing,
                paragraphSpacing = paragraphSpacing,
                characterSpacing = characterSpacing,
                wordSpacing = wordSpacing,
                underline = underline,
                strikethrough = strikethrough,
            };

            lastData = MsdfTextLayout.Build(in input);

            if (lastData.IsEmpty)
            {
                ClearMesh();
                return;
            }

            if (mesh == null)
            {
                mesh = new Mesh { name = "MSDF Text \"" + ShortLabel() + "\"" };
                meshFilter.sharedMesh = mesh;
            }
            else
            {
                mesh.Clear(true);
            }

            mesh.indexFormat = lastData.vertices.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(lastData.vertices);
            mesh.SetUVs(0, lastData.uvs);
            mesh.SetUVs(1, lastData.uvs1);
            mesh.SetColors(lastData.colors);
            mesh.SetTriangles(lastData.triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);

            ApplyMaterialProperties();
            meshRenderer.enabled = true;
        }

        void ApplyMaterialProperties()
        {
            if (block == null) block = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(block);

            var baseMaterial = EffectiveMaterial;
            float distanceRange = fontAsset.distanceRange;
            if (baseMaterial != null && baseMaterial.HasProperty("_DistanceRange"))
                distanceRange = baseMaterial.GetFloat("_DistanceRange");

            block.SetFloat("_DistanceRange", fontAsset.distanceRange);
            block.SetFloat("_SamplePointSize", fontAsset.samplePointSize);
            block.SetVector("_AtlasSize", new Vector4(fontAsset.atlasSize.x, fontAsset.atlasSize.y, 0f, 0f));
            block.SetFloat("_OutlineWidthEm", outlineWidthEm);
            block.SetColor("_OutlineColor", outlineColor);
            meshRenderer.SetPropertyBlock(block);
        }

        Material EffectiveMaterial => materialOverride != null ? materialOverride : fontAsset != null ? fontAsset.material : null;

        void ClearMesh()
        {
            if (mesh != null) mesh.Clear();
            if (meshRenderer != null) meshRenderer.enabled = false;
        }

        void EnsureRenderers()
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();

            var mat = EffectiveMaterial;
            if (mat != null && meshRenderer.sharedMaterial != mat)
                meshRenderer.sharedMaterial = mat;

            if (applySortingOrder)
            {
                meshRenderer.sortingLayerID = 0;
                meshRenderer.sortingOrder = sortingOrder;
            }
        }

        string ShortLabel()
        {
            if (string.IsNullOrEmpty(text)) return "empty";
            return text.Length <= 16 ? text : text.Substring(0, 16) + "...";
        }

        // Unity invokes Reset() when the component is attached, including via
        // new GameObject(name, typeof(MsdfText)). Renaming the GameObject here would clobber
        // whatever name the caller asked for, so only field values are touched.
        void Reset()
        {
            text = "MSDF Text";
            fontSize = 1f;
            rectSize = new Vector2(10f, 4f);
            alignment = MsdfAlignmentOptions.TopLeft;
            color = Color.white;
        }
    }
}
