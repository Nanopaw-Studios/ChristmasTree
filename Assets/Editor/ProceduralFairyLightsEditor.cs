using UnityEditor;
using UnityEngine;

namespace ChristmasTree.Editor
{
    [CustomEditor(typeof(ProceduralFairyLights))]
    public class ProceduralFairyLightsEditor : UnityEditor.Editor
    {
        private int _selectedIndex = -1;

        [MenuItem("GameObject/Christmas Tree/Procedural Fairy Lights", false, 10)]
        private static void CreateProceduralFairyLights(MenuCommand menuCommand)
        {
            CreateInstance(menuCommand, "ProceduralFairyLights", false, true, "Create Procedural Fairy Lights");
        }

        [MenuItem("GameObject/Christmas Tree/Procedural Garland (With Lights)", false, 11)]
        private static void CreateProceduralGarlandWithLights(MenuCommand menuCommand)
        {
            CreateInstance(menuCommand, "ProceduralGarland_Lit", true, true, "Create Procedural Garland (With Lights)");
        }

        [MenuItem("GameObject/Christmas Tree/Procedural Garland (No Lights)", false, 12)]
        private static void CreateProceduralGarlandNoLights(MenuCommand menuCommand)
        {
            CreateInstance(menuCommand, "ProceduralGarland", true, false, "Create Procedural Garland (No Lights)");
        }

        private static void CreateInstance(MenuCommand menuCommand, string objectName, bool garland, bool lights, string undoLabel)
        {
            var go = new GameObject(objectName);
            GameObjectUtility.SetParentAndAlign(go, menuCommand.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, undoLabel);
            var fairy = go.AddComponent<ProceduralFairyLights>();
            fairy.ConfigureMode(garland, lights);
            Selection.activeGameObject = go;
        }

        public override void OnInspectorGUI()
        {
            var lights = (ProceduralFairyLights)target;

            EditorGUILayout.LabelField("Preset Mode", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Fairy Lights Only"))
            {
                Undo.RecordObject(lights, "Set Mode: Fairy Lights Only");
                lights.ConfigureMode(false, true);
                EditorUtility.SetDirty(lights);
            }
            if (GUILayout.Button("Garland + Lights"))
            {
                Undo.RecordObject(lights, "Set Mode: Garland + Lights");
                lights.ConfigureMode(true, true);
                EditorUtility.SetDirty(lights);
            }
            if (GUILayout.Button("Garland Only"))
            {
                Undo.RecordObject(lights, "Set Mode: Garland Only");
                lights.ConfigureMode(true, false);
                EditorUtility.SetDirty(lights);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck())
            {
                lights.Regenerate();
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Point & String Tools", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Point"))
            {
                Undo.RecordObject(lights, "Add Fairy Light Point");
                var pts = lights.ControlPoints;
                Vector3 nextPt = pts.Count >= 2
                    ? pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized * 3f
                    : (pts.Count == 1 ? pts[0] + Vector3.right * 4f : Vector3.zero);
                if (pts.Count >= 2 && (pts[pts.Count - 1] - pts[pts.Count - 2]).sqrMagnitude < 1e-4f)
                    nextPt = pts[pts.Count - 1] + Vector3.right * 3f;
                lights.AddPoint(nextPt);
                _selectedIndex = pts.Count - 1;
                EditorUtility.SetDirty(lights);
            }

            GUI.enabled = lights.PointCount > 2;
            if (GUILayout.Button("Remove Last"))
            {
                Undo.RecordObject(lights, "Remove Last Fairy Light Point");
                var pts = lights.ControlPoints;
                pts.RemoveAt(pts.Count - 1);
                if (_selectedIndex >= pts.Count)
                    _selectedIndex = pts.Count - 1;
                lights.Regenerate();
                EditorUtility.SetDirty(lights);
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reverse Points"))
            {
                Undo.RecordObject(lights, "Reverse Fairy Light Points");
                lights.ControlPoints.Reverse();
                lights.Regenerate();
                EditorUtility.SetDirty(lights);
            }

            if (GUILayout.Button("Randomize Seed"))
            {
                Undo.RecordObject(lights, "Randomize Fairy Light Seed");
                lights.RandomSeed = Random.Range(1, 999999);
                lights.Regenerate();
                EditorUtility.SetDirty(lights);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Regenerate"))
            {
                Undo.RecordObject(lights, "Regenerate Fairy Lights");
                lights.Regenerate();
                EditorUtility.SetDirty(lights);
            }

            if (GUILayout.Button("Clear Generated"))
            {
                Undo.RecordObject(lights, "Clear Generated Fairy Lights");
                lights.ClearGenerated();
                EditorUtility.SetDirty(lights);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void OnSceneGUI()
        {
            var lights = (ProceduralFairyLights)target;
            if (lights == null || lights.ControlPoints == null || lights.PointCount == 0)
                return;

            int count = lights.PointCount;
            if (_selectedIndex >= count)
                _selectedIndex = count - 1;

            // Draw dashed guide lines between control points
            Handles.color = new Color(1f, 0.85f, 0.2f, 0.45f);
            for (int i = 0; i < count - 1; i++)
                Handles.DrawDottedLine(lights.GetWorldPoint(i), lights.GetWorldPoint(i + 1), 4f);

            // Draw clickable handles + labels for each control point
            for (int i = 0; i < count; i++)
            {
                Vector3 wp = lights.GetWorldPoint(i);
                float size = HandleUtility.GetHandleSize(wp) * 0.08f;

                Handles.color = (i == _selectedIndex) ? Color.cyan : Color.yellow;
                if (Handles.Button(wp, Quaternion.identity, size, size * 1.4f, Handles.DotHandleCap))
                {
                    _selectedIndex = i;
                    Repaint();
                }

                Handles.Label(wp + Vector3.up * (size * 2.2f), $"P{i}");
            }

            if (_selectedIndex >= 0 && _selectedIndex < count)
            {
                Vector3 currentWorld = lights.GetWorldPoint(_selectedIndex);
                EditorGUI.BeginChangeCheck();
                Vector3 newWorld = Handles.PositionHandle(currentWorld, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(lights, "Move Fairy Light Point");
                    lights.SetWorldPoint(_selectedIndex, newWorld);
                    lights.Regenerate();
                    EditorUtility.SetDirty(lights);
                }
            }
        }
    }
}
