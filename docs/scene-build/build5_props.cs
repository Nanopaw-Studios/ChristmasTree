using UnityEngine;
using UnityEditor;

var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinWood.mat");
var snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageWindow.mat");
var red = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_QuartersLockBarrier.mat");
var holo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_GhostHologram.mat");
var rope = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_FairyWire.mat");

var root = GameObject.Find("Workshop_Props");
if (root == null) root = new GameObject("Workshop_Props");
Undo.RegisterCreatedObjectUndo(root, "Workshop props");
var R = root.transform;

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
GameObject Cyl(string name, Vector3 center, Vector3 size, Material mat, bool collider, float yaw = 0f)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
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
GameObject Bar(string name, Vector3 a, Vector3 b, float w, float h, Material mat, bool collider = false)
{
    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
    go.name = name;
    go.transform.SetParent(R, false);
    var d = b - a;
    go.transform.position = (a + b) * 0.5f;
    go.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
    go.transform.localScale = new Vector3(w, h, d.magnitude);
    go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    go.isStatic = true;
    if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
    return go;
}

// ================= A. stage stairs (approach from +X) =================
for (int i = 0; i < 8; i++)
{
    float x = 6.6f + i * 0.9f;
    float y = 0.31f + i * 0.62f;
    Box("StageStep_" + i, new Vector3(x, y, 0f), new Vector3(0.95f, 0.62f, 3.4f), timber, true);
}
Box("StageLanding", new Vector3(6.2f, 4.9f, 0f), new Vector3(1.6f, 0.16f, 3.4f), timber, false);
Bar("StageRail_A", new Vector3(6.6f, 5.6f, -1.7f), new Vector3(13.4f, 1.0f, -1.7f), 0.12f, 0.12f, iron);
Bar("StageRail_B", new Vector3(6.6f, 5.6f, 1.7f), new Vector3(13.4f, 1.0f, 1.7f), 0.12f, 0.12f, iron);

// ================= B. supply bay: pallets, snow-capped crates =================
Vector3[] crateSpots = {
    new Vector3(-16f, 0f, -6f), new Vector3(-13.5f, 0f, -3f), new Vector3(14.5f, 0f, -6f),
    new Vector3(17f, 0f, -3.5f), new Vector3(-18f, 0f, -12f), new Vector3(18f, 0f, -12f),
    new Vector3(-4f, 0f, -19f), new Vector3(9f, 0f, -19.5f)
};
int crateIdx = 0;
foreach (var p in crateSpots)
{
    Box("Pallet_" + crateIdx, p + Vector3.up * 0.09f, new Vector3(2.1f, 0.18f, 2.1f), timber, false);
    Cyl("SupplyCrate_" + crateIdx, p + Vector3.up * 0.72f, new Vector3(1.35f, 0.62f, 1.35f), timber, true, 45f);
    Cyl("SupplyCrate_" + crateIdx + "_snow", p + Vector3.up * 1.38f, new Vector3(1.32f, 0.10f, 1.32f), snow, false, 45f);
    crateIdx++;
}
// stacked second row
Box("CrateStack_A", new Vector3(-16f, 1.9f, -6f), new Vector3(1.25f, 1.15f, 1.25f), timber, true, 12f);
Box("CrateStack_A_snow", new Vector3(-16f, 2.53f, -6f), new Vector3(1.3f, 0.14f, 1.3f), snow, false, 12f);
Box("CrateStack_B", new Vector3(14.5f, 1.8f, -6f), new Vector3(1.15f, 0.95f, 1.15f), timber, true, -8f);
Box("CrateStack_B_snow", new Vector3(14.5f, 2.34f, -6f), new Vector3(1.2f, 0.14f, 1.2f), snow, false, -8f);

// rope stanchions around the supply bay
for (int i = 0; i < 6; i++)
{
    float x = -20f + i * 8f;
    Cyl("Stanchion_" + i, new Vector3(x, 0.55f, -21f), new Vector3(0.16f, 0.55f, 0.16f), iron, true);
    Cyl("StanchionCap_" + i, new Vector3(x, 1.16f, -21f), new Vector3(0.24f, 0.1f, 0.24f), iron, false);
    if (i > 0)
        Bar("Rope_" + i, new Vector3(x - 8f, 1.05f, -21f), new Vector3(x, 1.05f, -21f), 0.05f, 0.05f, rope);
}

