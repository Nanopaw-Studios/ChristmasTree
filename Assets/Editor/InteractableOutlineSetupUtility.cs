using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class InteractableOutlineSetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string PlayerPrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";

        private static readonly Color DefaultOutlineColor = new Color(1f, 0.92f, 0.45f, 1f);

        [MenuItem("Tools/Christmas Tree/Setup Interactable Outlines & Reach")]
        public static void SetupAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            int sceneOutlines = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (var lever in root.GetComponentsInChildren<PhysicsLogLever>(true))
                    if (EnsureOutline(lever.gameObject)) sceneOutlines++;
                foreach (var crate in root.GetComponentsInChildren<SupplyCrate>(true))
                    if (EnsureOutline(crate.gameObject)) sceneOutlines++;
                foreach (var item in root.GetComponentsInChildren<GrabbableItem>(true))
                    if (EnsureOutline(item.gameObject)) sceneOutlines++;
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb is IClickInteractable || mb is IHoldInteractable)
                    {
                        if (EnsureOutline(mb.gameObject)) sceneOutlines++;
                    }
                }
            }

            int prefabOutlines = 0;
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
                    if (EnsureOutline(root))
                        prefabOutlines++;
                    PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                }

                PrefabUtility.UnloadPrefabContents(root);
            }

            UpdatePlayerPrefabReach();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[InteractableOutlineSetup] Configured {sceneOutlines} scene interactables, {prefabOutlines} item prefabs, and PlayerGrabber reachDistance=3.2f.");
        }

        private static bool EnsureOutline(GameObject go)
        {
            if (go == null)
                return false;

            Outline outline = go.GetComponent<Outline>() ?? go.AddComponent<Outline>();
            outline.OutlineMode = Outline.Mode.OutlineVisible;
            outline.OutlineColor = DefaultOutlineColor;
            outline.OutlineWidth = 4f;
            outline.enabled = false;
            EditorUtility.SetDirty(outline);
            return true;
        }

        private static void UpdatePlayerPrefabReach()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
                return;

            var grabber = root.GetComponent<PlayerGrabber>();
            if (grabber != null)
            {
                var so = new SerializedObject(grabber);
                var reachProp = so.FindProperty("reachDistance");
                if (reachProp != null)
                    reachProp.floatValue = 3.2f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(grabber);
            }

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
