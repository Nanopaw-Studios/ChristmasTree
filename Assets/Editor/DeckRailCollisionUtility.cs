using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// The gallery railings were built from cubes with their colliders stripped. This adds
    /// a box collider that matches each rail bar and post so they actually stop the player.
    /// It only touches the gallery railing objects, not decorative meshes elsewhere.
    /// </summary>
    public static class DeckRailCollisionUtility
    {
        [MenuItem("Tools/Christmas Tree/Add Deck Rail Collision")]
        public static void Build()
        {
            int added = 0;
            int already = 0;

            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            {
                if (!IsGalleryRail(go.name))
                    continue;

                if (go.GetComponent<Collider>() != null)
                {
                    already++;
                    continue;
                }

                var meshFilter = go.GetComponent<MeshFilter>();
                if (meshFilter == null || meshFilter.sharedMesh == null)
                    continue;

                var box = go.AddComponent<BoxCollider>();
                Bounds bounds = meshFilter.sharedMesh.bounds;
                box.center = bounds.center;
                box.size = bounds.size;
                added++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log($"[DeckRailCollision] Added {added} colliders to gallery rails and posts ({already} already had one).");
        }

        private static bool IsGalleryRail(string name)
        {
            return name.StartsWith("Rail_S_")
                || name.StartsWith("Rail_E_")
                || name.StartsWith("Rail_W_")
                || name.StartsWith("RailPost_S_")
                || name.StartsWith("RailPost_E_")
                || name.StartsWith("RailPost_W_");
        }
    }
}
