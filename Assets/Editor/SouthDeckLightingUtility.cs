using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Hangs two warm pendant lights under the south deck, north of the stair, so the
    /// timber run and its handrails are readable instead of silhouetted. Re-running
    /// replaces the two lights rather than adding more.
    /// </summary>
    public static class SouthDeckLightingUtility
    {
        private const string LampsName = "Workshop_Lamps";
        private const string ShadeTemplate = "Pendant_Shade_3";
        private const string BulbTemplate = "Pendant_Bulb_3";
        private const string CordTemplate = "Pendant_Cord_3";
        private const string LightTemplate = "Pendant_Light_3";

        private const float LightZ = -45f;
        private const float LightRange = 16f;
        private const float LightIntensity = 180f;

        [MenuItem("Tools/Christmas Tree/Add South Deck Lights")]
        public static void Build()
        {
            GameObject lamps = GameObject.Find(LampsName);
            GameObject shade = FindAnywhere(ShadeTemplate);
            GameObject bulb = FindAnywhere(BulbTemplate);
            GameObject cord = FindAnywhere(CordTemplate);
            GameObject light = FindAnywhere(LightTemplate);
            if (lamps == null || shade == null || bulb == null || cord == null || light == null)
                throw new System.InvalidOperationException("[SouthDeckLights] Missing the workshop pendant templates.");

            RemoveOld();
            CreatePendant(lamps.transform, shade, bulb, cord, light, "A", 2.5f);
            CreatePendant(lamps.transform, shade, bulb, cord, light, "B", 9.5f);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[SouthDeckLights] Added two pendants under the south deck.");
        }

        private static void CreatePendant(Transform parent, GameObject shade, GameObject bulb, GameObject cord,
            GameObject lightTemplate, string suffix, float x)
        {
            Clone(shade, parent, new Vector3(x, 8.45f, LightZ), $"SouthDeckPendant_Shade_{suffix}");
            Clone(bulb, parent, new Vector3(x, 8.25f, LightZ), $"SouthDeckPendant_Bulb_{suffix}");
            Clone(cord, parent, new Vector3(x, 8.7f, LightZ), $"SouthDeckPendant_Cord_{suffix}");

            GameObject lightObject = Clone(lightTemplate, parent, new Vector3(x, 8.2f, LightZ),
                $"SouthDeckPendant_Light_{suffix}");
            var light = lightObject.GetComponent<Light>();
            if (light == null)
                throw new System.InvalidOperationException("[SouthDeckLights] Pendant template has no Light component.");
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.55f);
            light.intensity = LightIntensity;
            light.range = LightRange;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
        }

        private static void RemoveOld()
        {
            foreach (var name in new[]
            {
                "SouthDeckPendant_Shade_A", "SouthDeckPendant_Bulb_A", "SouthDeckPendant_Cord_A", "SouthDeckPendant_Light_A",
                "SouthDeckPendant_Shade_B", "SouthDeckPendant_Bulb_B", "SouthDeckPendant_Cord_B", "SouthDeckPendant_Light_B"
            })
            {
                GameObject old = FindAnywhere(name);
                if (old != null)
                    Object.DestroyImmediate(old);
            }
        }

        private static GameObject Clone(GameObject template, Transform parent, Vector3 position, string name)
        {
            var go = (GameObject)Object.Instantiate(template, parent);
            go.name = name;
            go.transform.position = position;
            return go;
        }

        private static GameObject FindAnywhere(string name)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                if (go.name == name)
                    return go;
            return null;
        }
    }
}
