using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity.EditorTools
{
	/// <summary>
	/// Mesh baking: save any procedural component's generated mesh as an
	/// asset. Plus GameObject creation menu entries.
	/// </summary>
	public static class MeshBakingEditor
	{
		[MenuItem("GameObject/Heretical/Procedural/Primitive", false, 10)]
		private static void CreatePrimitive(MenuCommand command)
		{
			CreateObject<ProceduralPrimitiveComponent>(command, "Procedural Primitive");
		}

		[MenuItem("GameObject/Heretical/Procedural/Spline Sweep", false, 10)]
		private static void CreateSweep(MenuCommand command)
		{
			CreateObject<SplineSweepComponent>(command, "Spline Sweep");
		}

		[MenuItem("GameObject/Heretical/Procedural/Ribbon", false, 10)]
		private static void CreateRibbon(MenuCommand command)
		{
			CreateObject<RibbonComponent>(command, "Ribbon");
		}

		[MenuItem("GameObject/Heretical/Procedural/Spline Deform", false, 10)]
		private static void CreateDeform(MenuCommand command)
		{
			CreateObject<SplineDeformComponent>(command, "Spline Deform");
		}

		[MenuItem("GameObject/Heretical/Procedural/Lattice", false, 10)]
		private static void CreateLattice(MenuCommand command)
		{
			var go = new GameObject("Lattice");
			GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
			Undo.RegisterCreatedObjectUndo(go, "Create Lattice");
			go.AddComponent<LatticeComponent>();
			Selection.activeObject = go;
		}

		private static void CreateObject<T>(MenuCommand command, string name)
			where T : Component
		{
			var go = new GameObject(name);
			GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
			Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
			go.AddComponent<MeshRenderer>();
			go.AddComponent<T>();
			Selection.activeObject = go;
		}

		[MenuItem("CONTEXT/ProceduralMeshComponent/Save Mesh As Asset...")]
		private static void SaveMeshAsAsset(MenuCommand command)
		{
			var component = (ProceduralMeshComponent)command.context;

			if (component.LastGenerated == null)
			{
				Debug.LogWarning("No generated mesh to save. Regenerate first.");

				return;
			}

			string path = EditorUtility.SaveFilePanelInProject(
				"Save Mesh As Asset",
				component.gameObject.name + ".asset",
				"asset",
			 "Choose where to save the mesh asset.");

			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			var mesh = MeshDataConverter.ToUnityMesh(
				component.LastGenerated,
				component.gameObject.name);

			AssetDatabase.CreateAsset(mesh, path);
			AssetDatabase.SaveAssets();

			Debug.Log($"Mesh saved to {path}");
		}
	}
}
