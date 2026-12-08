using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// ---------- tidy lantern heads ----------
int shrunk = 0;
foreach (var n in new[] { "LampHead_0", "LampHead_1", "LampHead_2", "LampHead_3", "SpawnLampHead_0", "SpawnLampHead_1" })
{
    var go = GameObject.Find(n);
    if (go == null) continue;
    go.transform.localScale = new Vector3(0.34f, 0.40f, 0.34f);
    shrunk++;
}

// ---------- glowables ----------
var glowables = new List<ChristmasTree.GlowableVisual>();
GameObject glowRoot = GameObject.Find("Workshop_Glowables");
if (glowRoot == null) glowRoot = new GameObject("Workshop_Glowables");

ChristmasTree.GlowableVisual AddGlow(string objName, Color color, float off, float on)
{
    var go = GameObject.Find(objName);
    if (go == null) return null;
    var mr = go.GetComponent<MeshRenderer>();
    if (mr == null) return null;
    var g = go.GetComponent<ChristmasTree.GlowableVisual>();
    if (g == null) g = go.AddComponent<ChristmasTree.GlowableVisual>();
    g.Configure(mr, color, off, on, null, 0f, 0f, false, false);
    glowables.Add(g);
    return g;
}

var warm = new Color(1f, 0.78f, 0.42f);
var window = new Color(1f, 0.72f, 0.36f);
for (int i = 0; i < 4; i++) AddGlow("Window_" + i, window, 1.1f, 4.6f);
for (int i = 0; i < 4; i++) AddGlow("LampHead_" + i, warm, 0.9f, 3.6f);
for (int i = 0; i < 2; i++) AddGlow("SpawnLampHead_" + i, warm, 0.9f, 3.6f);
for (int i = 0; i < 2; i++) AddGlow("NavePendantBulb_" + i, warm, 1.2f, 4.2f);

// ---------- assign to the finale ----------
var finale = Object.FindFirstObjectByType<ChristmasTree.FinaleController>();
bool assigned = false;
if (finale != null)
{
    var so = new SerializedObject(finale);
    var arr = so.FindProperty("environmentGlowables");
    if (arr != null)
    {
        arr.arraySize = glowables.Count;
        for (int i = 0; i < glowables.Count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = glowables[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        assigned = true;
    }
}

// ---------- a few props on the gallery edge so the upper level is not bare ----------
var propRoot = GameObject.Find("Workshop_Props");
var timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Workshop/Mat_WorkshopTimber.mat");
var snowM = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");
int deckProps = 0;
for (float z = -40f; z <= 50f; z += 18f)
{
    foreach (float x in new[] { -21.6f, 21.6f })
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "DeckCrate_" + deckProps;
        go.transform.SetParent(propRoot.transform, false);
        go.transform.position = new Vector3(x, 9.62f, z);
        go.transform.localScale = new Vector3(1.1f, 1.0f, 1.1f);
        go.GetComponent<MeshRenderer>().sharedMaterial = timber;
        go.isStatic = true;
        Object.DestroyImmediate(go.GetComponent<Collider>());

        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "DeckCrateSnow_" + deckProps;
        cap.transform.SetParent(propRoot.transform, false);
        cap.transform.position = new Vector3(x, 10.16f, z);
        cap.transform.localScale = new Vector3(1.16f, 0.12f, 1.16f);
        cap.GetComponent<MeshRenderer>().sharedMaterial = snowM;
        cap.isStatic = true;
        Object.DestroyImmediate(cap.GetComponent<Collider>());
        deckProps++;
    }
}

Debug.Log("[Workshop] finale wired: glowables=" + glowables.Count + " assigned=" + assigned + " deckProps=" + deckProps);
"finale ok: glowables=" + glowables.Count + " assigned=" + assigned + " heads=" + shrunk
