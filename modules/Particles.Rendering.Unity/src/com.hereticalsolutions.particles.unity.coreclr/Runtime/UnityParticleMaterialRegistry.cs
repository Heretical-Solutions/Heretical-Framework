using UnityEngine;

namespace HereticalSolutions.Particles.Rendering.Unity
{
	/// <summary>
	/// Unity material/texture registry: resolves the engine-agnostic handles in the
	/// renderer settings into real Unity <see cref="Material"/>/<see cref="Texture"/>.
	/// Slot-based; slot 0 is always a default unlit material. This is the seam between
	/// the engine-agnostic handles in settings and Unity assets.
	/// </summary>
	public sealed class UnityParticleMaterialRegistry : IParticleMeshProvider
	{
		private readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
		private readonly System.Collections.Generic.List<Texture> textures = new System.Collections.Generic.List<Texture>();
		private readonly System.Collections.Generic.List<Mesh> meshes = new System.Collections.Generic.List<Mesh>();
		private readonly System.Collections.Generic.List<UnityParticleMeshSource> meshSources = new System.Collections.Generic.List<UnityParticleMeshSource>();

		public UnityParticleMaterialRegistry()
		{
			// Slot 0: default particle material (Unlit/Transparent, soft falloff not
			// required — a plain alpha-blended unlit quad).
			materials.Add(CreateDefaultMaterial());
			textures.Add(null);
		}

		private static Material CreateDefaultMaterial()
		{
			// Prefer a render-pipeline-appropriate, vertex-colored, double-sided unlit
			// material. The CPU-expand driver feeds per-particle colors through the mesh's
			// vertex color stream, so the shader MUST multiply by vertex color or every
			// particle renders white. The material must also match the active pipeline:
			// a Built-in shader under URP (or vice versa) does not receive the correct
			// matrices/keywords and typically renders as flat white.
			Shader shader = FindVertexColorParticleShader();

			if (shader == null)
				shader = Shader.Find("Unlit/Transparent"); // last-resort built-in fallback

			var material = new Material(shader) { name = "Particles.Default" };

			ConfigureParticleMaterial(material);

			return material;
		}

		/// <summary>
		/// Resolve a shader that (a) works in the active render pipeline, (b) multiplies by
		/// vertex color, and (c) renders both faces. Falls back gracefully when the active
		/// pipeline's particle shader is unavailable.
		/// </summary>
		private static Shader FindVertexColorParticleShader()
		{
			bool srpActive = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;

			string[] candidates = srpActive
				? new[]
				{
					"Universal Render Pipeline/Particles/Unlit",
					"Universal Render Pipeline/Unlit",
					"Sprites/Default",
				}
				: new[]
				{
					"Particles/Standard Unlit",
					"Legacy Shaders/Particles/Alpha Blended",
					"Unlit/Transparent",
					"Sprites/Default",
				};

			for (int i = 0; i < candidates.Length; i++)
			{
				var shader = Shader.Find(candidates[i]);
				if (shader != null)
					return shader;
			}

			return null;
		}