// ================= C. spine: plank runner + lamp posts =================
Vector3 a = new Vector3(-8f, 0f, -15f);
Vector3 b = new Vector3(-2f, 0f, -5f);
int planks = 9;
for (int i = 0; i < planks; i++)
{
    float t = (i + 0.5f) / planks;
    Vector3 p = Vector3.Lerp(a, b, t);
    Box("SpinePlank_" + i, new Vector3(p.x, 0.07f, p.z), new Vector3(4.6f, 0.14f, 1.1f), timber, false, 33f);
}
for (int i = 0; i < 4; i++)
{
    float t = i / 3f;
    Vector3 p = Vector3.Lerp(new Vector3(-9f, 0f, -16f), new Vector3(0f, 0f, -4f), t);
    p += new Vector3(-3.2f, 0f, 0f);
    Cyl("LampPost_" + i, p + Vector3.up * 1.5f, new Vector3(0.16f, 1.5f, 0.16f), iron, true);
    Box("LampHead_" + i, p + Vector3.up * 3.15f, new Vector3(0.55f, 0.55f, 0.55f), glow, false, 45f);
    Box("LampCap_" + i, p + Vector3.up * 3.5f, new Vector3(0.7f, 0.12f, 0.7f), iron, false);
    var lgo = new GameObject("SpineLampLight_" + i);
    lgo.transform.SetParent(R, false);
    lgo.transform.position = p + Vector3.up * 3.0f;
    var l = lgo.AddComponent<Light>();
    l.type = LightType.Point;
    l.range = 14f;
    l.intensity = 95f;
    l.color = new Color(1f, 0.72f, 0.42f);
    l.shadows = LightShadows.None;
}

// ================= D. scaffold towers =================
Vector3[] scaffoldSpots = {
    new Vector3(13.5f, 0f, 7.5f), new Vector3(-11.5f, 0f, 10.5f), new Vector3(-4.5f, 0f, -14.5f)
};
int tower = 0;
foreach (var s in scaffoldSpots)
{
    float w = 3.2f, h = 8.4f;
    for (int i = 0; i < 4; i++)
    {
        float dx = (i == 0 || i == 3) ? -w * 0.5f : w * 0.5f;
        float dz = (i < 2) ? -w * 0.5f : w * 0.5f;
        Bar("Scaffold_" + tower + "_pole" + i, s + new Vector3(dx, 0f, dz), s + new Vector3(dx, h, dz), 0.16f, 0.16f, timber, true);
    }
    for (int level = 1; level <= 2; level++)
    {
        float y = level * 3.0f;
        Box("Scaffold_" + tower + "_deck" + level, s + new Vector3(0f, y, 0f), new Vector3(w, 0.16f, w), timber, false);
        Box("Scaffold_" + tower + "_toe" + level, s + new Vector3(0f, y + 0.12f, w * 0.48f), new Vector3(w, 0.18f, 0.14f), red, false);
        Bar("Scaffold_" + tower + "_x" + level + "a", s + new Vector3(-w * 0.5f, y - 3f, -w * 0.5f), s + new Vector3(w * 0.5f, y, -w * 0.5f), 0.1f, 0.1f, timber);
        Bar("Scaffold_" + tower + "_x" + level + "b", s + new Vector3(w * 0.5f, y - 3f, -w * 0.5f), s + new Vector3(-w * 0.5f, y, -w * 0.5f), 0.1f, 0.1f, timber);
    }
    Box("Scaffold_" + tower + "_snow", s + new Vector3(0f, 8.5f, 0f), new Vector3(w + 0.2f, 0.12f, w + 0.2f), snow, false);
    tower++;
}

