using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Text;

var log = new StringBuilder();

// ---------- 1. pedestal: real 0.94 m stage, sitting on the floor ----------
var ped = GameObject.Find("Pedastal");
if (ped != null)
{
    var t = ped.transform;
    var s = t.localScale;
    // local Z is the world-height axis on this object (rotated 270 on X)
    t.localScale = new Vector3(s.x, s.x, s.z * (0.19f / 0.72f));
    var rs = ped.GetComponentsInChildren<Renderer>();
    Bounds b = rs[0].bounds;
    foreach (var r in rs) b.Encapsulate(r.bounds);
    float targetH = 0.94f;
    float factor = targetH / Mathf.Max(0.0001f, b.size.y);
    var s2 = t.localScale;
    t.localScale = new Vector3(s2.x * 0.98f, s2.y * 0.98f, s2.z * factor);
    rs = ped.GetComponentsInChildren<Renderer>();
    b = rs[0].bounds;
    foreach (var r in rs) b.Encapsulate(r.bounds);
    var p = t.position;
    t.position = new Vector3(p.x, p.y - b.min.y, p.z);
    rs = ped.GetComponentsInChildren<Renderer>();
    b = rs[0].bounds;
    foreach (var r in rs) b.Encapsulate(r.bounds);
    log.AppendLine("pedestal bounds " + b.size.ToString("F2") + " minY=" + b.min.y.ToString("F2") + " maxY=" + b.max.y.ToString("F2") + " scale=" + t.localScale.ToString("F1"));
}
var pedSnow = GameObject.Find("Pedastal_Snow");
if (pedSnow != null)
{
    pedSnow.transform.position = new Vector3(0f, 0.98f, 0f);
    pedSnow.transform.localScale = new Vector3(9.5f, 0.08f, 9.5f);
}

// ---------- 2. countdown: upright again ----------
var countdown = GameObject.Find("Countdown");
var panel = GameObject.Find("Panel");
if (countdown != null && panel != null)
{
    countdown.transform.rotation = panel.transform.rotation;
    countdown.transform.position = new Vector3(-34f, 7.6f, 56.2f);
    var rs = countdown.GetComponentsInChildren<Renderer>();
    if (rs.Length > 0)
    {
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        log.AppendLine("countdown bounds " + b.size.ToString("F2") + " panelRot=" + panel.transform.rotation.eulerAngles.ToString("F0"));
    }
}

// ---------- 3. move scaffold tower 2 off Spawn_1 ----------
int moved = 0;
foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
{
    if (!tr.name.StartsWith("Scaffold_2_")) continue;
    tr.position += new Vector3(-8.5f, 0f, -2.5f);
    moved++;
}
log.AppendLine("scaffold moved parts=" + moved);

// ---------- 4. clear the log interior ----------
var hook = GameObject.Find("CraneHookBlock");
if (hook != null) hook.transform.position = new Vector3(6.4f, 4.6f, 8f);
var cable = GameObject.Find("CraneCable");
if (cable != null) cable.transform.position = new Vector3(6.4f, 9.8f, 8f);
foreach (var n in new[] { "NavePendant_1", "NavePendantBulb_1", "NavePendantLight_1" })
{
    var go = GameObject.Find(n);
    if (go != null) go.transform.position = new Vector3(-8f, go.transform.position.y, go.transform.position.z);
}

// ---------- 5. garland clear of the south deck ----------
var garland = GameObject.Find("ProceduralGarland");
if (garland != null && Mathf.Abs(garland.transform.position.z + 50.27f) < 1.5f)
{
    var gp = garland.transform.position;
    garland.transform.position = new Vector3(gp.x, 5.4f, gp.z);
    log.AppendLine("garland lowered");
}

// ---------- 6. lighting settings that actually persist ----------
RenderSettings.ambientMode = AmbientMode.Trilight;
RenderSettings.ambientIntensity = 0.75f;
RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.48f);
RenderSettings.ambientEquatorColor = new Color(0.26f, 0.26f, 0.30f);
RenderSettings.ambientGroundColor = new Color(0.18f, 0.17f, 0.18f);
RenderSettings.fog = false;
RenderSettings.fogDensity = 0f;

// ---------- 7. fewer shadow casters ----------
int noShadow = 0;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
{
    if (l == null) continue;
    if (l.name.StartsWith("Pendant_Light_") || l.name.StartsWith("SpineLampLight_"))
    {
        if (l.shadows != LightShadows.None) { l.shadows = LightShadows.None; noShadow++; }
    }
}
int shadowCasters = 0, totalLights = 0;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
{
    totalLights++;
    if (l.shadows != LightShadows.None) shadowCasters++;
}
log.AppendLine("lights total=" + totalLights + " shadowCasters=" + shadowCasters + " turnedOffShadows=" + noShadow);

// ---------- 8. every URP quality tier ----------
int tiers = 0;
foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
{
    var path = AssetDatabase.GUIDToAssetPath(guid);
    var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
    if (rp == null) continue;
    var so = new SerializedObject(rp);
    var casc = so.FindProperty("m_ShadowCascadeCount");
    var dist = so.FindProperty("m_ShadowDistance");
    if (casc != null) casc.intValue = 4;
    if (dist != null) dist.floatValue = 90f;
    so.ApplyModifiedProperties();
    EditorUtility.SetDirty(rp);
    tiers++;
    log.AppendLine("tier " + path);
}
AssetDatabase.SaveAssets();

// ---------- save the scene ----------
var scene = EditorSceneManager.GetActiveScene();
EditorSceneManager.MarkSceneDirty(scene);
EditorSceneManager.SaveScene(scene);

Debug.Log("[fix] " + log.ToString());
"fixes applied: " + log.ToString()
