using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageWindow.mat");

var root = GameObject.Find("Workshop_Structure");
var R = root.transform;

// posts and caps read as timber, fascia stays dark
int swapped = 0;
foreach (Transform t in R)
{
    var n = t.name;
    if (n.StartsWith("Post_") || n.StartsWith("Cap_") || n.StartsWith("Rail") || n.StartsWith("TrussKing"))
    {
        var mr = t.GetComponent<MeshRenderer>();
        if (mr != null) { mr.sharedMaterial = timber; swapped++; }
    }
}
foreach (Transform t in R)
{
    if (!t.name.StartsWith("Post_")) continue;
    var mr = t.GetComponent<MeshRenderer>();
    if (mr != null && mr.sharedMaterial == dark) mr.sharedMaterial = timber;
}

// ---------- ambient ----------
RenderSettings.ambientIntensity = 0.45f;
RenderSettings.ambientSkyColor = new Color(0.30f, 0.34f, 0.44f);
RenderSettings.ambientEquatorColor = new Color(0.24f, 0.24f, 0.30f);
RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.17f);

// ---------- disable the six oversized ceiling fixtures, keep their spans ----------
var pendants = new System.Collections.Generic.List<Vector3>();
for (int i = 5; i <= 10; i++)
{
    var go = GameObject.Find("Light (" + i + ")");
    if (go == null) continue;
    pendants.Add(go.transform.position);
    go.SetActive(false);
}

// ---------- small pendant lamp + spot under each aisle bay ----------
var lampsRoot = GameObject.Find("Workshop_Lamps");
if (lampsRoot == null) lampsRoot = new GameObject("Workshop_Lamps");
int lampCount = 0;
foreach (var p in pendants)
{
    var pos = new Vector3(p.x, 8.2f, p.z);

    var shade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    shade.name = "Pendant_Shade_" + lampCount;
    shade.transform.SetParent(lampsRoot.transform, false);
    shade.transform.position = pos + Vector3.up * 0.25f;
    shade.transform.localScale = new Vector3(1.1f, 0.12f, 1.1f);
    Object.DestroyImmediate(shade.GetComponent<Collider>());
    shade.GetComponent<MeshRenderer>().sharedMaterial = dark;

    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
    bulb.name = "Pendant_Bulb_" + lampCount;
    bulb.transform.SetParent(lampsRoot.transform, false);
    bulb.transform.position = pos + Vector3.up * 0.05f;
    bulb.transform.localScale = Vector3.one * 0.45f;
    Object.DestroyImmediate(bulb.GetComponent<Collider>());
    bulb.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

    var cord = GameObject.CreatePrimitive(PrimitiveType.Cube);
    cord.name = "Pendant_Cord_" + lampCount;
    cord.transform.SetParent(lampsRoot.transform, false);
    cord.transform.position = new Vector3(pos.x, 8.7f, pos.z);
    cord.transform.localScale = new Vector3(0.06f, 1.0f, 0.06f);
    Object.DestroyImmediate(cord.GetComponent<Collider>());
    cord.GetComponent<MeshRenderer>().sharedMaterial = dark;

    var lgo = new GameObject("Pendant_Light_" + lampCount);
    lgo.transform.SetParent(lampsRoot.transform, false);
    lgo.transform.position = pos;
    var l = lgo.AddComponent<Light>();
    l.type = LightType.Point;
    l.range = 17f;
    l.intensity = 26f;
    l.color = new Color(1f, 0.80f, 0.55f);
    l.shadows = LightShadows.Soft;
    l.shadowStrength = 0.85f;
    lampCount++;
}

// ---------- nave lighting ----------
GameObject NaveSpot(string name, Vector3 pos, Vector3 target, float intensity, float range, float angle, Color color, LightShadows shadows)
{
    var go = new GameObject(name);
    go.transform.SetParent(lampsRoot.transform, false);
    go.transform.position = pos;
    go.transform.rotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);
    var l = go.AddComponent<Light>();
    l.type = LightType.Spot;
    l.range = range;
    l.spotAngle = angle;
    l.intensity = intensity;
    l.color = color;
    l.shadows = shadows;
    l.shadowStrength = 0.9f;
    return go;
}

var warm = new Color(1f, 0.84f, 0.62f);
var cool = new Color(0.62f, 0.74f, 1f);
Vector3 treeBase = new Vector3(0f, 0f, 0f);

// key on the hero, from the aisle side, high
NaveSpot("Key_Tree_A", new Vector3(-14f, 21f, -16f), new Vector3(0f, 11f, 0f), 2600f, 55f, 62f, warm, LightShadows.Soft);
// cool rim from behind the tree
NaveSpot("Rim_Tree_B", new Vector3(9f, 17f, 20f), new Vector3(0f, 14f, 0f), 1500f, 45f, 55f, cool, LightShadows.Soft);
// nave pools so the open volume is not black between the pendants
NaveSpot("Nave_Pool_A", new Vector3(0f, 11f, -16f), new Vector3(0f, 0f, -16f), 220f, 26f, 95f, warm, LightShadows.Soft);
NaveSpot("Nave_Pool_B", new Vector3(0f, 11f, 14f), new Vector3(0f, 0f, 14f), 220f, 26f, 95f, warm, LightShadows.Soft);
NaveSpot("Nave_Pool_C", new Vector3(0f, 11f, 44f), new Vector3(0f, 0f, 44f), 180f, 26f, 95f, warm, LightShadows.Soft);

// ---------- tame the existing lights ----------
int touched = 0, noShadow = 0;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
{
    if (l.transform.IsChildOf(lampsRoot.transform)) continue;
    if (l.name == "FastSky_Sun" || l.gameObject.name == "FastSky_Sun") continue;
    if (l.type == LightType.Point && l.gameObject.name.StartsWith("TreeLight")) continue;

    if (l.type == LightType.Spot && Mathf.Abs(l.intensity - 8f) < 0.01f)
    {
        l.shadows = LightShadows.None;
        noShadow++;
        continue;
    }
    if (l.type == LightType.Spot && l.intensity > 1400f && l.transform.position.y < 20f)
    {
        l.intensity = 700f;
        touched++;
        continue;
    }
    if (l.type == LightType.Spot && l.intensity > 700f && l.intensity < 900f && l.transform.position.y > 25f)
    {
        l.intensity = 400f;
        touched++;
    }
}

// ---------- URP: cascade + shadow distance for an interior ----------
var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
if (rp != null)
{
    var so = new SerializedObject(rp);
    var casc = so.FindProperty("m_ShadowCascadeCount");
    var dist = so.FindProperty("m_ShadowDistance");
    if (casc != null) casc.intValue = 4;
    if (dist != null) dist.floatValue = 70f;
    so.ApplyModifiedProperties();
    EditorUtility.SetDirty(rp);
}

RenderSettings.fog = true;
RenderSettings.fogMode = FogMode.ExponentialSquared;
RenderSettings.fogDensity = 0.0032f;
RenderSettings.fogColor = new Color(0.10f, 0.11f, 0.16f);

Debug.Log("[Workshop] lights: pendants=" + lampCount + " swappedMats=" + swapped + " tamed=" + touched + " noShadow=" + noShadow + " rp=" + (rp != null));
"lighting ok: pendants=" + lampCount + " tamed=" + touched + " noShadow=" + noShadow
