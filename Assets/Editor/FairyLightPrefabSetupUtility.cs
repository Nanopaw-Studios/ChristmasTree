using System.Collections.Generic;
using ChristmasTree.Networking;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class FairyLightPrefabSetupUtility
    {
        private const string PrefabPath = "Assets/Prefabs/FairyLights_String.prefab";
        private const string CableMatPath = "Assets/Materials/Mat_FairyLightCable.mat";
        private const string BulbModelPath = "Assets/Models/Bulb.fbx";
        private const string BulbMatPath = "Assets/Textures/Bulb/Materials/Bulb_BaseColor.mat";

        [MenuItem("Tools/Christmas Tree/Setup Procedural Fairy Light Prefab")]
        public static void SetupFairyLightPrefab()
        {
            Material cableMat = GetOrCreateCableMaterial();
            GameObject bulbModel = AssetDatabase.LoadAssetAtPath<GameObject>(BulbModelPath);
            Material bulbMat = AssetDatabase.LoadAssetAtPath<Material>(BulbMatPath);

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                // Remove old primitive strand geometry under Visual
                Transform visual = root.transform.Find("Visual");
                if (visual != null)
                {
                    for (int i = visual.childCount - 1; i >= 0; i--)
                        Object.DestroyImmediate(visual.GetChild(i).gameObject);
                }

                LineRenderer lr = root.GetComponent<LineRenderer>();
                if (lr == null)
                    lr = root.AddComponent<LineRenderer>();
                lr.sharedMaterial = cableMat;

                ProceduralFairyLights fairy = root.GetComponent<ProceduralFairyLights>();
                if (fairy == null)
                    fairy = root.AddComponent<ProceduralFairyLights>();

                SerializedObject fairySo = new SerializedObject(fairy);
                fairySo.FindProperty("cableMaterial").objectReferenceValue = cableMat;
                fairySo.FindProperty("cableWidth").floatValue = 0.022f;
                fairySo.FindProperty("sagAmount").floatValue = 0.12f;
                fairySo.FindProperty("subdivisionsPerSegment").intValue = 12;
                fairySo.FindProperty("bulbSource").objectReferenceValue = bulbModel;
                fairySo.FindProperty("bulbMaterial").objectReferenceValue = bulbMat;
                fairySo.FindProperty("bulbScale").floatValue = 0.45f;
                fairySo.FindProperty("bulbSpacing").floatValue = 0.25f;
                fairySo.ApplyModifiedPropertiesWithoutUndo();

                FairyLightSpool spool = root.GetComponent<FairyLightSpool>();
                if (spool == null)
                    spool = root.AddComponent<FairyLightSpool>();

                NetworkFairyLightSync netSync = root.GetComponent<NetworkFairyLightSync>();
                if (netSync == null)
                    netSync = root.AddComponent<NetworkFairyLightSync>();

                // Set initial compact spool preview points
                fairy.SetPoints(new List<Vector3>
                {
                    new Vector3(-0.32f, 0f, 0f),
                    new Vector3(0.32f, 0f, 0f)
                }, localSpace: true);

                if (root.TryGetComponent<NetworkObject>(out NetworkObject nob))
                {
                    var reserializeMethod = typeof(NetworkObject).GetMethod(
                        "ReserializeEditorSetValues",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (reserializeMethod != null)
                        reserializeMethod.Invoke(nob, new object[] { true, false });
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // Update existing WarehouseFairyLights in active scene to use dark cable material
            GameObject warehouseLights = GameObject.Find("/WarehouseFairyLights");
            if (warehouseLights != null && warehouseLights.TryGetComponent<ProceduralFairyLights>(out var wf))
            {
                SerializedObject wSo = new SerializedObject(wf);
                wSo.FindProperty("cableMaterial").objectReferenceValue = cableMat;
                wSo.ApplyModifiedPropertiesWithoutUndo();
                wf.Regenerate();
                EditorUtility.SetDirty(warehouseLights);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[FairyLightPrefabSetup] Updated FairyLights_String.prefab and Mat_FairyLightCable.mat.");
        }

        private static Material GetOrCreateCableMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CableMatPath);
            if (mat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, CableMatPath);
            }

            mat.SetColor("_BaseColor", new Color(0.09f, 0.10f, 0.11f, 1f));
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
