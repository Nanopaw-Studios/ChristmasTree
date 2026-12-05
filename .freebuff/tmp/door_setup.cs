using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChristmasTree;

var sb = new StringBuilder();
var sc = EditorSceneManager.GetActiveScene();

var old = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "WarehouseDoor_Textured");
if (old == null) { sb.AppendLine("OLD DOOR MISSING — aborting"); }
else
{
    var oldA = old.transform.Find("Door");
    var oldB = old.transform.Find("Door2");

    Bounds W(Transform t1)
    {
        var mf = t1.GetComponent<MeshFilter>();
        var b = mf.sharedMesh.bounds;
        var mn = t1.TransformPoint(b.min); var mx = t1.TransformPoint(b.max);
        var bb = new Bounds(mn, Vector3.zero); bb.Encapsulate(mn); bb.Encapsulate(mx);
        return bb;
    }

    var beforeA = W(oldA);
    var beforeB = W(oldB);
    sb.AppendLine("before A=" + beforeA.min.ToString("0.000") + ".." + beforeA.max.ToString("0.000"));
    sb.AppendLine("before B=" + beforeB.min.ToString("0.000") + ".." + beforeB.max.ToString("0.000"));

    // hinge line sits on the hall face of the gate, at the outer jamb of each leaf
    float hingeX = Mathf.Min(beforeA.min.x, beforeB.min.x);
    Vector3 hingeAPos = new Vector3(hingeX, 0f, beforeA.min.z);
    Vector3 hingeBPos = new Vector3(hingeX, 0f, beforeB.max.z);

    GameObject MakeHinge(string goName, Vector3 worldPos)
    {
        var go = new GameObject(goName);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }

    var rig = new GameObject("WarehouseDoor");
    var hingeA = MakeHinge("Hinge_A", hingeAPos);
    var hingeB = MakeHinge("Hinge_B", hingeBPos);
    hingeA.transform.SetParent(rig.transform, true);
    hingeB.transform.SetParent(rig.transform, true);

    GameObject MakeLeaf(string goName, Transform source, Transform hinge)
    {
        Matrix4x4 m = source.localToWorldMatrix;
        Matrix4x4.Decompose(m, out Vector3 pos, out Quaternion rot, out Vector3 scale);

        var go = new GameObject(goName);
        go.transform.SetParent(hinge, false);
        go.transform.localPosition = pos - hinge.position;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;

        var srcFilter = source.GetComponent<MeshFilter>();
        var srcRenderer = source.GetComponent<MeshRenderer>();

        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = srcFilter.sharedMesh;

        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = srcRenderer.sharedMaterials;
        renderer.shadowCastingMode = srcRenderer.shadowCastingMode;
        renderer.receiveShadows = srcRenderer.receiveShadows;

        var box = go.AddComponent<BoxCollider>();
        box.center = srcFilter.sharedMesh.bounds.center;
        box.size = srcFilter.sharedMesh.bounds.size;

        return go;
    }

    var leafA = MakeLeaf("Leaf_A", oldA, hingeA.transform);
    var leafB = MakeLeaf("Leaf_B", oldB, hingeB.transform);

    // warm light inside the archway, revealed as the gate swings wide
    var lightGo = new GameObject("DoorSpill");
    lightGo.transform.SetParent(rig.transform, false);
    lightGo.transform.position = new Vector3(hingeX + 2.4f, 8.5f, 8f);
    lightGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
    var light = lightGo.AddComponent<Light>();
    light.type = LightType.Spot;
    light.color = new Color(1f, 0.86f, 0.68f);
    light.range = 42f;
    light.spotAngle = 95f;
    light.innerSpotAngle = 42f;
    light.intensity = 0f;
    light.shadows = LightShadows.Soft;
    light.shadowStrength = 0.82f;
    light.renderMode = LightRenderMode.Auto;

    var door = rig.AddComponent<WarehouseDoor>();
    var so = new SerializedObject(door);
    so.FindProperty("hingeA").objectReferenceValue = hingeA.transform;
    so.FindProperty("hingeB").objectReferenceValue = hingeB.transform;
    so.FindProperty("doorCentre").vector3Value = new Vector3(hingeX + 1.2f, 6.4f, 8f);
    so.FindProperty("interiorLight").objectReferenceValue = light;
    so.FindProperty("openAngle").floatValue = 100f;
    so.FindProperty("openRadius").floatValue = 9f;
    so.FindProperty("closeRadius").floatValue = 15f;
    so.ApplyModifiedPropertiesWithoutUndo();

    UnityEngine.Object.DestroyImmediate(old);

    var afterA = W(leafA.transform);
    var afterB = W(leafB.transform);
    sb.AppendLine("after  A=" + afterA.min.ToString("0.000") + ".." + afterA.max.ToString("0.000"));
    sb.AppendLine("after  B=" + afterB.min.ToString("0.000") + ".." + afterB.max.ToString("0.000"));
    sb.AppendLine("deltaA=" + (afterA.center - beforeA.center).magnitude.ToString("0.0000")
        + " deltaB=" + (afterB.center - beforeB.center).magnitude.ToString("0.0000"));
    sb.AppendLine("hinges: A=" + hingeAPos + " B=" + hingeBPos);

    sb.AppendLine("--- clearance x 26..42, z -8..24 ---");
    foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
    {
        var b = r.bounds;
        if (b.max.x < 26f || b.min.x > 42f) continue;
        if (b.max.z < -8f || b.min.z > 24f) continue;
        if (b.size.magnitude < 0.2f) continue;
        sb.AppendLine("  " + r.name + " min=" + b.min.ToString("0.0") + " max=" + b.max.ToString("0.0"));
    }

    EditorSceneManager.MarkSceneDirty(sc);
    sb.AppendLine("SAVED " + EditorSceneManager.SaveScene(sc));
}

sb.ToString()
