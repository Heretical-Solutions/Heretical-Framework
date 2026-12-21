using System.Collections.Generic;

using UnityEngine;


namespace HereticalSolutions.BlockoutBrush.Unity
{
    /// <summary>
    /// Scene preview for a BrushDocumentAsset: builds one child GameObject per
    /// brush with a MeshFilter/MeshRenderer, materials resolved from the
    /// catalog (dev material fallback). Rebuilds happen only on Validate or
    /// explicit Rebuild() calls (debounced by design — no per-frame work).
    /// </summary>
    [ExecuteAlways]
    public sealed class BrushDocumentBehaviour : MonoBehaviour
    {
        [SerializeField]
        private BrushDocumentAsset _document;

        [SerializeField]
        private float _textureSize = BrushMeshEmitter.DefaultTextureSize;

        private IMaterialCatalog _catalog;

        private readonly List<GameObject> _previews = new List<GameObject>();

        public BrushDocumentAsset Document
        {
            get => _document;
            set
            {
                _document = value;
                Rebuild();
            }
        }

        /// <summary>Material source; defaults to a UnityMaterialCatalog.</summary>
        public IMaterialCatalog Catalog
        {
            get => _catalog ??= new UnityMaterialCatalog();
            set => _catalog = value;
        }

        private void OnEnable()
        {
            if (_previews.Count == 0)
                Rebuild();
#if UNITY_EDITOR
            PreviewRenderSettings.Changed += ApplyRenderMode;
            // DontSave preview children must never leak across a scene unload:
            // destroy them as soon as the scene that owns this behaviour closes.
            UnityEditor.SceneManagement.EditorSceneManager.sceneClosing -= OnSceneClosing;
            UnityEditor.SceneManagement.EditorSceneManager.sceneClosing += OnSceneClosing;
#endif
        }

#if UNITY_EDITOR
        private void OnSceneClosing(UnityEngine.SceneManagement.Scene scene, bool removingScene)
        {
            if (gameObject.scene == scene)
                ClearPreviews();
        }
#endif

        private void OnValidate()
        {
            // Editor-side change notification; rebuilds only here or on
            // explicit Rebuild() calls. Deferred to delayCall: creating
            // GameObjects during OnValidate triggers "SendMessage cannot be
            // called during Awake/CheckConsistency/OnValidate" warnings.
            if (isActiveAndEnabled)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this != null && isActiveAndEnabled)
                        Rebuild();
                };
#else
                Rebuild();
#endif
            }
        }

#if UNITY_EDITOR
        /// <summary>Applies the tool mode's render mode:
        /// Textured = catalog materials, Flat = unlit gray, Wireframe =
        /// Handles-only (preview renderers hidden). Flat re-materializes via
        /// Rebuild(); Wireframe toggles the renderers.</summary>
        private void ApplyRenderMode()
        {
            bool wireframe = PreviewRenderSettings.RenderMode == ERenderMode.Wireframe;
            foreach (var preview in _previews)
                if (preview != null)
                    preview.SetActive(!wireframe);
            if (!wireframe)
                Rebuild(); // picks up Textured <-> Flat material changes
        }

        private Material _flatMaterial;

        private Material FlatMaterial
        {
            get
            {
                if (_flatMaterial == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader == null)
                        shader = Shader.Find("Unlit/Color");
                    _flatMaterial = new Material(shader) { name = "BlockoutBrush Flat" };
                    _flatMaterial.hideFlags = HideFlags.HideAndDontSave;
                    _flatMaterial.color = new Color(0.7f, 0.7f, 0.7f);
                }
                return _flatMaterial;
            }
        }
#endif

        [ContextMenu("Rebuild preview")]
        public void Rebuild()
        {
            ClearPreviews();

            if (_document == null)
                return;

            BrushDocument document;
            try
            {
                document = _document.Load();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[BlockoutBrush] Failed to parse {_document.name}: {e.Message}", this);
                return;
            }

            var materialIds = new List<string>();

            foreach (var node in document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null)
                    continue;

                // Hidden nodes/layers produce no preview child (Stage 9 wires
                // effective visibility into the scene preview).
                if (!LeakDetector.IsEffectivelyVisible(brushNode))
                    continue;

                var child = new GameObject(brushNode.Name);
                child.transform.SetParent(transform, false);
                child.hideFlags = HideFlags.DontSave;

                var mesh = BrushMeshBuilder.BuildMesh(
                    brushNode.Brush,
                    brushNode.Name,
                    materialIds,
                    _textureSize);
                mesh.hideFlags = HideFlags.DontSave;

                child.AddComponent<MeshFilter>().sharedMesh = mesh;

                var renderer = child.AddComponent<MeshRenderer>();
                var materials = new Material[materialIds.Count];
                for (int i = 0; i < materialIds.Count; i++)
                    materials[i] = ResolveMaterial(materialIds[i]);
                renderer.sharedMaterials = materials;

                _previews.Add(child);
            }

#if UNITY_EDITOR
            // Re-entering Wireframe after a rebuild must re-hide the previews.
            if (PreviewRenderSettings.RenderMode == ERenderMode.Wireframe)
                foreach (var preview in _previews)
                    preview.SetActive(false);
#endif
        }

        /// <summary>
        /// Converts the preview children into plain, scene-persistent meshes
        /// (saved into the scene file; no BlockoutBrush components left).
        /// </summary>
        [ContextMenu("Bake to scene meshes")]
        public void BakeToSceneMeshes()
        {
            if (_previews.Count == 0)
                Rebuild();

            foreach (var preview in _previews)
            {
                if (preview == null)
                    continue;

                preview.hideFlags = HideFlags.None;

                var filter = preview.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    filter.sharedMesh.hideFlags = HideFlags.None;
            }

            // Detach: the baked meshes are now plain scene objects owned by
            // the user; this behaviour no longer tracks or clears them.
            _previews.Clear();
        }

        private Material ResolveMaterial(string id)
        {
#if UNITY_EDITOR
            if (PreviewRenderSettings.RenderMode == ERenderMode.Flat)
                return FlatMaterial;
#endif
            if (_catalog is UnityMaterialCatalog unity)
                return unity.Resolve(id);

            // Non-Unity catalogs: dev material fallback.
            return FallbackCatalog.Resolve(id);
        }

        private static readonly UnityMaterialCatalog FallbackCatalog = new UnityMaterialCatalog();

        private void ClearPreviews()
        {
            foreach (var preview in _previews)
            {
                if (preview == null)
                    continue;

                var filter = preview.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    DestroyObject(filter.sharedMesh);

                DestroyObject(preview);
            }
            _previews.Clear();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            PreviewRenderSettings.Changed -= ApplyRenderMode;
            UnityEditor.SceneManagement.EditorSceneManager.sceneClosing -= OnSceneClosing;
            if (_flatMaterial != null)
            {
                DestroyImmediate(_flatMaterial);
                _flatMaterial = null;
            }
#endif
            ClearPreviews();
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
