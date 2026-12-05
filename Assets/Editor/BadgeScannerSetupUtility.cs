using System.Reflection;
using FishNet.Object;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class BadgeScannerSetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";
        private const string BadgePrefabPath = "Assets/Prefabs/PlayerBadge.prefab";

        [MenuItem("Tools/Christmas Tree/Setup Badge & Scanner")]
        public static void SetupAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject badgeAsset = SaveBadgePrefabFromScene();
            SetupPlayerBadge(badgeAsset);
            ScanDoor door = SetupScanDoor();
            SetupScanner(door);
            ReserializeNetworkObjects(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[BadgeScannerSetup] Wired PlayerBadge on NetworkElfPlayer, ScannerInteractable on /Scanner, and /ScanDoor.");
        }

        private static GameObject SaveBadgePrefabFromScene()
        {
            GameObject sceneBadge = GameObject.Find("/Badge");
            if (sceneBadge != null)
            {
                foreach (var col in sceneBadge.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(col);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(sceneBadge, BadgePrefabPath);
                Object.DestroyImmediate(sceneBadge);
                return saved;
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(BadgePrefabPath);
        }

        private static void SetupPlayerBadge(GameObject badgeAsset)
        {
            if (badgeAsset == null)
            {
                Debug.LogWarning("[BadgeScannerSetup] PlayerBadge.prefab not found.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
                return;

            Transform rightHand = FindChildRecursive(root.transform, "mixamorig:RightHand");
            Transform anchor = rightHand != null ? rightHand : root.transform;

            Transform existingBadge = FindChildRecursive(root.transform, "PlayerBadge");
            GameObject badgeInstance;
            if (existingBadge == null)
            {
                badgeInstance = (GameObject)PrefabUtility.InstantiatePrefab(badgeAsset, anchor);
                badgeInstance.name = "PlayerBadge";
                badgeInstance.transform.localPosition = Vector3.zero;
                badgeInstance.transform.localRotation = Quaternion.identity;
            }
            else
            {
                badgeInstance = existingBadge.gameObject;
            }

            TMP_Text nameLabel = badgeInstance.GetComponentInChildren<TMP_Text>(true);
            var badgeCtrl = root.GetComponent<PlayerBadgeController>() ?? root.AddComponent<PlayerBadgeController>();
            badgeCtrl.Configure(badgeInstance, nameLabel, anchor);
            badgeInstance.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static ScanDoor SetupScanDoor()
        {
            GameObject scannerGo = GameObject.Find("/Scanner");
            Vector3 scannerPos = scannerGo != null ? scannerGo.transform.position : Vector3.zero;

            GameObject doorGo = GameObject.Find("/ScanDoor");
            if (doorGo == null)
            {
                doorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                doorGo.name = "ScanDoor";
                doorGo.transform.position = scannerPos + new Vector3(2.2f, 1.0f, 0f);
                doorGo.transform.localScale = new Vector3(0.35f, 3.2f, 2.6f);
            }

            if (doorGo.GetComponent<NetworkObject>() == null)
                doorGo.AddComponent<NetworkObject>();
            return doorGo.GetComponent<ScanDoor>() ?? doorGo.AddComponent<ScanDoor>();
        }

        private static void SetupScanner(ScanDoor door)
        {
            GameObject scannerGo = GameObject.Find("/Scanner");
            if (scannerGo == null)
            {
                Debug.LogWarning("[BadgeScannerSetup] /Scanner not found in scene.");
                return;
            }

            if (scannerGo.GetComponent<Collider>() == null)
            {
                BoxCollider bc = scannerGo.AddComponent<BoxCollider>();
                if (scannerGo.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = Vector3.Max(mf.sharedMesh.bounds.size, new Vector3(0.4f, 0.4f, 0.4f));
                }
            }

            if (scannerGo.GetComponent<NetworkObject>() == null)
                scannerGo.AddComponent<NetworkObject>();

            ScannerInteractable scanner = scannerGo.GetComponent<ScannerInteractable>() ?? scannerGo.AddComponent<ScannerInteractable>();

            Transform scanPoint = scannerGo.transform.Find("ScanPoint");
            if (scanPoint == null)
            {
                var sp = new GameObject("ScanPoint");
                sp.transform.SetParent(scannerGo.transform, false);
                sp.transform.localPosition = new Vector3(0f, 0.1f, 0.22f);
                sp.transform.localRotation = Quaternion.identity;
                scanPoint = sp.transform;
            }

            scanner.Configure(scanPoint, door, scannerGo.GetComponent<Renderer>());
            EditorUtility.SetDirty(scanner);
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            if (parent.name == targetName)
                return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), targetName);
                if (found != null)
                    return found;
            }
            return null;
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
