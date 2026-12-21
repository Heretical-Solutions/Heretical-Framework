using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Procedural box/sphere/capsule meshes for collider-sourced geometry.
	/// Meshes are cached editor-only and never saved to scenes.
	/// </summary>
	internal static class PrimitiveMeshes
	{
		private static Mesh _box;
		private static Mesh _sphere;
		private static Mesh _capsule;

		private static Mesh Box
		{
			get
			{
				if (_box == null)
					_box = CreatePrimitive(PrimitiveType.Cube, "BoxPrimitive");
				return _box;
			}
		}

		private static Mesh Sphere
		{
			get
			{
				if (_sphere == null)
					_sphere = CreatePrimitive(PrimitiveType.Sphere, "SpherePrimitive");
				return _sphere;
			}
		}

		private static Mesh Capsule
		{
			get
			{
				if (_capsule == null)
					_capsule = CreatePrimitive(PrimitiveType.Capsule, "CapsulePrimitive");
				return _capsule;
			}
		}

		private static Mesh CreatePrimitive(PrimitiveType type, string name)
		{
			var go = GameObject.CreatePrimitive(type);
			var collider = go.GetComponent<Collider>();
			if (collider != null)
				Object.DestroyImmediate(collider);

			var mesh = go.GetComponent<MeshFilter>().sharedMesh;
			Object.DestroyImmediate(go);

			var copy = Object.Instantiate(mesh);
			copy.name = name;
			copy.hideFlags = HideFlags.HideAndDontSave;
			return copy;
		}

		/// <summary>
		/// Extracts a collider's geometry as a vertex source in the given space.
		/// Returns false when the collider type is unsupported.
		/// </summary>
		public static bool TryExtractCollider(
			Collider collider,
			int area,
			Matrix4x4 worldToBake,
			out NavmeshVertexSource source)
		{
			source = default;

			if (collider == null || !collider.enabled)
				return false;

			Mesh mesh;
			Matrix4x4 transform;

			if (collider is BoxCollider box)
			{
				mesh = Box;
				transform = collider.transform.localToWorldMatrix
					* Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
			}
			else if (collider is SphereCollider sphere)
			{
				mesh = Sphere;
				float maxScale = Mathf.Max(
					collider.transform.lossyScale.x,
					collider.transform.lossyScale.y,
					collider.transform.lossyScale.z);
				transform = collider.transform.localToWorldMatrix
					* Matrix4x4.TRS(sphere.center, Quaternion.identity, Vector3.one * (sphere.radius * 2f / maxScale * maxScale));
			}
			else if (collider is CapsuleCollider capsule)
			{
				mesh = Capsule;
				Vector3 scale = capsule.direction switch
				{
					0 => new Vector3(capsule.radius * 2f, (capsule.height / 2f) / 2f, capsule.radius * 2f),
					2 => new Vector3(capsule.radius * 2f, capsule.radius * 2f, (capsule.height / 2f) / 2f),
					_ => new Vector3(capsule.radius * 2f, (capsule.height / 2f), capsule.radius * 2f),
				};
				Quaternion rotation = capsule.direction switch
				{
					0 => Quaternion.Euler(0, 0, 90),
					2 => Quaternion.Euler(90, 0, 0),
					_ => Quaternion.identity,
				};
				transform = collider.transform.localToWorldMatrix
					* Matrix4x4.TRS(capsule.center, rotation, scale);
			}
			else if (collider is MeshCollider meshCollider && meshCollider.sharedMesh != null)
			{
				mesh = meshCollider.sharedMesh;
				transform = collider.transform.localToWorldMatrix;
			}
			else
			{
				return false;
			}

			source = ExtractMesh(mesh, transform * (worldToBake), area);
			return true;
		}

		/// <summary>
		/// Extracts a mesh as a vertex source, transformed into bake space.
		/// </summary>
		public static NavmeshVertexSource ExtractMesh(
			Mesh mesh,
			Matrix4x4 transform,
			int area)
		{
			var unityVerts = mesh.vertices;
			var unityTris = mesh.triangles;

			var vertices = new System.Numerics.Vector3[unityVerts.Length];
			for (int i = 0; i < unityVerts.Length; i++)
			{
				var world = transform.MultiplyPoint3x4(unityVerts[i]);
				vertices[i] = new System.Numerics.Vector3(world.x, world.y, world.z);
			}

			return new NavmeshVertexSource
			{
				Vertices = vertices,
				Triangles = (int[])unityTris.Clone(),
				Area = area,
			};
		}
	}
}
