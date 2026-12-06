using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
var names = new[] { "Pendant_Shade_4", "Pendant_Cord_4", "Pendant_Bulb_4", "Pendant_Light_4", "Pendant_4" };
int moved = 0;
foreach (var n in names)
{
    var g = GameObject.Find(n);
    if (g == null) continue;
    var p = g.transform.position;
    g.transform.position = new Vector3(p.x, p.y, -8.4f);
    moved++;
}
EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
"pendant parts moved " + moved
