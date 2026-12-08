using UnityEngine;
using UnityEditor;

var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Workshop/Mat_WorkshopTimber.mat");
var snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageWindow.mat");

var root = GameObject.Find("Workshop_Zones");
if (root == null) root = new GameObject("Workshop_Zones");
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

// ---------- supply booth around the shop screens ----------
Box("ShopWall_A", new Vector3(-40.5f, 1.7f, -43.2f), new Vector3(7f, 3.4f, 0.35f), timber, true);
Box("ShopWall_B", new Vector3(-40.5f, 1.7f, -50.2f), new Vector3(7f, 3.4f, 0.35f), timber, true);
Box("ShopFascia", new Vector3(-37.2f, 3.35f, -46.7f), new Vector3(0.45f, 0.5f, 7.4f), timber, false);
Box("ShopFasciaSnow", new Vector3(-37.2f, 3.66f, -46.7f), new Vector3(0.6f, 0.12f, 7.4f), snow, false);
Box("ShopCounter", new Vector3(-37.6f, 0.55f, -46.7f), new Vector3(0.85f, 1.1f, 4.8f), timber, true);
Box("ShopCounterTop", new Vector3(-37.6f, 1.15f, -46.7f), new Vector3(1.05f, 0.1f, 5.0f), timber, false);
Box("ShopSign", new Vector3(-37.15f, 4.15f, -46.7f), new Vector3(0.22f, 0.95f, 3.4f), timber, false);
Box("ShopSignFace", new Vector3(-37.03f, 4.15f, -46.7f), new Vector3(0.04f, 0.7f, 2.9f), glow, false);
// booth lanterns
for (int i = 0; i < 2; i++)
{
    float z = i == 0 ? -44.2f : -49.2f;
    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    post.name = "ShopLampPost_" + i;
    post.transform.SetParent(R, false);
    post.transform.position = new Vector3(-38.6f, 1.3f, z);
    post.transform.localScale = new Vector3(0.13f, 1.3f, 0.13f);
    post.GetComponent<MeshRenderer>().sharedMaterial = iron;
    Object.DestroyImmediate(post.GetComponent<Collider>());

    Box("ShopLampHead_" + i, new Vector3(-38.6f, 2.75f, z), new Vector3(0.4f, 0.45f, 0.4f), glow, false);
    var lgo = new GameObject("ShopLampLight_" + i);
    lgo.transform.SetParent(R, false);
    lgo.transform.position = new Vector3(-38.6f, 2.7f, z);
    var l = lgo.AddComponent<Light>();
    l.type = LightType.Point;
    l.range = 11f;
    l.intensity = 110f;
    l.color = new Color(1f, 0.74f, 0.45f);
    l.shadows = LightShadows.None;
}
// a low shelf wall closing the booth sightline into the empty corner
Box("ShopShelf", new Vector3(-41.5f, 0.95f, -52.6f), new Vector3(6f, 1.9f, 0.4f), timber, true);
for (int i = 0; i < 3; i++)
    Box("ShopShelfPlank_" + i, new Vector3(-41.5f, 0.45f + i * 0.6f, -52.65f), new Vector3(5.8f, 0.08f, 0.55f), timber, false);

// ---------- bunk area partition ----------
Box("BunkWall_A", new Vector3(45f, 1.5f, -32.5f), new Vector3(6f, 3f, 0.35f), timber, true);
Box("BunkWall_B", new Vector3(56.5f, 1.5f, -32.5f), new Vector3(11f, 3f, 0.35f), timber, true);
Box("BunkDoorHeader", new Vector3(49.5f, 2.75f, -32.5f), new Vector3(3f, 0.5f, 0.35f), timber, false);
Box("BunkWallSnow_A", new Vector3(45f, 3.05f, -32.5f), new Vector3(6.2f, 0.1f, 0.6f), snow, false);
Box("BunkWallSnow_B", new Vector3(56.5f, 3.05f, -32.5f), new Vector3(11.2f, 0.1f, 0.6f), snow, false);
Box("BunkSign", new Vector3(49.5f, 3.5f, -32.4f), new Vector3(2.4f, 0.7f, 0.14f), glow, false);

Debug.Log("[Workshop] zones built: children=" + R.childCount);
"zones ok: " + R.childCount
