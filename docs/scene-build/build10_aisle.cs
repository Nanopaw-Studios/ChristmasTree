using UnityEngine;
using UnityEditor;

var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Workshop/Mat_WorkshopTimber.mat");
var snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageWindow.mat");

var root = GameObject.Find("Workshop_Aisle");
if (root == null) root = new GameObject("Workshop_Aisle");
var R = root.transform;

GameObject Box(string name, Vector3 c, Vector3 s, Material m, bool collider)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(R, false);
    go.transform.position = c;
    go.transform.localScale = s;
    go.GetComponent<MeshRenderer>().sharedMaterial = m;
    go.isStatic = true;
    if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
    return go;
}

// shelving runs along the west wall
int run = 0;
for (float z = -30f; z <= 34f; z += 16f)
{
    Box("WallShelf_" + run, new Vector3(-43.2f, 1.15f, z), new Vector3(0.5f, 2.3f, 14f), timber, true);
    for (int i = 0; i < 3; i++)
        Box("WallShelfPlank_" + run + "_" + i, new Vector3(-42.9f, 0.42f + i * 0.62f, z), new Vector3(0.75f, 0.08f, 13.6f), timber, false);
    Box("WallShelfSnow_" + run, new Vector3(-43.2f, 2.36f, z), new Vector3(0.62f, 0.1f, 14f), snow, false);
    // clutter on the shelves
    for (int i = 0; i < 4; i++)
    {
        float cz = z - 5.5f + i * 3.6f;
        float cy = 0.62f + (i % 2) * 0.62f;
        Box("ShelfBox_" + run + "_" + i, new Vector3(-42.7f, cy + 0.22f, cz), new Vector3(0.55f, 0.44f, 0.7f), i % 3 == 0 ? snow : timber, false);
    }
    run++;
}

// floor crates + a lamp between the aisle shelves and the nave
Vector3[] aisleCrates = { new Vector3(-39f, 0f, -26f), new Vector3(-36.5f, 0f, 12f), new Vector3(-40f, 0f, 20f) };
int ci = 0;
foreach (var p in aisleCrates)
{
    Box("AisleCrate_" + ci, p + Vector3.up * 0.6f, new Vector3(1.2f, 1.2f, 1.2f), timber, true);
    Box("AisleCrateSnow_" + ci, p + Vector3.up * 1.25f, new Vector3(1.26f, 0.12f, 1.26f), snow, false);
    ci++;
}
// a workbench against the wall
Box("AisleBench", new Vector3(-41.5f, 0.9f, -12f), new Vector3(1.2f, 0.12f, 4.2f), timber, true);
foreach (var off in new[] { new Vector3(0f, 0f, -1.7f), new Vector3(0f, 0f, 1.7f) })
{
    Box("AisleBenchLeg", new Vector3(-41.5f, 0.44f, -12f) + off, new Vector3(0.9f, 0.88f, 0.16f), timber, false);
}
// hanging lamp over the bench
Box("AisleBenchLamp", new Vector3(-41.5f, 3.2f, -12f), new Vector3(0.42f, 0.5f, 0.42f), glow, false);
var lgo = new GameObject("AisleBenchLight");
lgo.transform.SetParent(R, false);
lgo.transform.position = new Vector3(-41.5f, 3.1f, -12f);
var l = lgo.AddComponent<Light>();
l.type = LightType.Point;
l.range = 12f;
l.intensity = 120f;
l.color = new Color(1f, 0.75f, 0.46f);
l.shadows = LightShadows.None;

// east aisle: a short shelving run near the nursery gate
Box("EastShelf_A", new Vector3(24f, 1.1f, -18f), new Vector3(0.5f, 2.2f, 10f), timber, true);
Box("EastShelfSnow_A", new Vector3(24f, 2.26f, -18f), new Vector3(0.62f, 0.1f, 10f), snow, false);
Box("EastCrate_A", new Vector3(27f, 0.6f, -16f), new Vector3(1.2f, 1.2f, 1.2f), timber, true);
Box("EastCrateSnow_A", new Vector3(27f, 1.25f, -16f), new Vector3(1.26f, 0.12f, 1.26f), snow, false);

Debug.Log("[Workshop] aisle dressing: children=" + R.childCount);
"aisle ok: " + R.childCount
