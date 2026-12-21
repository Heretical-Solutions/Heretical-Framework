using System.Collections.Generic;
using System.Text;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.IK.Unity.EditorTools
{
	/// <summary>
	/// Adds the fourth solver column (CCD) to the Tentacles playground on
	/// Development scene 2, duplicating the FABRIK rig of each comparison
	/// row and swapping in a CCD solver. Menu: Heretical/IK/Add CCD
	/// Tentacles (Development scene 2).
	/// </summary>
	public static class TentacleCcdDuplicates
	{
		// Target column X for the CCD variants.
		private const float CCD_COLUMN_X = 8f;

		[MenuItem("Tools/Heretical Solutions/IK/Add CCD Tentacles (Development scene 2)")]
		public static void Run()
		{
			var log = new StringBuilder();

			var allTransforms = Object.FindObjectsByType<Transform>(
				FindObjectsInactive.Include,
				FindObjectsSortMode.None);

			// Find FABRIK tentacle roots (they define each comparison row).
			var fabrikRoots = new List<Transform>();

			foreach (var tr in allTransforms)
			{
				if (tr == null || !tr.name.StartsWith("Tentacle"))
				{
					continue;
				}

				if (tr.parent != null && tr.parent.name.StartsWith("Tentacle"))
				{
					continue; // only roots
				}

				if (!tr.name.Contains("FABRIK"))
				{
					continue;
				}

				fabrikRoots.Add(tr);
			}

			int created = 0;

			foreach (var source in fabrikRoots)
			{
				string ccdName = source.name.Replace("FABRIK", "CCD");

				// Skip if it already exists (idempotent).
				bool exists = false;

				foreach (var tr in allTransforms)
				{
					if (tr != null && tr.name == ccdName)
					{
						exists = true;
						log.AppendLine($"exists: {ccdName}");

						break;
					}
				}

				if (exists)
				{
					continue;
				}

				// Duplicate the whole rig.
				var clone = Object.Instantiate(source.gameObject);

				clone.name = ccdName;

				clone.transform.SetParent(source.parent, false);

				clone.transform.position = new Vector3(
					CCD_COLUMN_X,
					source.position.y,
					source.position.z);

				// Swap the solver component for CCD.
				var oldSolver =
					clone.GetComponent<AIKSolverComponent>();

				bool was2D = oldSolver is IKChain2DComponent;

				// Preserve wiring.
				var jointsField = typeof(AIKSolverComponent).GetField(
					"joints",
					System.Reflection.BindingFlags.NonPublic
					| System.Reflection.BindingFlags.Instance);

				var joints = jointsField.GetValue(oldSolver);

				var targetField = typeof(AIKSolverComponent).GetField(
					"target",
					System.Reflection.BindingFlags.NonPublic
					| System.Reflection.BindingFlags.Instance);

				var target = targetField.GetValue(oldSolver);

				Object.DestroyImmediate(oldSolver);

				AIKSolverComponent ccd;

				if (was2D)
				{
					var c2d = clone.AddComponent<IKChain2DComponent>();

					SetPrivate(c2d, "solverType", EIKSolver2D.Ccd);

					ccd = c2d;
				}
				else
				{
					ccd = clone.AddComponent<CcdSolverComponent>();
				}

				SetPrivate(ccd, "joints", joints);
				SetPrivate(ccd, "autoCollect", false);
				SetPrivate(ccd, "target", target);
				SetPrivate(ccd, "driveMode", EIKDriveMode.LateUpdate);
				SetPrivate(ccd, "readTransforms", true);
				SetPrivate(ccd, "writeTransforms", true);
				SetPrivate(ccd, "weight", 1f);

				// Keep it inactive like the rest of the playground.
				clone.SetActive(false);

				created++;

				log.AppendLine(
					$"created: {ccdName} ({(was2D ? "2D" : "3D")})");
			}

			if (created > 0)
			{
				UnityEditor.SceneManagement.EditorSceneManager
					.MarkSceneDirty(
						UnityEngine.SceneManagement.SceneManager
							.GetActiveScene());
			}

			log.AppendLine($"\nCreated {created} CCD tentacles.");

			Debug.Log(log.ToString());
		}

		private static void SetPrivate(
			object target,
			string fieldName,
			object value)
		{
			var type = target.GetType();

			while (type != null)
			{
				var field = type.GetField(
					fieldName,
					System.Reflection.BindingFlags.NonPublic
					| System.Reflection.BindingFlags.Instance);

				if (field != null)
				{
					field.SetValue(target, value);

					return;
				}

				type = type.BaseType;
			}

			Debug.LogWarning(
				$"Field '{fieldName}' not found on {target.GetType().Name}");
		}
	}
}
