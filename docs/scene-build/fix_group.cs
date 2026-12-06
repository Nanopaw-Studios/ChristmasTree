using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Text;
var log = new StringBuilder();
var root = GameObject.Find("Workshop_Structure").transform;

GameObject group(string n)
{
    var g = GameObject.Find(n);
    if (g == null) { g = new GameObject(n); g.transform.SetParent(root, true); }
    return g;
}
var southG = group("EastGallery_South");
var northG = group("EastGallery_North");

string[] prefixes = { "Deck_East", "Fascia_East", "RailPost_E_", "Rail_E_", "Joist_E_", "Post_E_", "Cap_E_" };
int s = 0, n2 = 0;
var kids = new System.Collections.Generic.List<Transform>();
foreach (Transform t in root) kids.Add(t);
foreach (var t in kids)
{
    if (t.name == "EastGallery_South" || t.name == "EastGallery_North") continue;
    bool match = false;
    foreach (var p in prefixes) if (t.name.StartsWith(p)) { match = true; break; }
    if (!match) continue;
    float z = t.position.z;
    var rs = t.GetComponent<Renderer>();
    if (rs != null) z = rs.bounds.center.z;
    if (z < 8f) { t.SetParent(southG.transform, true); s++; }
    else { t.SetParent(northG.transform, true); n2++; }
}
log.AppendLine("south=" + s + " north=" + n2);

foreach (var dn in new[] { "Deck_East", "Deck_East_B" })
{
    var d = GameObject.Find(dn);
    if (d == null) continue;
    if (d.GetComponent<Collider>() == null) d.AddComponent<BoxCollider>();
}
log.AppendLine("deck colliders added");

EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
"grouped: " + log.ToString()
