using UnityEngine;
using UnityEditor;
using System.IO;

// ---------- new weathered-timber material ----------
Directory.CreateDirectory("Assets/Materials/Workshop");
var baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var path = "Assets/Materials/Workshop/Mat_WorkshopTimber.mat";
var timber = AssetDatabase.LoadAssetAtPath<Material>(path);
if (timber == null)
{
    timber = new Material(baseMat);
    timber.name = "Mat_WorkshopTimber";
    AssetDatabase.CreateAsset(timber, path);
}
timber.SetColor("_BaseColor", new Color(0.42f, 0.36f, 0.30f));
if (timber.HasProperty("_TriplanarScale")) timber.SetFloat("_TriplanarScale", 0.34f);
if (timber.HasProperty("_Smoothness")) timber.SetFloat("_Smoothness", 0.12f);
if (timber.HasProperty("_TopBlend")) timber.SetFloat("_TopBlend", 0f);
EditorUtility.SetDirty(timber);
AssetDatabase.SaveAssets();

int repainted = 0;
foreach (var name in new[] { "Workshop_Structure", "Workshop_Props" })
{
    var rootGo = GameObject.Find(name);
    if (rootGo == null) continue;
    foreach (var r in rootGo.GetComponentsInChildren<MeshRenderer>(true))
    {
        var m = r.sharedMaterial;
        if (m == null) continue;
        if (m.name == "Mat_CabinWood" || m.name == "Mat 1")
        {
            r.sharedMaterial = timber;
            repainted++;
        }
    }
}
// pedestal body too
var ped = GameObject.Find("Pedastal");
if (ped != null)
    foreach (var r in ped.GetComponentsInChildren<MeshRenderer>())
        if (r.sharedMaterial != null && r.sharedMaterial.name == "Mat_WorkshopTimber") repainted++;

// ---------- pedestal: giant drum -> shallow stage ----------
if (ped != null)
{
    var t = ped.transform;
    var s = t.localScale;
    t.localScale = new Vector3(s.x * 0.72f, s.y * 0.19f, s.z * 0.72f);
}
var pedSnow = GameObject.Find("Pedastal_Snow");
if (pedSnow != null)
{
    pedSnow.transform.position = new Vector3(0f, 1.02f, 0f);
    pedSnow.transform.localScale = new Vector3(9.7f, 0.10f, 9.7f);
}

// ---------- rebuild the stair for a 0.94 m stage ----------
foreach (var n in new[] { "StageStep_0","StageStep_1","StageStep_2","StageStep_3","StageStep_4","StageStep_5","StageStep_6","StageStep_7","StageLanding","StageRail_A","StageRail_B","StairNewel_0","StairNewel_1" })
{
    var go = GameObject.Find(n);
    if (go != null) Object.DestroyImmediate(go);
}
var propRoot = GameObject.Find("Workshop_Props");
GameObject Step(string name, Vector3 c, Vector3 s)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(propRoot.transform, false);
    go.transform.position = c;
    go.transform.localScale = s;
    go.GetComponent<MeshRenderer>().sharedMaterial = timber;
    go.isStatic = true;
    return go;
}
Step("StageStep_0", new Vector3(6.35f, 0.16f, 0f), new Vector3(1.3f, 0.32f, 3.6f));
Step("StageStep_1", new Vector3(5.55f, 0.47f, 0f), new Vector3(1.1f, 0.30f, 3.6f));
Step("StageStep_2", new Vector3(4.85f, 0.78f, 0f), new Vector3(1.1f, 0.32f, 3.6f));
// timber edge trim around the stage lip so it reads as a built stage, not a disc
for (int i = 0; i < 24; i++)
{
    float a = i * Mathf.PI * 2f / 24f;
    float r = 4.72f;
    var b = Step("StageTrim_" + i, new Vector3(Mathf.Cos(a) * r, 0.98f, Mathf.Sin(a) * r), new Vector3(1.4f, 0.16f, 0.16f));
    b.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
}

// ---------- less orange ----------
RenderSettings.ambientIntensity = 0.75f;
RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.48f);
RenderSettings.ambientEquatorColor = new Color(0.26f, 0.26f, 0.30f);
RenderSettings.ambientGroundColor = new Color(0.18f, 0.17f, 0.18f);
var key = GameObject.Find("Key_Tree_A");
if (key != null)
{
    var l = key.GetComponent<Light>();
    l.intensity = 1200f;
    l.color = new Color(1f, 0.93f, 0.84f);
}
var fill = GameObject.Find("Fill_Tree_C");
if (fill != null) fill.GetComponent<Light>().color = new Color(0.92f, 0.94f, 1f);

"fix2 ok: repainted=" + repainted + " timber=" + (timber != null)
