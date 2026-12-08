using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Text;
var log = new StringBuilder();
Transform FindNearest(string prefix, float z)
{
    Transform best = null; float bd = 999f;
    foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
    {
        if (!t.name.StartsWith(prefix)) continue;
        float d = Mathf.Abs(t.position.z - z);
        if (d < bd) { bd = d; best = t; }
    }
    return best;
}
int made = 0;
foreach (var prefix in new[] { "Post_E_", "Cap_E_", "RailPost_E_" })
{
    var src = FindNearest(prefix, -8f);
    if (src == null) { log.AppendLine("missing " + prefix); continue; }
    foreach (var z in new[] { -3f, 19f })
    {
        var g = Object.Instantiate(src.gameObject, src.parent);
        g.name = prefix + "End" + (z < 0 ? "A" : "B");
        var p = src.position;
        g.transform.position = new Vector3(p.x, p.y, z);
        made++;
    }
    log.AppendLine(prefix + " ok");
}
EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
"end posts made " + made + " | " + log.ToString()