// ================= E. shear-leg crane over the log =================
Vector3 foot = new Vector3(-13f, 0f, 8f);
Vector3 apex = new Vector3(-5f, 13.5f, 8f);
Bar("CraneLeg_A", foot + new Vector3(0f, 0f, -3f), apex, 0.32f, 0.32f, timber, true);
Bar("CraneLeg_B", foot + new Vector3(0f, 0f, 3f), apex, 0.32f, 0.32f, timber, true);
Bar("CraneCross", foot + new Vector3(0f, 5f, -2.1f), foot + new Vector3(0f, 5f, 2.1f), 0.18f, 0.18f, timber);
Bar("CraneBackstay", foot + new Vector3(0f, 0f, 0f), apex + new Vector3(-2.4f, -1.2f, 0f), 0.22f, 0.22f, timber);
Bar("CraneCable", apex + new Vector3(0f, -0.1f, 0f), new Vector3(3.5f, 6.5f, 8f), 0.06f, 0.06f, iron);
Box("CraneHookBlock", new Vector3(3.5f, 6.1f, 8f), new Vector3(0.5f, 0.7f, 0.5f), iron, false);
Box("CraneBanner", new Vector3(-9f, 10.5f, 8f), new Vector3(2.6f, 1.1f, 0.06f), red, false);

// ================= F. player-scale clutter =================
Vector3[] barrelSpots = { new Vector3(-9f, 0f, -8f), new Vector3(-9.9f, 0f, -9.2f), new Vector3(11f, 0f, -3.5f), new Vector3(-19f, 0f, 3f), new Vector3(12.5f, 0f, 12f) };
for (int i = 0; i < barrelSpots.Length; i++)
{
    Cyl("Barrel_" + i, barrelSpots[i] + Vector3.up * 0.55f, new Vector3(0.62f, 0.55f, 0.62f), timber, true);
    Cyl("BarrelBand_" + i, barrelSpots[i] + Vector3.up * 0.55f, new Vector3(0.65f, 0.06f, 0.65f), iron, false);
    Cyl("BarrelSnow_" + i, barrelSpots[i] + Vector3.up * 1.13f, new Vector3(0.6f, 0.05f, 0.6f), snow, false);
}
// sawhorses
Vector3[] sawSpots = { new Vector3(-7f, 0f, -3f), new Vector3(-8.2f, 0f, -1.6f), new Vector3(10.5f, 0f, 2.5f) };
int saw = 0;
foreach (var s in sawSpots)
{
    Box("SawhorseTop_" + saw, s + Vector3.up * 0.9f, new Vector3(2.2f, 0.14f, 0.18f), timber, true, 35f);
    foreach (var off in new[] { new Vector3(-0.85f, 0f, 0f), new Vector3(0.85f, 0f, 0f) })
    {
        Bar("SawhorseLeg_" + saw, s + off + new Vector3(0f, 0f, -0.3f), s + off + new Vector3(0f, 0.85f, 0.3f), 0.1f, 0.1f, timber);
    }
    saw++;
}
// trestle table with a blueprint
Box("TrestleTop", new Vector3(-4.5f, 1.0f, -12f), new Vector3(3.2f, 0.12f, 1.4f), timber, true, -20f);
foreach (var off in new[] { new Vector3(-1.35f, 0f, -0.45f), new Vector3(1.35f, 0f, -0.45f), new Vector3(-1.35f, 0f, 0.45f), new Vector3(1.35f, 0f, 0.45f) })
    Bar("TrestleLeg", new Vector3(-4.5f, 0f, -12f) + off, new Vector3(-4.5f, 1.0f, -12f) + off * 0.75f, 0.12f, 0.12f, timber);
