using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.BlockoutBrush.Unity
{
    /// <summary>
    /// IMaterialCatalog backed by the Unity project: dev/grid materials
    /// (procedural checker textures generated in code) plus, in the editor,
    /// every Texture2D in the project grouped by directory.
    /// Also resolves ids to UnityEngine.Material instances for previews
    /// (cached; URP Lit shader with the texture as main map).
    /// </summary>
    public sealed class UnityMaterialCatalog : IMaterialCatalog
    {
        public const string GridDefaultId = "dev/grid_default";
        public const string GridOrangeId = "dev/grid_orange";
        public const string GridGrayId = "dev/grid_gray";

        private const int GridTextureSize = 64;

        private const int GridCellSize = 8;

        private static readonly MaterialInfo[] DevMaterials =
        {
            new MaterialInfo
            {
                Id = GridDefaultId,
                DisplayName = "Grid (default)",
                Folder = "dev",
                ThumbnailKey = GridDefaultId
            },
            new MaterialInfo
            {
                Id = GridOrangeId,
                DisplayName = "Grid (orange)",
                Folder = "dev",
                ThumbnailKey = GridOrangeId
            },
            new MaterialInfo
            {
                Id = GridGrayId,
                DisplayName = "Grid (gray)",
                Folder = "dev",
                ThumbnailKey = GridGrayId
            },
        };

        private readonly Dictionary<string, MaterialInfo> _byId =
            new Dictionary<string, MaterialInfo>();

        private readonly Dictionary<string, Material> _materials =
            new Dictionary<string, Material>();

        private readonly Dictionary<string, Texture2D> _devTextures =
            new Dictionary<string, Texture2D>();

        private bool _enumerated;

        public IEnumerable<MaterialInfo> All
        {
            get
            {
                EnsureEnumerated();
                return _byId.Values;
            }
        }

        public bool TryGet(string id, out MaterialInfo info)
        {
            EnsureEnumerated();
            return _byId.TryGetValue(id ?? string.Empty, out info);
        }

        public IEnumerable<MaterialInfo> Search(string query, string folder = null)
        {
            EnsureEnumerated();
            foreach (var info in _byId.Values)
            {
                if (folder != null
                    && !string.Equals(info.Folder, folder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(query)
                    && info.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0
                    && (info.DisplayName == null
                        || info.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                yield return info;
            }
        }

        /// <summary>
        /// Resolves a material id to a UnityEngine.Material for previews.
        /// Unknown ids fall back to the default dev grid material.
        /// </summary>
        public Material Resolve(string id)
        {
            EnsureEnumerated();

            if (string.IsNullOrEmpty(id) || !_byId.ContainsKey(id))
                id = GridDefaultId;

            if (_materials.TryGetValue(id, out var material) && material != null)
                return material;

            material = CreateMaterial(id);
            _materials[id] = material;
            return material;
        }

        public void Invalidate()
        {
            _enumerated = false;

            foreach (var m in _materials.Values)
                if (m != null)
                    DestroyObject(m);
            _materials.Clear();

            foreach (var t in _devTextures.Values)
                if (t != null)
                    DestroyObject(t);
            _devTextures.Clear();
        }

        private void EnsureEnumerated()
        {
            if (_enumerated)
                return;

            _enumerated = true;

            foreach (var dev in DevMaterials)
                _byId[dev.Id] = dev;

#if UNITY_EDITOR
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Texture2D"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path))
                    continue;

                string folder = System.IO.Path
                    .GetDirectoryName(path)?
                    .Replace('\\', '/') ?? string.Empty;

                string name = System.IO.Path.GetFileNameWithoutExtension(path);

                // Asset paths are unique — usable as material ids.
                _byId[path] = new MaterialInfo
                {
                    Id = path,
                    DisplayName = name,
                    Folder = folder,
                    ThumbnailKey = path
                };
            }
#endif
        }

        private Material CreateMaterial(string id)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            var material = new Material(shader) { name = $"BlockoutBrush/{id}" };

            var texture = ResolveTexture(id);
            if (texture != null && material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);
            else if (texture != null && material.HasProperty("_MainTex"))
                material.SetTexture("_MainTex", texture);

            return material;
        }

        private Texture2D ResolveTexture(string id)
        {
            if (id.StartsWith("dev/", StringComparison.Ordinal))
                return DevTexture(id);

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(id);
#else
            return null;
#endif
        }

        private Texture2D DevTexture(string id)
        {
            if (_devTextures.TryGetValue(id, out var texture) && texture != null)
                return texture;

            Color a, b;
            switch (id)
            {
                case GridOrangeId:
                    a = new Color(0.85f, 0.45f, 0.10f);
                    b = new Color(0.55f, 0.28f, 0.06f);
                    break;
                case GridGrayId:
                    a = new Color(0.55f, 0.55f, 0.55f);
                    b = new Color(0.35f, 0.35f, 0.35f);
                    break;
                default:
                    a = new Color(0.45f, 0.65f, 0.80f);
                    b = new Color(0.28f, 0.42f, 0.55f);
                    break;
            }

            texture = new Texture2D(GridTextureSize, GridTextureSize, TextureFormat.RGBA32, false)
            {
                name = $"BlockoutBrush/{id}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };

            var pixels = new Color32[GridTextureSize * GridTextureSize];
            for (int y = 0; y < GridTextureSize; y++)
            {
                for (int x = 0; x < GridTextureSize; x++)
                {
                    bool cell = ((x / GridCellSize) + (y / GridCellSize)) % 2 == 0;
                    bool line = x % GridCellSize == 0 || y % GridCellSize == 0;
                    var c = cell ? a : b;
                    if (line)
                        c = Color.Lerp(c, Color.black, 0.5f);
                    pixels[y * GridTextureSize + x] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            _devTextures[id] = texture;
            return texture;
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
