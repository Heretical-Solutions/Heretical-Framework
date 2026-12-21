using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity.EditorTools
{
	/// <summary>
	/// Scene editor for <see cref="LatticeComponent"/>: per-handle position
	/// editing with Undo.
	/// </summary>
	[CustomEditor(typeof(LatticeComponent))]
	public class LatticeComponentEditor : Editor
	{
		private void OnSceneGUI()
		{
			var lattice = (LatticeComponent)target;

			var (rx, ry, rz) = lattice.Resolution;

			Handles.color = new Color(0.5f, 0.8f, 1f, 0.9f);

			for (int x = 0; x < rx; x++)
			for (int y = 0; y < ry; y++)
			for (int z = 0; z < rz; z++)
			{
				Vector3 worldPos = lattice.GetHandleWorldPosition(x, y, z);

				EditorGUI.BeginChangeCheck();

				Vector3 newWorldPos = Handles.PositionHandle(
					worldPos,
					Quaternion.identity);

				if (EditorGUI.EndChangeCheck())
				{
					Undo.RecordObject(lattice, "Move Lattice Handle");

					// Offset = new local handle pos − rest local pos.
					Vector3 newLocal = lattice.transform
						.InverseTransformPoint(newWorldPos);

					Vector3 restLocal = GetRestLocal(lattice, x, y, z);

					lattice.SetHandleOffset(x, y, z, newLocal - restLocal);

					EditorUtility.SetDirty(lattice);
				}
			}
		}

		private Vector3 GetRestLocal(LatticeComponent lattice, int x, int y, int z)
		{
			var (rx, ry, rz) = lattice.Resolution;
			var size = lattice.Size;

			return new Vector3(
				-size.x / 2f + (x / (float)(rx - 1)) * size.x,
				-size.y / 2f + (y / (float)(ry - 1)) * size.y,
				-size.z / 2f + (z / (float)(rz - 1)) * size.z);
		}
	}
}
