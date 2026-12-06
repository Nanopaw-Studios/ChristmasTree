using UnityEngine;
using UnityEditor;

var roofMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinRoof.mat");
var root = GameObject.Find("Workshop_Structure");
foreach (Transform t in root.transform)
{
    if (t.name.StartsWith("Deck_") && t.name.EndsWith("_Snow")) continue;
    if (t.name.StartsWith("Deck_"))
    {
        var mr = t.GetComponent<MeshRenderer>();
        if (mr != null && roofMat != null) mr.sharedMaterial = roofMat;
    }
}

RenderSettings.ambientIntensity = 0.72f;
RenderSettings.ambientSkyColor = new Color(0.40f, 0.42f, 0.48f);
RenderSettings.ambientEquatorColor = new Color(0.30f, 0.28f, 0.30f);
RenderSettings.ambientGroundColor = new Color(0.20f, 0.18f, 0.18f);
RenderSettings.fogDensity = 0.005f;

// pendants
var lamps = GameObject.Find("Workshop_Lamps");
foreach (Transform t in lamps.transform)
{
    if (!t.name.StartsWith("Pendant_Light_")) continue;
    var l = t.GetComponent<Light>();
    if (l == null) continue;
    l.intensity = 150f;
    l.range = 21f;
    l.color = new Color(1f, 0.80f, 0.52f);
}

void SetL(string n, float intensity, float range, float angle)
{
    var go = GameObject.Find(n);
    if (go == null) return;
    var l = go.GetComponent<Light>();
    if (l == null) return;
    l.intensity = intensity;
    l.range = range;
    if (angle > 0) l.spotAngle = angle;
}
SetL("Key_Tree_A", 2400f, 65f, 68f);
SetL("Rim_Tree_B", 1500f, 50f, 58f);
SetL("Fill_Tree_C", 600f, 45f, 80f);
SetL("Nave_Pool_A", 750f, 30f, 100f);
SetL("Nave_Pool_B", 750f, 30f, 100f);
SetL("Nave_Pool_C", 600f, 30f, 100f);

// board spots: narrow + dimmer so they stop washing 20 m of wall
int boardSpots = 0;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
{
    if (l.type != LightType.Spot) continue;
    if (Mathf.Abs(l.intensity - 700f) > 1f) continue;
    if (l.transform.position.y < 10f) continue;
    l.intensity = 320f;
    l.spotAngle = 55f;
    l.range = 30f;
    boardSpots++;
}

// small accent spots (shop screens, signs) get a bit more punch
int accents = 0;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
{
    if (l.type != LightType.Spot || l.shadows != LightShadows.None) continue;
    if (Mathf.Abs(l.intensity - 8f) > 0.5f) continue;
    l.intensity = 30f;
    l.range = 12f;
    accents++;
}

"rebalanced: boardSpots=" + boardSpots + " accents=" + accents