Box("Blueprint", new Vector3(-4.5f, 1.08f, -12f), new Vector3(1.9f, 0.02f, 0.9f), holo, false, -20f);
// plank stacks
Vector3[][] stacks = {
    new[]{ new Vector3(-6f,0.12f,-5f), new Vector3(-6f,0.26f,-5f), new Vector3(-6.05f,0.4f,-5f) },
    new[]{ new Vector3(8f,0.12f,-8f), new Vector3(8.05f,0.26f,-8.05f), new Vector3(8f,0.4f,-8f) },
    new[]{ new Vector3(-15f,0.12f,6f), new Vector3(-15f,0.26f,6.05f) },
    new[]{ new Vector3(14f,0.12f,16f), new Vector3(14.05f,0.26f,16f), new Vector3(14f,0.4f,16.05f) }
};
int stackIdx = 0;
foreach (var st in stacks)
{
    int pi = 0;
    foreach (var p in st)
        Box("PlankStack_" + stackIdx + "_" + pi++, p, new Vector3(3.4f, 0.14f, 0.42f), timber, false, 8f + pi * 3f);
    stackIdx++;
}
// sawn log rounds as steps
Vector3[] rounds = { new Vector3(6.5f, 0f, 24f), new Vector3(7.8f, 0f, 25.5f), new Vector3(6.8f, 0f, 26.8f), new Vector3(9.2f, 0f, 27.5f) };
for (int i = 0; i < rounds.Length; i++)
{
    Cyl("LogRound_" + i, rounds[i] + Vector3.up * 0.35f, new Vector3(1.5f, 0.35f, 1.5f), timber, true, i * 20f);
    Cyl("LogRoundSnow_" + i, rounds[i] + Vector3.up * 0.71f, new Vector3(1.45f, 0.04f, 1.45f), snow, false, i * 20f);
}
// snow drift mounds at post bases
int drift = 0;
for (float z = -48f; z <= 56f; z += 16f)
{
    foreach (float x in new[] { -20f, 20f })
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "SnowDrift_" + drift++;
        g.transform.SetParent(R, false);
        g.transform.position = new Vector3(x, -0.25f, z);
        g.transform.localScale = new Vector3(4.4f, 1.1f, 4.4f);
        g.GetComponent<MeshRenderer>().sharedMaterial = snow;
        g.isStatic = true;
        Object.DestroyImmediate(g.GetComponent<Collider>());
    }
}

// ================= G. clerestory windows on the +Z end wall =================
float[] winX = { -26f, -15f, 15f, 26f };
for (int i = 0; i < winX.Length; i++)
{
    float x = winX[i];
    Box("Window_" + i, new Vector3(x, 19f, 56.6f), new Vector3(7.2f, 11f, 0.3f), glow, false);
    Box("WindowFrame_" + i + "_t", new Vector3(x, 24.7f, 56.45f), new Vector3(7.8f, 0.5f, 0.5f), iron, false);
    Box("WindowFrame_" + i + "_b", new Vector3(x, 13.3f, 56.45f), new Vector3(7.8f, 0.5f, 0.5f), iron, false);
    Box("WindowFrame_" + i + "_l", new Vector3(x - 3.75f, 19f, 56.45f), new Vector3(0.5f, 11.4f, 0.5f), iron, false);
    Box("WindowFrame_" + i + "_r", new Vector3(x + 3.75f, 19f, 56.45f), new Vector3(0.5f, 11.4f, 0.5f), iron, false);
    Box("WindowMullion_" + i, new Vector3(x, 19f, 56.42f), new Vector3(0.22f, 11f, 0.22f), iron, false);
    Box("WindowSill_" + i, new Vector3(x, 12.9f, 55.9f), new Vector3(7.8f, 0.35f, 1.6f), timber, false);
    // warm shaft inward
    var wl = new GameObject("WindowLight_" + i);
    wl.transform.SetParent(R, false);
    wl.transform.position = new Vector3(x, 20f, 55f);
    wl.transform.rotation = Quaternion.LookRotation(new Vector3(x * 0.4f, 0f, 0f) - new Vector3(x, 0f, 55f));
    var l = wl.AddComponent<Light>();
    l.type = LightType.Spot;
    l.intensity = 900f;
    l.range = 45f;
    l.spotAngle = 46f;
    l.color = new Color(1f, 0.80f, 0.58f);
    l.shadows = LightShadows.None;
}

// ================= H. chalk ring around the stage =================
for (int i = 0; i < 28; i++)
{
    float ang = i * Mathf.PI * 2f / 28f;
    float r = 9.6f;
    Box("Chalk_" + i, new Vector3(Mathf.Cos(ang) * r, 0.035f, Mathf.Sin(ang) * r), new Vector3(2.0f, 0.02f, 0.16f), snow, false, -ang * Mathf.Rad2Deg + 90f);
}

// ================= I. shrink + move the countdown board =================
var countdown = GameObject.Find("Countdown");
if (countdown != null)
{
    countdown.transform.localScale = countdown.transform.localScale * 0.25f;
    countdown.transform.position = new Vector3(-34f, 7.5f, 56.2f);
    countdown.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
}

Debug.Log("[Workshop] props built: children=" + R.childCount);
"props ok: " + R.childCount + " objects under Workshop_Props"
