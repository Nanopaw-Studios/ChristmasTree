using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Text;
var log = new StringBuilder();
var root = GameObject.Find("Workshop_Structure");

const float x0 = 20f, x1 = 42.4f, notchZ0 = -3f, notchZ1 = 19f, zMin = -51f, zMax = 57f;
float cx = (x0 + x1) * 0.5f, w = x1 - x0;
var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var snowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");

GameObject Slab(string name, Vector3 c, Vector3 s, Material m)
{
    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
    g.name = name;
    g.transform.SetParent(root.transform, true);
    g.transform.position = c;
    g.transform.localScale = s;
    var col = g.GetComponent<Collider>();
    if (col != null) Object.DestroyImmediate(col);
    if (m != null) g.GetComponent<MeshRenderer>().sharedMaterial = m;
    return g;
}

// --- decks: split around the bay ---
var deck = GameObject.Find("Deck_East");
deck.transform.position = new Vector3(cx, 8.75f, (zMin + notchZ0) * 0.5f);
deck.transform.localScale = new Vector3(w, 0.5f, notchZ0 - zMin);
Slab("Deck_East_B", new Vector3(cx, 8.75f, (notchZ1 + zMax) * 0.5f), new Vector3(w, 0.5f, zMax - notchZ1), timber);

var dsnow = GameObject.Find("Deck_East_Snow");
dsnow.transform.position = new Vector3(cx, 9.06f, (zMin + notchZ0) * 0.5f);
dsnow.transform.localScale = new Vector3(w, 0.12f, notchZ0 - zMin);
Slab("Deck_East_Snow_B", new Vector3(cx, 9.06f, (notchZ1 + zMax) * 0.5f), new Vector3(w, 0.12f, zMax - notchZ1), snowMat);

// --- long beams at x0 and x1: split in two ---
void Split(string name, float x, float y, float ww, float hh, Material m)
{
    var go = GameObject.Find(name);
    if (go == null) return;
    var t = go.transform;
    var s = t.localScale;
    float len = s.z;
    float ratioA = (notchZ0 - zMin) / (zMax - zMin);
    float ratioB = (zMax - notchZ1) / (zMax - zMin);
    t.position = new Vector3(x, y, (zMin + notchZ0) * 0.5f);
    t.localScale = new Vector3(s.x, s.y, len * ratioA);
    var b = Object.Instantiate(go, root.transform);
    b.name = name + "_B";
    b.transform.position = new Vector3(x, y, (notchZ1 + zMax) * 0.5f);
    b.transform.localScale = new Vector3(s.x, s.y, len * ratioB);
    b.transform.rotation = t.rotation;
    if (m != null) b.GetComponent<MeshRenderer>().sharedMaterial = m;
}
Split("Fascia_East", x0, 8.35f, 0.55f, 0.65f, dark);
Split("Fascia_East_End", x1, 8.35f, 0.55f, 0.65f, dark);
Split("Rail_E_Top", x0, 10.2f, 0.12f, 0.12f, dark);
Split("Rail_E_Mid", x0, 9.75f, 0.1f, 0.1f, dark);

// --- end fascias across the two new ends ---
Slab("Fascia_East_EndA", new Vector3(cx, 8.35f, notchZ0), new Vector3(w, 0.65f, 0.55f), dark);
Slab("Fascia_East_EndB", new Vector3(cx, 8.35f, notchZ1), new Vector3(w, 0.65f, 0.55f), dark);

// --- remove structure that stood inside the bay ---
int removed = 0;
foreach (var n in new[] { "Post_E_6", "Post_E_7", "Post_E_8", "Cap_E_0", "Cap_E_8", "Cap_E_16",
                          "RailPost_E_0", "RailPost_E_8", "RailPost_E_16",
                          "Joist_E_6", "Joist_E_7", "Joist_E_8" })
{
    var go = GameObject.Find(n);
    if (go == null) continue;
    Object.DestroyImmediate(go);
    removed++;
}
log.AppendLine("removed in-bay parts " + removed);

// --- a crate and its snow cap sat in the opening ---
foreach (var n in new[] { "DeckCrate_7", "DeckCrateSnow_7" })
{
    var go = GameObject.Find(n);
    if (go == null) continue;
    go.transform.position = new Vector3(go.transform.position.x, go.transform.position.y, 24f);
}
log.AppendLine("crate moved");

EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
"notch done: " + log.ToString()
