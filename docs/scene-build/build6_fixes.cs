using UnityEngine;
using UnityEditor;

// ---- diagnostic: what is tall and thin near the nave centre line? ----
var sb = new System.Text.StringBuilder();
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
{
    var b = r.bounds;
    if (Mathf.Abs(b.center.x) > 5f) continue;
    if (b.size.y < 8f) continue;
    if (b.center.z < -5f || b.center.z > 30f) continue;
    sb.AppendLine(r.name + " @ " + b.center.ToString("F1") + " size " + b.size.ToString("F1") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
}
Debug.Log("[diag] tall objects near centre: " + sb.ToString());

// ---- disable the broken volumetric shaft (renders as a black column) ----
var vlb = GameObject.Find("Tree Light");
if (vlb != null) vlb.SetActive(false);

// ---- pedestal: timber, not black metal ----
var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var snowM = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
var ped = GameObject.Find("Pedastal");
int pedSwaps = 0;
if (ped != null)
{
    foreach (var r in ped.GetComponentsInChildren<Renderer>())
    {
        if (r.sharedMaterial != null && r.sharedMaterial.name == "Mat_Metal 1")
        {
            r.sharedMaterial = timber;
            pedSwaps++;
        }
    }
    // snow blanket on the pedestal top
    var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    top.name = "Pedastal_Snow";
    top.transform.SetParent(ped.transform.parent, false);
    top.transform.position = new Vector3(0f, 4.86f, 0f);
    top.transform.localScale = new Vector3(13.2f, 0.09f, 13.2f);
    top.GetComponent<MeshRenderer>().sharedMaterial = snowM;
    Object.DestroyImmediate(top.GetComponent<Collider>());
    top.isStatic = true;
}

// ---- spawn dressing: the first 5 m must not be empty ----
var propRoot = GameObject.Find("Workshop_Props");
var R = propRoot.transform;
GameObject Box(string name, Vector3 center, Vector3 size, Material mat, bool collider, float yaw = 0f)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(R, false);
    go.transform.position = center;
    go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    go.transform.localScale = size;
    go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    go.isStatic = true;
    if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
    return go;
}
var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var glowM = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageWindow.mat");

// crate stack beside the spawn
Box("SpawnCrate_A", new Vector3(-11.4f, 0.65f, -12.4f), new Vector3(1.3f, 1.3f, 1.3f), timber, true, 8f);
Box("SpawnCrate_B", new Vector3(-11.3f, 1.85f, -12.5f), new Vector3(1.1f, 1.1f, 1.1f), timber, true, -12f);
Box("SpawnCrate_Snow", new Vector3(-11.3f, 2.46f, -12.5f), new Vector3(1.18f, 0.14f, 1.18f), snowM, false, -12f);
Box("SpawnPallet", new Vector3(-11.4f, 0.09f, -12.4f), new Vector3(2.2f, 0.18f, 2.2f), timber, false, 8f);

// leaning planks against the crate
for (int i = 0; i < 3; i++)
{
    var go = Box("SpawnLeaningPlank_" + i, new Vector3(-10f, 1.1f, -13.1f + i * 0.18f), new Vector3(0.28f, 2.6f, 0.1f), timber, false);
    go.transform.rotation = Quaternion.Euler(0f, 0f, -18f);
}

// site noticeboard in the elves' voice
Box("NoticePost", new Vector3(-6.2f, 1.1f, -17.6f), new Vector3(0.16f, 2.2f, 0.16f), timber, true);
Box("NoticeBoard", new Vector3(-6.2f, 2.15f, -17.6f), new Vector3(1.9f, 1.25f, 0.1f), timber, false, 12f);
Box("NoticePaper", new Vector3(-6.2f, 2.15f, -17.53f), new Vector3(1.6f, 0.95f, 0.03f), glowM, false, 12f);

// a couple of lanterns right at the spawn
for (int i = 0; i < 2; i++)
{
    Vector3 p = new Vector3(-12.5f + i * 8.5f, 0f, -17.8f);
    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    post.name = "SpawnLampPost_" + i;
    post.transform.SetParent(R, false);
    post.transform.position = p + Vector3.up * 1.2f;
    post.transform.localScale = new Vector3(0.14f, 1.2f, 0.14f);
    post.GetComponent<MeshRenderer>().sharedMaterial = timber;
    post.isStatic = true;

    var head = Box("SpawnLampHead_" + i, p + Vector3.up * 2.55f, new Vector3(0.5f, 0.55f, 0.5f), glowM, false, 45f);
    var lgo = new GameObject("SpawnLampLight_" + i);
    lgo.transform.SetParent(R, false);
    lgo.transform.position = p + Vector3.up * 2.5f;
    var l = lgo.AddComponent<Light>();
    l.type = LightType.Point;
    l.range = 13f;
    l.intensity = 120f;
    l.color = new Color(1f, 0.70f, 0.40f);
    l.shadows = LightShadows.None;
}

// two extra pendants over the nave so the middle is not a black hole
for (int i = 0; i < 2; i++)
{
    Vector3 p = new Vector3(0f, 7.2f, i == 0 ? -9f : 30f);
    var shade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    shade.name = "NavePendant_" + i;
    shade.transform.SetParent(R, false);
    shade.transform.position = p + Vector3.up * 0.3f;
    shade.transform.localScale = new Vector3(1.5f, 0.16f, 1.5f);
    shade.GetComponent<MeshRenderer>().sharedMaterial = iron;
    Object.DestroyImmediate(shade.GetComponent<Collider>());

    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
    bulb.name = "NavePendantBulb_" + i;
    bulb.transform.SetParent(R, false);
    bulb.transform.position = p;
    bulb.transform.localScale = Vector3.one * 0.5f;
    bulb.GetComponent<MeshRenderer>().sharedMaterial = glowM;
    Object.DestroyImmediate(bulb.GetComponent<Collider>());

    var lgo = new GameObject("NavePendantLight_" + i);
    lgo.transform.SetParent(R, false);
    lgo.transform.position = p;
    var l = lgo.AddComponent<Light>();
    l.type = LightType.Point;
    l.range = 22f;
    l.intensity = 240f;
    l.color = new Color(1f, 0.78f, 0.52f);
    l.shadows = LightShadows.Soft;
}

// ---- newel posts at the bottom of the stage stair so it reads as built ----
for (int i = 0; i < 2; i++)
{
    Box("StairNewel_" + i, new Vector3(13.6f, 0.65f, i == 0 ? -1.9f : 1.9f), new Vector3(0.4f, 1.3f, 0.4f), timber, true);
}

RenderSettings.ambientIntensity = 0.82f;
var key = GameObject.Find("Key_Tree_A");
if (key != null) key.GetComponent<Light>().intensity = 1500f;

"fixes ok: pedestalSwaps=" + pedSwaps + " diag=" + sb.ToString().Length
