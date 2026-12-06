using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Text;
var log = new StringBuilder();

const float xMax = 42.4f;
const float xMin = 20.0f;
float width = xMax - xMin;
float cx = (xMin + xMax) * 0.5f;

var deck = GameObject.Find("Deck_East");
deck.transform.position = new Vector3(cx, 8.75f, 3f);
deck.transform.localScale = new Vector3(width, 0.5f, 108f);
log.AppendLine("deck " + deck.transform.position.ToString("F1") + " w=" + width);

var snow = GameObject.Find("Deck_East_Snow");
snow.transform.position = new Vector3(cx, 9.06f, 3f);
snow.transform.localScale = new Vector3(width, 0.12f, 108f);

int j = 0;
for (int i = 0; i < 40; i++)
{
    var t = GameObject.Find("Joist_E_" + i);
    if (t == null) break;
    var s = t.transform.localScale;
    float ratio = width / 86f;
    t.transform.position = new Vector3(cx, t.transform.position.y, t.transform.position.z);
    t.transform.localScale = new Vector3(s.x, s.y, s.z * ratio);
    j++;
}
log.AppendLine("joists trimmed " + j);

// end fascia at the new deck edge
var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var fascia = GameObject.Find("Fascia_East_End");
if (fascia == null)
{
    fascia = GameObject.CreatePrimitive(PrimitiveType.Cube);
    fascia.name = "Fascia_East_End";
    var parent = GameObject.Find("Workshop_Structure");
    fascia.transform.SetParent(parent.transform, true);
    var col = fascia.GetComponent<Collider>();
    if (col != null) Object.DestroyImmediate(col);
}
fascia.transform.position = new Vector3(xMax, 8.35f, 3f);
fascia.transform.rotation = Quaternion.identity;
fascia.transform.localScale = new Vector3(0.55f, 0.65f, 108f);
if (mat != null) fascia.GetComponent<MeshRenderer>().sharedMaterial = mat;

EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
"east deck trimmed: " + log.ToString()
