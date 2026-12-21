#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity.Editor
{
    [CustomEditor(typeof(JoltColliderComponent))]
    public class JoltColliderComponentEditor : UnityEditor.Editor
    {
        private SerializedProperty shapeTypeProp;
        private SerializedProperty boxHalfExtentProp;
        private SerializedProperty sphereRadiusProp;
        private SerializedProperty capsuleHalfHeightProp;
        private SerializedProperty capsuleRadiusProp;
        private SerializedProperty capsuleAxisProp;
        private SerializedProperty cylinderHalfHeightProp;
        private SerializedProperty cylinderRadiusProp;
        private SerializedProperty sourceMeshProp;

        private void OnEnable()
        {
            shapeTypeProp = serializedObject.FindProperty("shapeType");
            boxHalfExtentProp = serializedObject.FindProperty("boxHalfExtent");
            sphereRadiusProp = serializedObject.FindProperty("sphereRadius");
            capsuleHalfHeightProp = serializedObject.FindProperty("capsuleHalfHeight");
            capsuleRadiusProp = serializedObject.FindProperty("capsuleRadius");
            capsuleAxisProp = serializedObject.FindProperty("capsuleAxis");
            cylinderHalfHeightProp = serializedObject.FindProperty("cylinderHalfHeight");
            cylinderRadiusProp = serializedObject.FindProperty("cylinderRadius");
            sourceMeshProp = serializedObject.FindProperty("sourceMesh");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(shapeTypeProp);

            var shapeType = (JoltColliderShapeType)shapeTypeProp.enumValueIndex;

            switch (shapeType)
            {
                case JoltColliderShapeType.Box:
                    EditorGUILayout.PropertyField(boxHalfExtentProp);
                    break;

                case JoltColliderShapeType.Sphere:
                    EditorGUILayout.PropertyField(sphereRadiusProp);
                    break;

                case JoltColliderShapeType.Capsule:
                    EditorGUILayout.PropertyField(capsuleHalfHeightProp);
                    EditorGUILayout.PropertyField(capsuleRadiusProp);
                    EditorGUILayout.PropertyField(capsuleAxisProp);
                    break;

                case JoltColliderShapeType.Cylinder:
                    EditorGUILayout.PropertyField(cylinderHalfHeightProp);
                    EditorGUILayout.PropertyField(cylinderRadiusProp);
                    break;

                case JoltColliderShapeType.Mesh:
                    EditorGUILayout.PropertyField(sourceMeshProp);
                    break;
            }

            serializedObject.ApplyModifiedProperties();

            if (GUILayout.Button("Recreate Shape"))
            {
                var component = (JoltColliderComponent)target;
                component.CreateShape();
                EditorUtility.SetDirty(component);
            }
        }

        private void OnSceneGUI()
        {
            var component = (JoltColliderComponent)target;
            if (!component.enabled)
                return;

            var shapeData = component.ShapeData;
            if (shapeData == null)
                return;

            Handles.color = Color.green;
            JoltHandleDrawer.DrawShape(component.transform, shapeData, component.CurrentShapeType);
        }
    }
}
#endif
