using System.Collections.Generic;
using System.Text;

using System.Numerics;

using HereticalSolutions.Math;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.IK.Unity.EditorTools
{
	/// <summary>
	/// One-shot migration of the "Tentacles" playground on Development scene 2
	/// from the legacy IK.Unity components to the IK solver components.
	///
	/// For every GameObject whose name starts with "Tentacle":
	///  - removes the legacy chain component and legacy joint components,
	///  - adds the IKV2 solver component matching the ORIGINAL solver
	///    (FABRIK -> Fabrik, Gradient Descent -> GradientDescent,
	///    Gauss-Seidel -> DampedLeastSquares),
	///  - 2D tentacles use IKChain2DComponent (planar projection + hinge),
	///  - 3D tentacles use the plain solver component (no constraints),
	///  - wires the joint array (the "Segment" children, in order) and the
	///    "IK target" child as the goal.
	///
	/// Menu: Heretical/IK/Migrate Tentacles (Development scene 2).
	/// Dry run available via the LOG_ONLY constant.
	/// </summary>
	public static class TentacleMigration
	{
		private const bool LOG_ONLY = false;

		// Legacy script GUIDs (from the old .meta files).
		private static readonly HashSet<string> LEGACY_CHAIN_GUIDS =
			new HashSet<string>
			{
				"e39723fb13e5b21f2bf353581d9efa7e", // FABRIKChainComponent2D
				"615e3ee9f6b9af533b472b4a51717c26", // GaussSeidelChainComponent2D
				"e460642f027f32741919a6e4176c7fe2", // GradientDescentChainComponent2D
				"6e50ae112abf0ba2baed2537317d995d", // FABRIKChainComponent3D
				"249847c1cf0d0d8a9a31b52d4a0c7356", // GaussSeidelChainComponent3D
				"e27af393729abffd8a0b753ebe673d34", // GradientDescentChainComponent3D
			};

		private static readonly HashSet<string> LEGACY_JOINT_GUIDS =
			new HashSet<string>
			{
				"82384cc141139b51fb47d005920daa73", // IKJointComponent2D
				"370200cfa85d99170bbc5eee3fd851ad", // IKJointComponent3D
			};

		[MenuItem("Tools/Heretical Solutions/IK/Migrate Tentacles (Development scene 2)")]
		public static void Run()
		{
			var log = new StringBuilder();

			var allTransforms = Object.FindObjectsByType<Transform>(
				FindObjectsInactive.Include,
				FindObjectsSortMode.None);

			// Snapshot to a list: mutating components during enumeration is
			// not allowed, and re-running must skip already-migrated roots.
			var tentacleRoots = new List<Transform>();

			foreach (var root in allTransforms)
			{
				if (root == null || !root.name.StartsWith("Tentacle"))
				{
					continue;
				}

				// Skip roots that already have an IK solver component (idempotent).
				if (root.GetComponent<AIKSolverComponent>() != null)
				{
					log.AppendLine($"\n=== {root.name} (already migrated)");

					continue;
				}

				tentacleRoots.Add(root);
			}

			int migrated = 0;

			foreach (var root in tentacleRoots)
			{
				try
				{
					if (MigrateTentacle(root, log))
					{
						migrated++;
					}
				}
				catch (System.Exception ex)
				{
					log.AppendLine(
						$"\n=== {root.name} FAILED: {ex.Message}");
				}
			}

			if (!LOG_ONLY && migrated > 0)
			{
				UnityEditor.SceneManagement.EditorSceneManager
					.MarkSceneDirty(
						UnityEngine.SceneManagement.SceneManager
							.GetActiveScene());
			}

			log.AppendLine($"\nMigrated {migrated} tentacles.");

			Debug.Log(log.ToString());
		}

		private static bool MigrateTentacle(Transform root, StringBuilder log)
		{
			log.AppendLine($"\n=== {root.name}");

			bool is2D = root.name.Contains("2D");

			// Determine the ORIGINAL solver from the legacy chain component.
			string legacySolver = null;

			Component legacyChain = null;

			foreach (var comp in root.GetComponents<Component>())
			{
				string guid = ScriptGuid(comp);

				if (guid != null && LEGACY_CHAIN_GUIDS.Contains(guid))
				{
					legacyChain = comp;

					legacySolver = SolverKindFromName(comp.GetType().Name);

					break;
				}
			}

			if (legacyChain == null)
			{
				log.AppendLine("  no legacy chain component found, skipped");

				return false;
			}

			log.AppendLine($"  is2D={is2D} legacySolver={legacySolver}");

			// Collect joints (Segment children, root-to-tip) BEFORE removing.
			var joints = new List<Transform>();

			foreach (Transform child in root)
			{
				if (child.name == "Segment")
				{
					joints.Add(child);
				}
			}

			// Find the IK target.
			Transform target = null;

			foreach (Transform child in root)
			{
				if (child.name == "IK target")
				{
					target = child;

					break;
				}
			}

			if (joints.Count == 0 || target == null)
			{
				log.AppendLine(
					$"  missing joints ({joints.Count}) or target, skipped");

				return false;
			}

			if (!LOG_ONLY)
			{
				// Remove legacy components (chain first, then joints).
				Object.DestroyImmediate(legacyChain);

				foreach (var joint in joints)
				{
					foreach (var comp in joint.GetComponents<Component>())
					{
						string guid = ScriptGuid(comp);

						if (guid != null && LEGACY_JOINT_GUIDS.Contains(guid))
						{
							Object.DestroyImmediate(comp);
						}
					}
				}

				// Add IK joint components.
				var jointComponents = new List<IKJointComponent>();

				foreach (var joint in joints)
				{
					var jc = joint.gameObject.AddComponent<IKJointComponent>();

					jc.AutoLength = false; // sibling rig: explicit length

					jc.Length = 1f;

					jointComponents.Add(jc);
				}

				// Add the solver component.
				AIKSolverComponent solver = is2D
					? Create2DSolver(root.gameObject, legacySolver)
					: Create3DSolver(root.gameObject, legacySolver);

				// Wire it.
				SetPrivateField(solver, "joints", jointComponents.ToArray());
				SetPrivateField(solver, "autoCollect", false);
				SetPrivateField(solver, "target", target);
				SetPrivateField(solver, "driveMode", EIKDriveMode.LateUpdate);
				SetPrivateField(solver, "readTransforms", true);
				SetPrivateField(solver, "writeTransforms", true);
				SetPrivateField(solver, "weight", 1f);

				log.AppendLine(
					$"  added {solver.GetType().Name} with " +
					$"{jointComponents.Count} joints, target={target.name}");
			}

			return true;
		}

		private static string SolverKindFromName(string typeName)
		{
			if (typeName.Contains("FABRIK"))
			{
				return "FABRIK";
			}

			if (typeName.Contains("GradientDescent"))
			{
				return "GradientDescent";
			}

			if (typeName.Contains("GaussSeidel"))
			{
				return "GaussSeidel";
			}

			return "FABRIK";
		}

		private static AIKSolverComponent Create2DSolver(
			GameObject root,
			string legacySolver)
		{
			var solver = root.AddComponent<IKChain2DComponent>();

			// Map the original solver to the 2D solver type.
			EIKSolver2D type = legacySolver switch
			{
				"GradientDescent" => EIKSolver2D.GradientDescent,
				"GaussSeidel" => EIKSolver2D.DampedLeastSquares,
				_ => EIKSolver2D.Fabrik,
			};

			SetPrivateField(solver, "solverType", type);
			SetPrivateField(solver, "minAngle", -180f);
			SetPrivateField(solver, "maxAngle", 180f);

			// Keep the original iteration budgets.
			SetPrivateField(
				solver,
				"maxIterations",
				legacySolver == "GradientDescent" ? 100 : 20);

			return solver;
		}

		private static AIKSolverComponent Create3DSolver(
			GameObject root,
			string legacySolver)
		{
			switch (legacySolver)
			{
				case "GradientDescent":

					var gd = root.AddComponent<GradientDescentSolverComponent>();

					SetPrivateField(gd, "maxIterations", 100);

					return gd;

				case "GaussSeidel":

					var dls = root.AddComponent<DampedLeastSquaresSolverComponent>();

					SetPrivateField(dls, "maxIterations", 20);

					return dls;

				default:

					var fab = root.AddComponent<FabrikSolverComponent>();

					SetPrivateField(fab, "maxIterations", 10);

					return fab;
			}
		}

		private static string ScriptGuid(Component comp)
		{
			if (comp == null)
			{
				return null;
			}

			var monoScript = MonoScript.FromMonoBehaviour(
				comp as MonoBehaviour);

			if (monoScript == null)
			{
				return null;
			}

			string path = AssetDatabase.GetAssetPath(monoScript);

			return AssetDatabase.AssetPathToGUID(path);
		}

		private static void SetPrivateField(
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
