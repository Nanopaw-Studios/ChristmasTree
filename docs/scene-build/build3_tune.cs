using UnityEngine;
using UnityEditor;

// Iterate on a fully realtime look; a bake can be re-run at the end.
var ls = Lightmapping.lightingSettings;
if (ls != null)
{
    ls.bakedGI = false;
    EditorUtility.SetDirty(ls);
}

var key = GameObject.Find("Key_Tree_A");
if (key != null)
{
    var l = key.GetComponent<Light>();
    l.intensity = 1300f;
    l.color = new Color(1f, 0.90f, 0.76f);
    l.spotAngle = 70f;
    l.range = 60f;
}
var rim = GameObject.Find("Rim_Tree_B");
if (rim != null)
{
    var l = rim.GetComponent<Light>();
    l.intensity = 900f;
    l.color = new Color(0.55f, 0.68f, 1f);
}
// soft front fill so the trunk is never a silhouette
var fillGo = new GameObject("Fill_Tree_C");
fillGo.transform.position = new Vector3(12f, 6f, -18f);
fillGo.transform.rotation = Quaternion.LookRotation((new Vector3(0f, 8f, 0f) - fillGo.transform.position).normalized);
var fill = fillGo.AddComponent<Light>();
fill.type = LightType.Spot;
fill.range = 45f;
fill.spotAngle = 75f;
fill.intensity = 260f;
fill.color = new Color(1f, 0.95f, 0.88f);
fill.shadows = LightShadows.None;

"tuned: bakedGI=" + (ls != null ? ls.bakedGI.ToString() : "null")
