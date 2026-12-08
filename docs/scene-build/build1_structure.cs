using UnityEngine;
using UnityEditor;

var root = GameObject.Find("Workshop_Structure");
if (root == null) root = new GameObject("Workshop_Structure");
Undo.RegisterCreatedObjectUndo(root, "Workshop structure");
var R = root.transform;

var timber = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var dark = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var snow = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
if (timber == null || dark == null) throw new System.Exception("missing materials");

GameObject Slab(string name, Vector3 center, Vector3 size, Material mat, bool collider)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(R, false);
    go.transform.position = center;
    go.transform.localScale = size;
    var mr = go.GetComponent<MeshRenderer>();
    mr.sharedMaterial = mat;
    go.isStatic = true;
    if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
    return go;
}

GameObject Beam(string name, Vector3 a, Vector3 b, float w, float h, Material mat)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(R, false);
    var dir = b - a;
    go.transform.position = (a + b) * 0.5f;
    go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
    go.transform.localScale = new Vector3(w, h, dir.magnitude);
    go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    go.isStatic = true;
    Object.DestroyImmediate(go.GetComponent<Collider>());
    return go;
}

// ---- aisles: three decks at 9 m around an open central nave ----
Slab("Deck_West",  new Vector3(-32f, 8.75f,   3f), new Vector3(24f, 0.5f, 108f), timber, false);
Slab("Deck_East",  new Vector3( 63f, 8.75f,   3f), new Vector3(86f, 0.5f, 108f), timber, false);
Slab("Deck_South", new Vector3(  0f, 8.75f, -36.5f), new Vector3(40f, 0.5f,  29f), timber, false);

// snow strip along each deck edge so the timber reads
Slab("Deck_West_Snow",  new Vector3(-32f, 9.06f,   3f), new Vector3(24f, 0.12f, 108f), snow, false);
Slab("Deck_East_Snow",  new Vector3( 63f, 9.06f,   3f), new Vector3(86f, 0.12f, 108f), snow, false);
Slab("Deck_South_Snow", new Vector3(  0f, 9.06f, -36.5f), new Vector3(40f, 0.12f,  29f), snow, false);

// ---- edge beams / fascia ----
Beam("Fascia_West",  new Vector3(-20f, 8.35f, -51f), new Vector3(-20f, 8.35f, 57f), 0.55f, 0.65f, dark);
Beam("Fascia_East",  new Vector3( 20f, 8.35f, -51f), new Vector3( 20f, 8.35f, 57f), 0.55f, 0.65f, dark);
Beam("Fascia_South", new Vector3(-20f, 8.35f, -22f), new Vector3( 20f, 8.35f, -22f), 0.55f, 0.65f, dark);

// ---- support posts along the nave edge ----
int posts = 0;
for (float z = -48f; z <= 56f; z += 8f)
{
    Slab("Post_W_" + posts, new Vector3(-20f, 4.2f, z), new Vector3(0.55f, 8.4f, 0.55f), dark, true);
    Slab("Post_E_" + posts, new Vector3( 20f, 4.2f, z), new Vector3(0.55f, 8.4f, 0.55f), dark, true);
    posts++;
}
for (float x = -16f; x <= 16f; x += 8f)
{
    Slab("Post_S_" + posts, new Vector3(x, 4.2f, -22f), new Vector3(0.55f, 8.4f, 0.55f), dark, true);
    posts++;
}
// capital blocks where posts meet the deck
for (float z = -48f; z <= 56f; z += 8f)
{
    Slab("Cap_W_" + z, new Vector3(-20f, 7.95f, z), new Vector3(1.0f, 0.45f, 1.0f), timber, false);
    Slab("Cap_E_" + z, new Vector3( 20f, 7.95f, z), new Vector3(1.0f, 0.45f, 1.0f), timber, false);
}

// ---- joists under each deck ----
int joists = 0;
for (float z = -49f; z <= 55f; z += 8f)
{
    Beam("Joist_W_" + joists, new Vector3(-44f, 8.35f, z), new Vector3(-20f, 8.35f, z), 0.28f, 0.34f, timber);
    Beam("Joist_E_" + joists, new Vector3( 20f, 8.35f, z), new Vector3(106f, 8.35f, z), 0.28f, 0.34f, timber);
    joists++;
}
for (float x = -18f; x <= 18f; x += 8f)
    Beam("Joist_S_" + x, new Vector3(x, 8.35f, -51f), new Vector3(x, 8.35f, -22f), 0.28f, 0.34f, timber);

// ---- gallery railings on the nave edge ----
for (float z = -48f; z <= 56f; z += 8f)
{
    Slab("RailPost_W_" + z, new Vector3(-19.85f, 9.6f, z), new Vector3(0.16f, 1.2f, 0.16f), dark, false);
    Slab("RailPost_E_" + z, new Vector3( 19.85f, 9.6f, z), new Vector3(0.16f, 1.2f, 0.16f), dark, false);
}
Beam("Rail_W_Top", new Vector3(-19.85f, 10.18f, -51f), new Vector3(-19.85f, 10.18f, 57f), 0.14f, 0.14f, dark);
Beam("Rail_W_Mid", new Vector3(-19.85f, 9.75f, -51f), new Vector3(-19.85f, 9.75f, 57f), 0.1f, 0.1f, dark);
Beam("Rail_E_Top", new Vector3( 19.85f, 10.18f, -51f), new Vector3( 19.85f, 10.18f, 57f), 0.14f, 0.14f, dark);
Beam("Rail_E_Mid", new Vector3( 19.85f, 9.75f, -51f), new Vector3( 19.85f, 9.75f, 57f), 0.1f, 0.1f, dark);
for (float x = -16f; x <= 16f; x += 8f)
    Slab("RailPost_S_" + x, new Vector3(x, 9.6f, -21.85f), new Vector3(0.16f, 1.2f, 0.16f), dark, false);
Beam("Rail_S_Top", new Vector3(-20f, 10.18f, -21.85f), new Vector3(20f, 10.18f, -21.85f), 0.14f, 0.14f, dark);

// ---- heavy transfer trusses across the nave at 18 m, framing the tree ----
for (float z = -18f; z <= 54f; z += 24f)
{
    Beam("NaveTruss_Top_" + z, new Vector3(-24f, 18.6f, z), new Vector3(24f, 18.6f, z), 0.45f, 0.5f, timber);
    Beam("NaveTruss_Bot_" + z, new Vector3(-24f, 17.2f, z), new Vector3(24f, 17.2f, z), 0.35f, 0.4f, timber);
    for (float x = -22f; x <= 22f; x += 4.4f)
        Beam("NaveTrussWeb_" + z + "_" + x, new Vector3(x, 17.2f, z), new Vector3(x + 2.2f, 18.6f, z), 0.16f, 0.2f, timber);
}
// king posts tying the trusses to the aisles
for (float z = -18f; z <= 54f; z += 24f)
{
    Slab("TrussKing_W_" + z, new Vector3(-20f, 13.5f, z), new Vector3(0.3f, 6.6f, 0.3f), timber, false);
    Slab("TrussKing_E_" + z, new Vector3( 20f, 13.5f, z), new Vector3(0.3f, 6.6f, 0.3f), timber, false);
}

Debug.Log("[Workshop] structure built: posts=" + posts + " joists=" + joists + " children=" + R.childCount);
"structure ok: " + R.childCount + " objects"
