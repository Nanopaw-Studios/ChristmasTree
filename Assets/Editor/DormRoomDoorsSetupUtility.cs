using System.Reflection;
using ChristmasTree.Economy;
using ChristmasTree.Shifts;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class DormRoomDoorsSetupUtility
    {
        private const string ContainerName = "DormRoomDoors";
        private const string QuartersRootPath = "/Quarters & Beds";
        private const string ShopScannerPath = "/Shop & Sell/Scanner";

        private struct DormRoomSpec
        {
            public string RoomId;
            public string BedName;
            public Vector3 DoorPos;
            public Vector3 DoorScale;
            public Vector3 CorridorScannerPos;
            public float CorridorYawDelta;
            public Vector3 InteriorScannerPos;
            public float InteriorYawDelta;
        }

        private static readonly DormRoomSpec[] RoomSpecs =
        {
            new DormRoomSpec
            {
                RoomId = "DormRoom_NW",
                BedName = "Bed",
                DoorPos = new Vector3(48.25f, 1.01f, -40.25f),
                DoorScale = new Vector3(1.52f, 2.02f, 0.16f),
                CorridorScannerPos = new Vector3(49.30f, 1.25f, -40.52f),
                CorridorYawDelta = 90f,
                InteriorScannerPos = new Vector3(49.30f, 1.25f, -39.98f),
                InteriorYawDelta = -90f
            },
            new DormRoomSpec
            {
                RoomId = "DormRoom_NE",
                BedName = "Bed (1)",
                DoorPos = new Vector3(54.25f, 1.01f, -40.25f),
                DoorScale = new Vector3(1.52f, 2.02f, 0.16f),
                CorridorScannerPos = new Vector3(55.30f, 1.25f, -40.52f),
                CorridorYawDelta = 90f,
                InteriorScannerPos = new Vector3(55.30f, 1.25f, -39.98f),
                InteriorYawDelta = -90f
            },
            new DormRoomSpec
            {
                RoomId = "DormRoom_SW",
                BedName = "Bed (2)",
                DoorPos = new Vector3(48.75f, 1.01f, -44.25f),
                DoorScale = new Vector3(1.52f, 2.02f, 0.16f),
                CorridorScannerPos = new Vector3(47.70f, 1.25f, -43.98f),
                CorridorYawDelta = -90f,
                InteriorScannerPos = new Vector3(47.70f, 1.25f, -44.52f),
                InteriorYawDelta = 90f
            },
            new DormRoomSpec
            {
                RoomId = "DormRoom_SE",
                BedName = "Bed (3)",
                DoorPos = new Vector3(54.75f, 1.01f, -44.25f),
                DoorScale = new Vector3(1.52f, 2.02f, 0.16f),
                CorridorScannerPos = new Vector3(53.70f, 1.25f, -43.98f),
                CorridorYawDelta = -90f,
                InteriorScannerPos = new Vector3(53.70f, 1.25f, -44.52f),
                InteriorYawDelta = 90f
            }
        };

        [MenuItem("Tools/Christmas Tree/Build Dorm Room Doors & Scanners")]
        public static void BuildAll()
        {
            GameObject quartersRoot = GameObject.Find(QuartersRootPath);
            if (quartersRoot == null)
            {
                Debug.LogError("[DormRoomDoorsSetup] /Quarters & Beds not found in active scene.");
                return;
            }

            Transform existing = quartersRoot.transform.Find(ContainerName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var container = new GameObject(ContainerName);
            container.transform.SetParent(quartersRoot.transform, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;

            GameObject shopScanner = GameObject.Find(ShopScannerPath);
            Material doorMat = LoadFirstMaterial(
                "Assets/Materials/Workshop/Mat_WorkshopTimber.mat",
                "Assets/Materials/Mat_WarehouseDoor.mat");

            for (int i = 0; i < RoomSpecs.Length; i++)
            {
                DormRoomSpec spec = RoomSpecs[i];
                Transform bedTf = quartersRoot.transform.Find(spec.BedName);
                BedInteractable bed = bedTf != null ? bedTf.GetComponent<BedInteractable>() : null;
                if (bed == null)
                    Debug.LogWarning($"[DormRoomDoorsSetup] Bed '{spec.BedName}' not found for {spec.RoomId}.");

                var roomGroup = new GameObject(spec.RoomId);
                roomGroup.transform.SetParent(container.transform, false);

                ScanDoor door = CreateDoor(roomGroup.transform, spec, doorMat);
                CreateScanner(roomGroup.transform, spec.RoomId + "_Scanner_Corridor", spec.CorridorScannerPos, spec.CorridorYawDelta, shopScanner, door, bed);
                CreateScanner(roomGroup.transform, spec.RoomId + "_Scanner_Interior", spec.InteriorScannerPos, spec.InteriorYawDelta, shopScanner, door, bed);
            }

            Scene scene = EditorSceneManager.GetActiveScene();
            ReserializeNetworkObjects(container, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[DormRoomDoorsSetup] Built 4 dorm room doors and 8 room-owned scanners.");
        }

        private static ScanDoor CreateDoor(Transform parent, DormRoomSpec spec, Material doorMat)
        {
            GameObject doorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorGo.name = spec.RoomId + "_Door";
            doorGo.transform.SetParent(parent, false);
            doorGo.transform.position = spec.DoorPos;
            doorGo.transform.rotation = Quaternion.identity;
            doorGo.transform.localScale = spec.DoorScale;

            if (doorMat != null && doorGo.TryGetComponent<MeshRenderer>(out MeshRenderer mr))
                mr.sharedMaterial = doorMat;

            if (doorGo.GetComponent<NetworkObject>() == null)
                doorGo.AddComponent<NetworkObject>();

            ScanDoor scanDoor = doorGo.GetComponent<ScanDoor>() ?? doorGo.AddComponent<ScanDoor>();
            var so = new SerializedObject(scanDoor);
            var offsetProp = so.FindProperty("openLocalOffset");
            if (offsetProp != null)
                offsetProp.vector3Value = new Vector3(0f, 1.98f, 0f);
            var speedProp = so.FindProperty("openSpeed");
            if (speedProp != null)
                speedProp.floatValue = 4.2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(scanDoor);
            return scanDoor;
        }

        private static void CreateScanner(
            Transform parent,
            string name,
            Vector3 worldPos,
            float yawDelta,
            GameObject templateScanner,
            ScanDoor door,
            BedInteractable bed)
        {
            GameObject scannerGo;
            Quaternion baseRot = templateScanner != null ? templateScanner.transform.rotation : Quaternion.Euler(0f, 90f, 270f);

            if (templateScanner != null)
            {
                scannerGo = Object.Instantiate(templateScanner, parent);
                scannerGo.name = name;
                ShopScanner oldShop = scannerGo.GetComponent<ShopScanner>();
                if (oldShop != null)
                    Object.DestroyImmediate(oldShop);
                ScannerInteractable oldScan = scannerGo.GetComponent<ScannerInteractable>();
                if (oldScan != null)
                    Object.DestroyImmediate(oldScan);
                NetworkObject oldNob = scannerGo.GetComponent<NetworkObject>();
                if (oldNob != null)
                    Object.DestroyImmediate(oldNob);
            }
            else
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Scanner.fbx");
                scannerGo = model != null ? (GameObject)PrefabUtility.InstantiatePrefab(model, parent) : GameObject.CreatePrimitive(PrimitiveType.Cube);
                scannerGo.name = name;
                scannerGo.transform.localScale = new Vector3(20.99f, 20.99f, 20.99f);
            }

            scannerGo.transform.position = worldPos;
            scannerGo.transform.rotation = Quaternion.AngleAxis(yawDelta, Vector3.up) * baseRot;

            if (scannerGo.GetComponent<Collider>() == null)
            {
                BoxCollider bc = scannerGo.AddComponent<BoxCollider>();
                if (scannerGo.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = Vector3.Max(mf.sharedMesh.bounds.size, new Vector3(0.02f, 0.02f, 0.02f));
                }
            }

            if (scannerGo.GetComponent<Outline>() == null)
            {
                var outline = scannerGo.AddComponent<Outline>();
                outline.enabled = false;
            }

            if (scannerGo.GetComponent<NetworkObject>() == null)
                scannerGo.AddComponent<NetworkObject>();

            ScannerInteractable interactable = scannerGo.AddComponent<ScannerInteractable>();

            Transform scanPoint = scannerGo.transform.Find("ScanPoint");
            if (scanPoint == null)
            {
                var sp = new GameObject("ScanPoint");
                sp.transform.SetParent(scannerGo.transform, false);
                sp.transform.localPosition = new Vector3(0.01f, 0f, 0.01f);
                sp.transform.localRotation = Quaternion.Euler(341.73f, 191.81f, 236.88f);
                scanPoint = sp.transform;
            }

            Renderer renderer = scannerGo.GetComponent<Renderer>();
            interactable.Configure(scanPoint, door, renderer);
            interactable.ConfigureRoomOwnership(bed, true);
            EditorUtility.SetDirty(interactable);
        }

        private static Material LoadFirstMaterial(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(paths[i]);
                if (mat != null)
                    return mat;
            }
            return null;
        }

        private static void ReserializeNetworkObjects(GameObject container, Scene scene)
        {
            MethodInfo createSceneIdsMethod = typeof(NetworkObject).GetMethod(
                "CreateSceneId",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(Scene), typeof(bool), typeof(int).MakeByRefType() },
                null);
            if (createSceneIdsMethod != null)
            {
                object[] args = { scene, true, 0 };
                createSceneIdsMethod.Invoke(null, args);
            }

            MethodInfo reserializeMethod = typeof(NetworkObject).GetMethod(
                "ReserializeEditorSetValues",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (reserializeMethod == null)
                return;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (NetworkObject nob in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    reserializeMethod.Invoke(nob, new object[] { true, false });
                    EditorUtility.SetDirty(nob);
                }
            }
        }
    }
}
