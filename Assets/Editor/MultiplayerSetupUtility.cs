using System.Collections.Generic;
using System.IO;
using ChristmasTree.Networking;
using FishNet.Component.Spawning;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class MultiplayerSetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string PlayerPrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";
        private const string DefaultPrefabsPath = "Assets/DefaultPrefabObjects.asset";

        [MenuItem("Tools/Christmas Tree/Setup Steam + FishNet Multiplayer")]
        public static void SetupAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var spawnableNobs = new List<NetworkObject>();

            SetupItemPrefabs(spawnableNobs);
            NetworkObject playerPrefabNob = SetupPlayerPrefabAndMenuCamera();
            if (playerPrefabNob != null)
                spawnableNobs.Insert(0, playerPrefabNob);

            DefaultPrefabObjects defaultPrefabs = PopulateDefaultPrefabObjects(spawnableNobs);
            SetupNetworkManager(defaultPrefabs, playerPrefabNob);
            SetupSceneNetworkObjects();
            ReserializeAllNetworkObjects(scene, spawnableNobs);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MultiplayerSetup] Completed Steam + FishNet setup. Registered {spawnableNobs.Count} spawnable prefabs.");
        }

        private static void SetupItemPrefabs(List<NetworkObject> spawnableNobs)
        {
            string[] prefabPaths = Directory.GetFiles(PrefabsFolder, "*.prefab", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string assetPath = prefabPaths[i].Replace('\\', '/');
                if (assetPath == PlayerPrefabPath)
                    continue;

                GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
                if (root == null)
                    continue;

                if (root.GetComponent<GrabbableItem>() != null)
                {
                    if (root.GetComponent<NetworkObject>() == null)
                        root.AddComponent<NetworkObject>();

                    NetworkTransform nt = root.GetComponent<NetworkTransform>();
                    if (nt == null)
                        nt = root.AddComponent<NetworkTransform>();
                    nt.SetSynchronizeScale(false);

                    if (root.GetComponent<NetworkGrabbable>() == null)
                        root.AddComponent<NetworkGrabbable>();

                    PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                }

                PrefabUtility.UnloadPrefabContents(root);

                GameObject savedAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (savedAsset != null && savedAsset.TryGetComponent<NetworkObject>(out NetworkObject nob))
                    spawnableNobs.Add(nob);
            }
        }

        private static NetworkObject SetupPlayerPrefabAndMenuCamera()
        {
            GameObject scenePlayer = GameObject.Find("ElfPlayer");
            if (scenePlayer != null)
            {
                if (scenePlayer.GetComponent<NetworkObject>() == null)
                    scenePlayer.AddComponent<NetworkObject>();
                if (scenePlayer.GetComponent<NetworkElfPlayer>() == null)
                    scenePlayer.AddComponent<NetworkElfPlayer>();

                PrefabUtility.SaveAsPrefabAsset(scenePlayer, PlayerPrefabPath);
                Object.DestroyImmediate(scenePlayer);
            }

            GameObject menuCam = GameObject.Find("MenuCamera");
            if (menuCam == null)
            {
                menuCam = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener));
                menuCam.transform.position = new Vector3(-28f, 18f, -44f);
                menuCam.transform.LookAt(new Vector3(0f, 14f, 0f));
            }
            else
            {
                var cam = menuCam.GetComponent<Camera>();
                if (cam != null) cam.enabled = true;
                var listener = menuCam.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = true;
            }

            GameObject loadedPlayer = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            return loadedPlayer != null ? loadedPlayer.GetComponent<NetworkObject>() : null;
        }

        private static DefaultPrefabObjects PopulateDefaultPrefabObjects(List<NetworkObject> nobs)
        {
            DefaultPrefabObjects dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(DefaultPrefabsPath);
            if (dpo == null)
            {
                dpo = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
                AssetDatabase.CreateAsset(dpo, DefaultPrefabsPath);
            }

            dpo.Clear();
            dpo.AddObjects(nobs.ToArray(), checkForDuplicates: true, initializeAdded: false);
            EditorUtility.SetDirty(dpo);
            return dpo;
        }

        private static void SetupNetworkManager(DefaultPrefabObjects defaultPrefabs, NetworkObject playerPrefabNob)
        {
            GameObject nmGo = GameObject.Find("NetworkManager");
            if (nmGo == null)
                nmGo = new GameObject("NetworkManager");

            NetworkManager nm = nmGo.GetComponent<NetworkManager>() ?? nmGo.AddComponent<NetworkManager>();
            Multipass multipass = nmGo.GetComponent<Multipass>() ?? nmGo.AddComponent<Multipass>();
            SteamFishNetTransport steamTransport = nmGo.GetComponent<SteamFishNetTransport>() ?? nmGo.AddComponent<SteamFishNetTransport>();
            Tugboat tugboat = nmGo.GetComponent<Tugboat>() ?? nmGo.AddComponent<Tugboat>();
            PlayerSpawner spawner = nmGo.GetComponent<PlayerSpawner>() ?? nmGo.AddComponent<PlayerSpawner>();
            SteamLobbyManager lobby = nmGo.GetComponent<SteamLobbyManager>() ?? nmGo.AddComponent<SteamLobbyManager>();

            var nmSo = new SerializedObject(nm);
            var spawnableProp = nmSo.FindProperty("_spawnablePrefabs");
            if (spawnableProp != null)
                spawnableProp.objectReferenceValue = defaultPrefabs;
            nmSo.ApplyModifiedPropertiesWithoutUndo();

            multipass.GlobalServerActions = false;
            var mpSo = new SerializedObject(multipass);
            var transportsProp = mpSo.FindProperty("_transports");
            if (transportsProp != null)
            {
                transportsProp.ClearArray();
                transportsProp.InsertArrayElementAtIndex(0);
                transportsProp.GetArrayElementAtIndex(0).objectReferenceValue = steamTransport;
                transportsProp.InsertArrayElementAtIndex(1);
                transportsProp.GetArrayElementAtIndex(1).objectReferenceValue = tugboat;
            }
            mpSo.ApplyModifiedPropertiesWithoutUndo();

            TransportManager tm = nmGo.GetComponent<TransportManager>() ?? nmGo.AddComponent<TransportManager>();
            var tmSo = new SerializedObject(tm);
            var transportProp = tmSo.FindProperty("_transport");
            if (transportProp == null)
                transportProp = tmSo.FindProperty("Transport");
            if (transportProp != null)
                transportProp.objectReferenceValue = multipass;
            tmSo.ApplyModifiedPropertiesWithoutUndo();

            spawner.SetPlayerPrefab(playerPrefabNob);
            spawner.Spawns = EnsurePlayerSpawnPoints();

            var lobbySo = new SerializedObject(lobby);
            lobbySo.FindProperty("networkManager").objectReferenceValue = nm;
            lobbySo.FindProperty("multipass").objectReferenceValue = multipass;
            lobbySo.FindProperty("steamTransport").objectReferenceValue = steamTransport;
            lobbySo.FindProperty("tugboatTransport").objectReferenceValue = tugboat;
            lobbySo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform[] EnsurePlayerSpawnPoints()
        {
            GameObject parent = GameObject.Find("PlayerSpawnPoints");
            if (parent == null)
                parent = new GameObject("PlayerSpawnPoints");

            Vector3[] positions =
            {
                new Vector3(-10f, 0.2f, -14f),
                new Vector3(-6f, 0.2f, -16f),
                new Vector3(6f, 0.2f, -16f),
                new Vector3(10f, 0.2f, -14f)
            };

            var spawns = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                string childName = $"Spawn_{i}";
                Transform existing = parent.transform.Find(childName);
                if (existing == null)
                {
                    var go = new GameObject(childName);
                    go.transform.SetParent(parent.transform, false);
                    go.transform.position = positions[i];
                    go.transform.LookAt(Vector3.zero);
                    existing = go.transform;
                }
                spawns[i] = existing;
            }
            return spawns;
        }

        private static void SetupSceneNetworkObjects()
        {
            EnsureNetworkObject("/TreeRoot");

            GameObject leverObj = GameObject.Find("/Lever/Lever");
            if (leverObj != null)
            {
                if (leverObj.GetComponent<NetworkObject>() == null)
                    leverObj.AddComponent<NetworkObject>();
                if (leverObj.GetComponent<NetworkLeverSync>() == null)
                    leverObj.AddComponent<NetworkLeverSync>();
            }

            GameObject boostPad = GameObject.Find("/SpringBoostPad");
            if (boostPad != null)
            {
                if (boostPad.GetComponent<NetworkObject>() == null)
                    boostPad.AddComponent<NetworkObject>();
                NetworkTransform nt = boostPad.GetComponent<NetworkTransform>() ?? boostPad.AddComponent<NetworkTransform>();
                nt.SetSynchronizeScale(false);
                if (boostPad.GetComponent<NetworkGrabbable>() == null)
                    boostPad.AddComponent<NetworkGrabbable>();
            }

            GameObject cratesRoot = GameObject.Find("/SupplyCrates");
            if (cratesRoot != null && cratesRoot.GetComponent<NetworkObject>() == null)
                cratesRoot.AddComponent<NetworkObject>();

            GameObject finalePost = GameObject.Find("/FinaleSwitchPost");
            if (finalePost != null)
            {
                if (finalePost.GetComponent<NetworkObject>() == null)
                    finalePost.AddComponent<NetworkObject>();
                if (finalePost.GetComponent<NetworkFinaleSync>() == null)
                    finalePost.AddComponent<NetworkFinaleSync>();
            }

            GameObject sun = GameObject.Find("/FastSky_Sun");
            if (sun != null)
            {
                if (sun.GetComponent<NetworkObject>() == null)
                    sun.AddComponent<NetworkObject>();
                if (sun.GetComponent<NetworkSunSync>() == null)
                    sun.AddComponent<NetworkSunSync>();
            }

            GameObject hudCanvas = GameObject.Find("/HUDCanvas");
            if (hudCanvas != null && hudCanvas.GetComponent<MultiplayerMenuUI>() == null)
                hudCanvas.AddComponent<MultiplayerMenuUI>();
        }

        private static void EnsureNetworkObject(string path)
        {
            GameObject go = GameObject.Find(path);
            if (go != null && go.GetComponent<NetworkObject>() == null)
                go.AddComponent<NetworkObject>();
        }

        private static void ReserializeAllNetworkObjects(Scene scene, List<NetworkObject> prefabNobs)
        {
            var reserializeMethod = typeof(NetworkObject).GetMethod(
                "ReserializeEditorSetValues",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

            if (reserializeMethod == null)
                return;

            for (int i = 0; i < prefabNobs.Count; i++)
            {
                NetworkObject nob = prefabNobs[i];
                if (nob == null)
                    continue;
                reserializeMethod.Invoke(nob, new object[] { true, false });
                EditorUtility.SetDirty(nob);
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
