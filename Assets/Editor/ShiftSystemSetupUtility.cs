using System.Reflection;
using ChristmasTree.Shifts;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class ShiftSystemSetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";

        [MenuItem("Tools/Christmas Tree/Setup Shift, Sleep & Fatigue System")]
        public static void SetupAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            SetupShiftManager();
            BedInteractable bed = SetupBed();
            SetupQuartersController(bed);
            SetupPlayerPrefab();
            SetupShiftUI();
            ReserializeNetworkObjects(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ShiftSystemSetup] Wired ShiftManager, BedInteractable, QuartersController, PlayerSleepController, PlayerFatigue, and ShiftUI.");
        }

        private static void SetupShiftManager()
        {
            GameObject go = GameObject.Find("/ShiftManager");
            if (go == null)
                go = new GameObject("ShiftManager");

            if (go.GetComponent<NetworkObject>() == null)
                go.AddComponent<NetworkObject>();
            if (go.GetComponent<ShiftManager>() == null)
                go.AddComponent<ShiftManager>();
        }

        private static BedInteractable SetupBed()
        {
            GameObject bedGo = GameObject.Find("/Bed");
            if (bedGo == null)
            {
                Debug.LogWarning("[ShiftSystemSetup] /Bed not found in scene.");
                return null;
            }

            BoxCollider col = bedGo.GetComponent<BoxCollider>();
            if (col == null)
                col = bedGo.AddComponent<BoxCollider>();

            Bounds localBounds = new Bounds(new Vector3(0f, 0.35f, 0f), new Vector3(1.4f, 0.7f, 2.2f));
            if (bedGo.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
            {
                localBounds = mf.sharedMesh.bounds;
                col.center = localBounds.center;
                col.size = localBounds.size;
            }

            if (bedGo.GetComponent<NetworkObject>() == null)
                bedGo.AddComponent<NetworkObject>();

            BedInteractable bed = bedGo.GetComponent<BedInteractable>() ?? bedGo.AddComponent<BedInteractable>();

            Transform sleepAnchor = bedGo.transform.Find("SleepAnchor");
            if (sleepAnchor == null)
            {
                var sa = new GameObject("SleepAnchor");
                sa.transform.SetParent(bedGo.transform, false);
                sleepAnchor = sa.transform;
            }

            bool alongZ = localBounds.size.z >= localBounds.size.x;
            float mattressTopY = localBounds.max.y + 0.12f;
            sleepAnchor.localPosition = new Vector3(localBounds.center.x, mattressTopY, localBounds.center.z);
            sleepAnchor.localRotation = alongZ
                ? Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.Euler(90f, 90f, 0f);

            Transform wakeAnchor = bedGo.transform.Find("WakeStandAnchor");
            if (wakeAnchor == null)
            {
                var wa = new GameObject("WakeStandAnchor");
                wa.transform.SetParent(bedGo.transform, false);
                wakeAnchor = wa.transform;
            }

            Vector3 sideOffset = alongZ
                ? new Vector3(localBounds.max.x + 0.9f, localBounds.min.y + 0.88f, localBounds.center.z)
                : new Vector3(localBounds.center.x, localBounds.min.y + 0.88f, localBounds.max.z + 0.9f);
            wakeAnchor.localPosition = sideOffset;
            wakeAnchor.localRotation = Quaternion.identity;

            bed.Configure(sleepAnchor, wakeAnchor);
            EditorUtility.SetDirty(bed);
            return bed;
        }

        private static void SetupQuartersController(BedInteractable bed)
        {
            GameObject qcGo = GameObject.Find("/QuartersController");
            if (qcGo == null)
                qcGo = new GameObject("QuartersController");

            if (qcGo.GetComponent<NetworkObject>() == null)
                qcGo.AddComponent<NetworkObject>();

            QuartersController qc = qcGo.GetComponent<QuartersController>() ?? qcGo.AddComponent<QuartersController>();

            Vector3 bedPos = bed != null ? bed.transform.position : new Vector3(-42.37f, 0.69f, -10.59f);
            qcGo.transform.position = bedPos;

            Transform barrierTf = qcGo.transform.Find("QuartersLockBarrier");
            GameObject barrierGo;
            if (barrierTf == null)
            {
                barrierGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                barrierGo.name = "QuartersLockBarrier";
                barrierGo.transform.SetParent(qcGo.transform, false);
                barrierGo.transform.localPosition = new Vector3(2.8f, 1.4f, 0f);
                barrierGo.transform.localScale = new Vector3(0.35f, 3.0f, 4.0f);
                var mr = barrierGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.SetColor("_BaseColor", new Color(0.85f, 0.18f, 0.14f, 1f));
                    AssetDatabase.CreateAsset(mat, "Assets/Materials/Mat_QuartersLockBarrier.mat");
                    mr.sharedMaterial = mat;
                }
            }
            else
            {
                barrierGo = barrierTf.gameObject;
            }

            Transform indTf = qcGo.transform.Find("QuartersStatusIndicator");
            GameObject indGo;
            if (indTf == null)
            {
                indGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                indGo.name = "QuartersStatusIndicator";
                indGo.transform.SetParent(qcGo.transform, false);
                indGo.transform.localPosition = new Vector3(2.8f, 3.2f, 0f);
                indGo.transform.localScale = new Vector3(0.55f, 0.35f, 0.55f);
                Object.DestroyImmediate(indGo.GetComponent<Collider>());
            }
            else
            {
                indGo = indTf.gameObject;
            }

            qc.Configure(
                new[] { barrierGo },
                new[] { barrierGo.GetComponent<Collider>() },
                new[] { indGo.GetComponent<Renderer>() });
            barrierGo.SetActive(false);
            EditorUtility.SetDirty(qc);
        }

        private static void SetupPlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
                return;

            if (root.GetComponent<PlayerSleepController>() == null)
                root.AddComponent<PlayerSleepController>();
            if (root.GetComponent<PlayerFatigue>() == null)
                root.AddComponent<PlayerFatigue>();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void SetupShiftUI()
        {
            GameObject hud = GameObject.Find("/HUDCanvas");
            if (hud != null && hud.GetComponent<ShiftUI>() == null)
                hud.AddComponent<ShiftUI>();
        }

        private static void ReserializeNetworkObjects(Scene scene)
        {
            MethodInfo reserializeMethod = typeof(NetworkObject).GetMethod(
                "ReserializeEditorSetValues",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (reserializeMethod == null)
                return;

            GameObject playerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerAsset != null && playerAsset.TryGetComponent<NetworkObject>(out NetworkObject playerNob))
            {
                reserializeMethod.Invoke(playerNob, new object[] { true, false });
                EditorUtility.SetDirty(playerNob);
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (NetworkObject nob in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    reserializeMethod.Invoke(nob, new object[] { true, true });
                    EditorUtility.SetDirty(nob);
                }
            }
        }
    }
}
