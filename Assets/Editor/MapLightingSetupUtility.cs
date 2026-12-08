using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree.Editor
{
    public static class MapLightingSetupUtility
    {
        private const string RootName = "MapAccentLights";
        private const string ParentName = "Lighting & PostProcessing";
        private const string MaterialFolder = "Assets/Materials/Lighting";
        private const string IronMatPath = MaterialFolder + "/Mat_Fixture_Iron.mat";
        private const string WoodMatPath = MaterialFolder + "/Mat_Fixture_Wood.mat";
        private const string GlowIndoorMatPath = MaterialFolder + "/Mat_Fixture_BulbWarm.mat";
        private const string GlowOutdoorMatPath = MaterialFolder + "/Mat_Fixture_LanternGlow.mat";

        [MenuItem("Tools/Christmas Tree/Build Map Accent Lights")]
        public static void BuildAll()
        {
            EnsureFolder(MaterialFolder);

            Material ironMat = EnsureMaterial(IronMatPath, new Color(0.14f, 0.14f, 0.16f), 0.7f, 0.35f, Color.black);
            Material woodMat = EnsureMaterial(WoodMatPath, new Color(0.32f, 0.20f, 0.12f), 0f, 0.25f, Color.black);
            Material indoorGlowMat = EnsureMaterial(GlowIndoorMatPath, new Color(1f, 0.90f, 0.70f), 0f, 0.2f, new Color(1f, 0.78f, 0.42f) * 3.5f);
            Material outdoorGlowMat = EnsureMaterial(GlowOutdoorMatPath, new Color(1f, 0.86f, 0.62f), 0f, 0.2f, new Color(1f, 0.72f, 0.32f) * 4.2f);

            GameObject parent = GameObject.Find(ParentName);
            Transform existing = parent != null ? parent.transform.Find(RootName) : GameObject.Find(RootName)?.transform;
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject(RootName);
            if (parent != null)
                root.transform.SetParent(parent.transform, false);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;

            Transform underDecks = CreateGroup(root.transform, "UnderDeckPendants");
            Transform walkwayLights = CreateGroup(root.transform, "WalkwayLanterns");
            Transform shopLights = CreateGroup(root.transform, "ShopCounterPendants");
            Transform nurseryPosts = CreateGroup(root.transform, "NurseryLampPosts");

            Color indoorWarm = new Color(1f, 0.82f, 0.56f);
            Color walkwayWarm = new Color(1f, 0.80f, 0.50f);
            Color shopWarm = new Color(1f, 0.86f, 0.66f);
            Color outdoorWarm = new Color(1f, 0.76f, 0.44f);

            Vector3[] westDeckPositions =
            {
                new Vector3(-30.0f, 8.50f, -24.0f),
                new Vector3(-30.0f, 8.50f, 0.0f),
                new Vector3(-30.0f, 8.50f, 24.0f)
            };
            for (int i = 0; i < westDeckPositions.Length; i++)
                CreateCeilingPendant(underDecks, $"WestDeckPendant_{i + 1}", westDeckPositions[i], 0.75f, ironMat, indoorGlowMat, indoorWarm, 95f, 22f);

            Vector3[] southDeckPositions =
            {
                new Vector3(-10.0f, 8.50f, -34.0f),
                new Vector3(2.5f, 8.50f, -42.0f),
                new Vector3(12.0f, 8.50f, -34.0f)
            };
            for (int i = 0; i < southDeckPositions.Length; i++)
                CreateCeilingPendant(underDecks, $"SouthDeckPendant_{i + 1}", southDeckPositions[i], 0.75f, ironMat, indoorGlowMat, indoorWarm, 110f, 22f);

            Vector3[] eastDeckPositions =
            {
                new Vector3(30.5f, 8.50f, -14.0f),
                new Vector3(30.5f, 8.50f, -34.0f),
                new Vector3(30.5f, 8.50f, 30.0f),
                new Vector3(30.5f, 8.50f, 46.0f)
            };
            for (int i = 0; i < eastDeckPositions.Length; i++)
                CreateCeilingPendant(underDecks, $"EastDeckPendant_{i + 1}", eastDeckPositions[i], 0.75f, ironMat, indoorGlowMat, indoorWarm, 95f, 22f);

            CreateCeilingPendant(shopLights, "ShopPendant_A", new Vector3(-39.5f, 12.45f, -43.5f), 0.55f, ironMat, indoorGlowMat, shopWarm, 45f, 12f);
            CreateCeilingPendant(shopLights, "ShopPendant_B", new Vector3(-39.5f, 12.45f, -48.0f), 0.55f, ironMat, indoorGlowMat, shopWarm, 45f, 12f);

            (Vector3 pos, float zSign)[] corridorSconces =
            {
                (new Vector3(24.0f, 7.60f, -2.55f), 1f),
                (new Vector3(37.5f, 7.60f, -2.55f), 1f),
                (new Vector3(24.0f, 7.60f, 18.55f), -1f),
                (new Vector3(37.5f, 7.60f, 18.55f), -1f)
            };
            for (int i = 0; i < corridorSconces.Length; i++)
                CreateCorridorBracketLantern(walkwayLights, $"WalkwayLantern_{i + 1}", corridorSconces[i].pos, corridorSconces[i].zSign, ironMat, outdoorGlowMat, walkwayWarm, 125f, 24f);

            (string name, Vector3 pos, float yaw)[] outdoorPosts =
            {
                ("NurseryPost_DoorSouth", new Vector3(46.5f, 0f, -2.5f), 90f),
                ("NurseryPost_DoorNorth", new Vector3(46.5f, 0f, 18.5f), 90f),
                ("NurseryPost_BenchWest", new Vector3(50.2f, 0f, 26.8f), 180f),
                ("NurseryPost_BenchEast", new Vector3(60.8f, 0f, 26.8f), 180f),
                ("NurseryPost_PlotsWest", new Vector3(66.0f, 0f, 8.0f), 0f),
                ("NurseryPost_PlotsEast", new Vector3(86.0f, 0f, 8.0f), 0f)
            };
            for (int i = 0; i < outdoorPosts.Length; i++)
                CreateLampPost(nurseryPosts, outdoorPosts[i].name, outdoorPosts[i].pos, outdoorPosts[i].yaw, woodMat, ironMat, outdoorGlowMat, outdoorWarm, 115f, 24f);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[MapAccentLights] Added 22 fixture-backed lights (10 under-deck pendants, 2 shop pendants, 4 walkway corridor lanterns, 6 outdoor nursery lamp posts).");
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void CreateCeilingPendant(
            Transform parent,
            string name,
            Vector3 ceilingMountPos,
            float dropLength,
            Material ironMat,
            Material glowMat,
            Color lightColor,
            float intensity,
            float range)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = ceilingMountPos;

            CreatePrimitive(root.transform, "Mount", PrimitiveType.Cylinder, new Vector3(0f, -0.04f, 0f), new Vector3(0.24f, 0.04f, 0.24f), ironMat);
            CreatePrimitive(root.transform, "Cord", PrimitiveType.Cylinder, new Vector3(0f, -dropLength * 0.5f, 0f), new Vector3(0.035f, dropLength * 0.5f, 0.035f), ironMat);
            CreatePrimitive(root.transform, "Shade", PrimitiveType.Cylinder, new Vector3(0f, -dropLength, 0f), new Vector3(0.56f, 0.12f, 0.56f), ironMat);
            CreatePrimitive(root.transform, "Bulb", PrimitiveType.Sphere, new Vector3(0f, -dropLength - 0.12f, 0f), new Vector3(0.24f, 0.24f, 0.24f), glowMat);

            CreatePointLight(root.transform, "Light", new Vector3(0f, -dropLength - 0.35f, 0f), lightColor, intensity, range);
        }

        private static void CreateCorridorBracketLantern(
            Transform parent,
            string name,
            Vector3 mountPos,
            float inwardZSign,
            Material ironMat,
            Material glowMat,
            Color lightColor,
            float intensity,
            float range)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = mountPos;

            CreatePrimitive(root.transform, "WallPlate", PrimitiveType.Cube, Vector3.zero, new Vector3(0.24f, 0.45f, 0.08f), ironMat);
            CreatePrimitive(root.transform, "Arm", PrimitiveType.Cube, new Vector3(0f, 0.12f, inwardZSign * 0.40f), new Vector3(0.08f, 0.08f, 0.80f), ironMat);
            CreatePrimitive(root.transform, "Cap", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, inwardZSign * 0.72f), new Vector3(0.42f, 0.06f, 0.42f), ironMat);
            CreatePrimitive(root.transform, "Glass", PrimitiveType.Cylinder, new Vector3(0f, -0.22f, inwardZSign * 0.72f), new Vector3(0.28f, 0.20f, 0.28f), glowMat);
            CreatePrimitive(root.transform, "Base", PrimitiveType.Cylinder, new Vector3(0f, -0.44f, inwardZSign * 0.72f), new Vector3(0.32f, 0.04f, 0.32f), ironMat);

            CreatePointLight(root.transform, "Light", new Vector3(0f, -0.30f, inwardZSign * 0.85f), lightColor, intensity, range);
        }

        private static void CreateLampPost(
            Transform parent,
            string name,
            Vector3 groundPos,
            float yawDegrees,
            Material woodMat,
            Material ironMat,
            Material glowMat,
            Color lightColor,
            float intensity,
            float range)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            const float postHeight = 3.8f;
            CreatePrimitive(root.transform, "BasePlinth", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(0.46f, 0.36f, 0.46f), ironMat);
            GameObject post = CreatePrimitive(root.transform, "Post", PrimitiveType.Cube, new Vector3(0f, postHeight * 0.5f, 0f), new Vector3(0.24f, postHeight, 0.24f), woodMat);
            var col = post.AddComponent<BoxCollider>();
            col.size = Vector3.one;

            CreatePrimitive(root.transform, "CrossArm", PrimitiveType.Cube, new Vector3(0f, postHeight - 0.18f, 0.32f), new Vector3(0.14f, 0.14f, 0.90f), woodMat);
            CreatePrimitive(root.transform, "LanternCap", PrimitiveType.Cylinder, new Vector3(0f, postHeight - 0.30f, 0.65f), new Vector3(0.46f, 0.06f, 0.46f), ironMat);
            CreatePrimitive(root.transform, "LanternGlow", PrimitiveType.Cylinder, new Vector3(0f, postHeight - 0.56f, 0.65f), new Vector3(0.30f, 0.22f, 0.30f), glowMat);
            CreatePrimitive(root.transform, "LanternBottom", PrimitiveType.Cylinder, new Vector3(0f, postHeight - 0.80f, 0.65f), new Vector3(0.36f, 0.04f, 0.36f), ironMat);

            CreatePointLight(root.transform, "Light", new Vector3(0f, postHeight - 0.60f, 0.65f), lightColor, intensity, range);
        }

        private static GameObject CreatePrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            go.isStatic = true;

            var col = go.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.DestroyImmediate(col);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
        }

        private static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.SetColor("_EmissionColor", emission);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