		/// <summary>
		/// Put the material into a double-sided, alpha-blended, vertex-colored state.
		/// Property names differ between Built-in and URP shaders, so each is set only
		/// when present.
		/// </summary>
		private static void ConfigureParticleMaterial(Material material)
		{
			if (material == null)
				return;

			// Double-sided: a billboard basis can be mirrored/rotated per particle, so
			// back-face culling would drop valid quads. Also disable depth-write so
			// alpha-blended particles composite correctly.
			if (material.HasProperty("_Cull"))
				material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
			if (material.HasProperty("_ZWrite"))
				material.SetInt("_ZWrite", 0);

			// Base tint stays white so each particle's vertex color shows through.
			if (material.HasProperty("_BaseColor"))
				material.SetColor("_BaseColor", Color.white);
			if (material.HasProperty("_Color"))
				material.SetColor("_Color", Color.white);
			if (material.HasProperty("_TintColor"))
				material.SetColor("_TintColor", new Color(1f, 1f, 1f, 1f));

			// URP surface/blend state (transparent, straight alpha blend).
			if (material.HasProperty("_Surface"))
				material.SetFloat("_Surface", 1f); // transparent
			if (material.HasProperty("_Blend"))
				material.SetFloat("_Blend", 0f);   // alpha blend
			if (material.HasProperty("_AlphaClip"))
				material.SetFloat("_AlphaClip", 0f);
			if (material.HasProperty("_BlendOp"))
				material.SetFloat("_BlendOp", (float)UnityEngine.Rendering.BlendOp.Add);

			var srcAlpha = (float)UnityEngine.Rendering.BlendMode.SrcAlpha;
			var oneMinusSrcAlpha = (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;

			if (material.HasProperty("_SrcBlend"))
				material.SetFloat("_SrcBlend", srcAlpha);
			if (material.HasProperty("_DstBlend"))
				material.SetFloat("_DstBlend", oneMinusSrcAlpha);
			if (material.HasProperty("_SrcBlendAlpha"))
				material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
			if (material.HasProperty("_DstBlendAlpha"))
				material.SetFloat("_DstBlendAlpha", oneMinusSrcAlpha);

			// URP keys off these keywords for the transparent pass. Straight alpha blend
			// (SrcAlpha / OneMinusSrcAlpha), not premultiply.
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			material.DisableKeyword("_ALPHABLEND_ON");
			material.DisableKeyword("_ALPHAPREMULTIPLY_ON");

			material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
		}

		/// <summary>Register a material, returning its handle.</summary>
		public int RegisterMaterial(Material material)
		{
			materials.Add(material);
			return materials.Count - 1;
		}

		/// <summary>Register a texture, returning its handle.</summary>
		public int RegisterTexture(Texture texture)
		{
			textures.Add(texture);
			return textures.Count - 1;
		}

		/// <summary>Resolve a material handle (falls back to slot 0).</summary>
		public Material ResolveMaterial(int handle)
		{
			if (handle < 0 || handle >= materials.Count)
				return materials[0];
			return materials[handle];
		}

		/// <summary>Resolve a texture handle (null when unset).</summary>
		public Texture ResolveTexture(int handle)
		{
			if (handle < 0 || handle >= textures.Count)
				return null;
			return textures[handle];
		}

		/// <summary>Register a mesh for mesh-mode rendering, returning its handle.</summary>
		public int RegisterMesh(Mesh mesh)
		{
			meshes.Add(mesh);
			meshSources.Add(mesh != null ? new UnityParticleMeshSource(mesh) : null);
			return meshes.Count - 1;
		}

		/// <summary>Resolve a mesh handle to the raw Unity mesh (null when unset).</summary>
		public Mesh ResolveMesh(int handle)
		{
			if (handle < 0 || handle >= meshes.Count)
				return null;
			return meshes[handle];
		}

		/// <summary>IParticleMeshProvider: resolve a mesh handle to a readable source.</summary>
		public IParticleMeshSource GetMesh(int meshHandle)
		{
			if (meshHandle < 0 || meshHandle >= meshSources.Count)
				return null;
			return meshSources[meshHandle];
		}
	}

	/// <summary>
	/// Wraps a Unity <see cref="Mesh"/> as an engine-agnostic <see cref="IParticleMeshSource"/>.
	/// Caches the vertex/index data on construction (read once; mesh assumed static during
	/// rendering).
	/// </summary>
	public sealed class UnityParticleMeshSource : IParticleMeshSource
	{
		private readonly System.Numerics.Vector3[] vertices;
		private readonly int[] indices;

		public UnityParticleMeshSource(Mesh mesh)
		{
			var unityVerts = mesh.vertices;
			vertices = new System.Numerics.Vector3[unityVerts.Length];
			for (int i = 0; i < unityVerts.Length; i++)
				vertices[i] = new System.Numerics.Vector3(unityVerts[i].x, unityVerts[i].y, unityVerts[i].z);

			indices = mesh.triangles;
		}

		public System.ReadOnlySpan<System.Numerics.Vector3> Vertices
		{
			get { return vertices; }
		}

		public System.ReadOnlySpan<int> Indices
		{
			get { return indices; }
		}
	}
}
