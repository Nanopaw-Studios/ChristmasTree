using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChristmasTree.Networking;
using ChristmasTree.Nursery;
using CsgBrush;
using CsgBrush.Editor;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChristmasTree.Editor
{
    public static class TreeNurserySetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string MatFolder = "Assets/Materials";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string DefaultPrefabsPath = "Assets/DefaultPrefabObjects.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";

        private class NurseryAssets
        {
            public Material WarehouseWall;
            public Material WoodCrate;
            public Material CabinWood;
            public Material Bark;
            public Material PineDark;
            public Material PineSnowTip;
            public Material NurseryPineDeep;
            public Material NurseryPineFresh;
            public Material NurseryPineTip;
            public Material SnowCap;
            public Material StandRed;
            public Material SwitchMetal;
            public Material Soil;
            public Material PlotHighlight;
            public Material WaterCan;
            public Material AxeSteel;
            public Material AxeHandle;
            public Material ShearsGrip;
            public Material SawHandle;
            public Material LockedCage;
            public Material SaplingPot;
            public Material TagSmall;
            public Material TagMedium;
            public Material TagLarge;
            public Material WaterDrop;
            public Material WoodChip;
            public Material SnowParticle;
            public Material HangingLightMat;
            public Mesh PineBoughMesh;
            public Mesh NurseryTrunkMesh;
            public Mesh HangingLightMesh;
            public GrabbableItem BranchSmall;
            public GrabbableItem BranchMedium;
            public GrabbableItem BranchLarge;
            public GrabbableItem SaplingSmall;
            public GrabbableItem SaplingMedium;
            public GrabbableItem SaplingLarge;
            public GrabbableItem WateringCanPrefab;
            public GrabbableItem ButterKnifePrefab;
            public GrabbableItem PruningShearsPrefab;
            public GrabbableItem HandSawPrefab;
            public GrabbableItem AxePrefab;
            public PhysicsMaterial SledSkidPhysMat;
            public PhysicsMaterial SledCargoPhysMat;
            public BranchSled BranchSledPrefab;
        }

        [MenuItem("Tools/Christmas Tree/Setup Tree Nursery & Branch Collection")]
        public static void SetupAll()
        {
            Scene active = EditorSceneManager.GetActiveScene();
            Scene scene = active.path == ScenePath
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            NurseryAssets assets = LoadAndCreateAssets();
            BuildCsgNurseryWing(assets);
            SetupNurserySnowExclusion();
            ReplaceBranchCratesWithSaplingCrates(assets);
            BuildNurseryArea(assets);
            UpdateHudIntroText();
            EnsureNurseryAudio();
            RegisterNetworkPrefabsAndSceneObjects(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[TreeNurserySetup] Built Nursery Wing, Dirt Plots, Sapling Crates, Watering Can, Cutting Tools, Progression, and FishNet registration.");
        }

        private static NurseryAssets LoadAndCreateAssets()
        {
            var a = new NurseryAssets
            {
                WarehouseWall = AssetDatabase.LoadAssetAtPath<Material>("Assets/Textures/Metal/Warehouse/Materials/CorrugatedSteel005_1K-PNG_Color.mat"),
                WoodCrate = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_WoodCrate.mat"),
                CabinWood = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_CabinWood.mat"),
                Bark = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_Bark.mat"),
                PineDark = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_PineDark.mat"),
                PineSnowTip = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_PineSnowTip.mat"),
                SnowCap = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_SnowCap.mat"),
                StandRed = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_StandRed.mat"),
                SwitchMetal = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_SwitchMetal.mat"),
                SnowParticle = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_SnowParticle.mat"),
                HangingLightMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Textures/Hanging Light/Materials/haging light_hanging light_AlbedoTransparency.mat"),
                PineBoughMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Meshes/PineBoughMesh.asset"),
                BranchSmall = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Branch_Small.prefab")?.GetComponent<GrabbableItem>(),
                BranchMedium = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Branch_Medium.prefab")?.GetComponent<GrabbableItem>(),
                BranchLarge = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Branch_Large.prefab")?.GetComponent<GrabbableItem>(),
            };

            GameObject hangingLightObj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/HangingLight.fbx");
            if (hangingLightObj != null)
            {
                MeshFilter mf = hangingLightObj.GetComponentInChildren<MeshFilter>(true);
                if (mf != null)
                    a.HangingLightMesh = mf.sharedMesh;
            }

            a.PineBoughMesh = UpdatePineBoughMeshInPlace(a.PineBoughMesh);
            a.NurseryTrunkMesh = CreateOrUpdateNurseryTrunkMesh();

            a.NurseryPineDeep = CreateOrUpdateFoliageMat("Mat_NurseryPineDeep", new Color(0.08f, 0.30f, 0.14f), 0.24f, new Color(0.32f, 0.78f, 0.26f));
            a.NurseryPineFresh = CreateOrUpdateFoliageMat("Mat_NurseryPineFresh", new Color(0.14f, 0.44f, 0.19f), 0.24f, new Color(0.45f, 0.90f, 0.30f));
            a.NurseryPineTip = CreateOrUpdateFoliageMat("Mat_NurseryPineTip", new Color(0.22f, 0.56f, 0.24f), 0.26f, new Color(0.55f, 0.94f, 0.34f));

            a.Soil = CreateOrUpdateLitMat("Mat_NurserySoil", new Color(0.36f, 0.24f, 0.14f), 0.10f, 0f, false);
            a.PlotHighlight = CreateOrUpdateTransparentMat("Mat_PlotHighlight", new Color(0.45f, 0.95f, 0.55f, 0.55f));
            a.WaterCan = CreateOrUpdateLitMat("Mat_WaterCan", new Color(0.22f, 0.58f, 0.44f), 0.62f, 0.35f, true);
            a.AxeSteel = CreateOrUpdateLitMat("Mat_AxeSteel", new Color(0.76f, 0.80f, 0.86f), 0.80f, 0.88f, true);
            a.AxeHandle = CreateOrUpdateLitMat("Mat_AxeHandle", new Color(0.50f, 0.29f, 0.14f), 0.24f, 0f, true);
            a.ShearsGrip = CreateOrUpdateLitMat("Mat_ShearsGrip", new Color(0.14f, 0.56f, 0.30f), 0.35f, 0f, true);
            a.SawHandle = CreateOrUpdateLitMat("Mat_SawHandle", new Color(0.86f, 0.38f, 0.12f), 0.30f, 0f, true);
            a.LockedCage = CreateOrUpdateTransparentMat("Mat_LockedToolCage", new Color(0.95f, 0.28f, 0.22f, 0.26f));
            a.SaplingPot = CreateOrUpdateLitMat("Mat_SaplingPot", new Color(0.68f, 0.34f, 0.18f), 0.28f, 0f, true);
            a.TagSmall = CreateOrUpdateLitMat("Mat_SaplingTagSmall", new Color(0.25f, 0.85f, 0.36f), 0.45f, 0f, true);
            a.TagMedium = CreateOrUpdateLitMat("Mat_SaplingTagMedium", new Color(0.95f, 0.78f, 0.18f), 0.45f, 0f, true);
            a.TagLarge = CreateOrUpdateLitMat("Mat_SaplingTagLarge", new Color(0.90f, 0.22f, 0.22f), 0.45f, 0f, true);

            Texture2D softTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/SnowflakeTex.asset");
            a.WaterDrop = CreateOrUpdateParticleMat("Mat_WaterDrop", softTex, new Color(0.45f, 0.82f, 1.0f, 0.85f));
            a.WoodChip = CreateOrUpdateParticleMat("Mat_WoodChip", softTex, new Color(0.76f, 0.56f, 0.32f, 0.92f));

            a.SaplingSmall = CreateSaplingPrefab("Sapling_Small", "Small Sapling", TreeSize.Small, 0.72f, 1, a.TagSmall, a);
            a.SaplingMedium = CreateSaplingPrefab("Sapling_Medium", "Medium Sapling", TreeSize.Medium, 0.95f, 2, a.TagMedium, a);
            a.SaplingLarge = CreateSaplingPrefab("Sapling_Large", "Large Sapling", TreeSize.Large, 1.20f, 3, a.TagLarge, a);
            a.WateringCanPrefab = CreateWateringCanPrefab(a);
            a.ButterKnifePrefab = CreateButterKnifePrefab(a);
            a.PruningShearsPrefab = CreatePruningShearsPrefab(a);
            a.HandSawPrefab = CreateHandSawPrefab(a);
            a.AxePrefab = CreateAxePrefab(a);

            a.SledSkidPhysMat = CreateOrUpdatePhysMat("PhysMat_SledSkid", 0.04f, 0.04f, PhysicsMaterialCombine.Minimum);
            a.SledCargoPhysMat = CreateOrUpdatePhysMat("PhysMat_SledCargoBed", 0.95f, 0.95f, PhysicsMaterialCombine.Maximum);
            ApplyPortableBranchScale(a.BranchSmall, 0.20f);
            ApplyPortableBranchScale(a.BranchMedium, 0.16f);
            ApplyPortableBranchScale(a.BranchLarge, 0.13f);
            a.BranchSledPrefab = CreateBranchSledPrefab(a);

            return a;
        }

        private static Material CreateOrUpdateLitMat(string matName, Color baseColor, float smoothness, float metallic, bool objectSpace)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Custom/TriplanarLit")
                         ?? Shader.Find("Universal Render Pipeline/Lit");

            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_ObjectSpace"))
                mat.SetFloat("_ObjectSpace", objectSpace ? 1f : 0f);
            if (mat.HasProperty("_TriplanarScale"))
                mat.SetFloat("_TriplanarScale", objectSpace ? 0.75f : 0.35f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentMat(string matName, Color color)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateParticleMat(string matName, Texture2D tex, Color color)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            if (tex != null)
                mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateFoliageMat(string matName, Color baseColor, float smoothness, Color sssColor)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Custom/FoliageSSS")
                         ?? Shader.Find("Universal Render Pipeline/Lit");

            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_SSSColor"))
                mat.SetColor("_SSSColor", sssColor);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh UpdatePineBoughMeshInPlace(Mesh existing)
        {
            const string path = "Assets/Meshes/PineBoughMesh.asset";
            Mesh mesh = existing;
            if (mesh == null)
            {
                mesh = new Mesh { name = "PineBoughMesh" };
                AssetDatabase.CreateAsset(mesh, path);
            }

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            AddSculptedFrond(verts, tris, uvs, new Vector3(0f, 0f, 0.00f), Quaternion.Euler(4f, 0f, 0f), 1.00f, 0.16f, 0.065f);
            AddSculptedFrond(verts, tris, uvs, new Vector3(0f, 0.05f, 0.14f), Quaternion.Euler(-8f, 0f, 0f), 0.56f, 0.15f, 0.055f);

            AddSculptedFrond(verts, tris, uvs, new Vector3(-0.04f, 0.01f, 0.06f), Quaternion.Euler(6f, -44f, 10f), 0.48f, 0.135f, 0.048f);
            AddSculptedFrond(verts, tris, uvs, new Vector3(0.04f, 0.01f, 0.06f), Quaternion.Euler(6f, 44f, -10f), 0.48f, 0.135f, 0.048f);

            AddSculptedFrond(verts, tris, uvs, new Vector3(-0.03f, 0.02f, 0.25f), Quaternion.Euler(4f, -38f, 8f), 0.46f, 0.125f, 0.045f);
            AddSculptedFrond(verts, tris, uvs, new Vector3(0.03f, 0.02f, 0.25f), Quaternion.Euler(4f, 38f, -8f), 0.46f, 0.125f, 0.045f);

            AddSculptedFrond(verts, tris, uvs, new Vector3(-0.02f, 0.02f, 0.46f), Quaternion.Euler(2f, -30f, 6f), 0.40f, 0.110f, 0.040f);
            AddSculptedFrond(verts, tris, uvs, new Vector3(0.02f, 0.02f, 0.46f), Quaternion.Euler(2f, 30f, -6f), 0.40f, 0.110f, 0.040f);

            AddSculptedFrond(verts, tris, uvs, new Vector3(-0.01f, 0.01f, 0.68f), Quaternion.Euler(-2f, -20f, 4f), 0.30f, 0.085f, 0.032f);
            AddSculptedFrond(verts, tris, uvs, new Vector3(0.01f, 0.01f, 0.68f), Quaternion.Euler(-2f, 20f, -4f), 0.30f, 0.085f, 0.032f);

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddSculptedFrond(
            List<Vector3> verts,
            List<int> tris,
            List<Vector2> uvs,
            Vector3 origin,
            Quaternion rot,
            float length,
            float maxWidth,
            float thickness)
        {
            const int segments = 4;
            Vector3[] topPts = new Vector3[segments + 1];
            Vector3[] botPts = new Vector3[segments + 1];
            Vector3[] leftPts = new Vector3[segments + 1];
            Vector3[] rightPts = new Vector3[segments + 1];

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float z = t * length;
                float archY = Mathf.Sin(t * Mathf.PI) * 0.045f * length - (t * t) * 0.06f * length;
                float wProfile = t >= 0.99f ? 0f : maxWidth * (0.28f + 0.72f * Mathf.Sin(Mathf.Pow(t, 0.65f) * Mathf.PI));
                float hProfile = t >= 0.99f ? 0f : thickness * (1f - t * 0.78f);

                topPts[i] = origin + rot * new Vector3(0f, archY + hProfile, z);
                botPts[i] = origin + rot * new Vector3(0f, archY - hProfile * 0.75f, z);
                leftPts[i] = origin + rot * new Vector3(-wProfile, archY - hProfile * 0.1f, z);
                rightPts[i] = origin + rot * new Vector3(wProfile, archY - hProfile * 0.1f, z);
            }

            AddTriFlat(verts, tris, uvs, topPts[0], rightPts[0], botPts[0]);
            AddTriFlat(verts, tris, uvs, topPts[0], botPts[0], leftPts[0]);

            for (int i = 0; i < segments; i++)
            {
                if (i == segments - 1)
                {
                    Vector3 tip = topPts[segments];
                    AddTriFlat(verts, tris, uvs, topPts[i], leftPts[i], tip);
                    AddTriFlat(verts, tris, uvs, topPts[i], tip, rightPts[i]);
                    AddTriFlat(verts, tris, uvs, botPts[i], tip, leftPts[i]);
                    AddTriFlat(verts, tris, uvs, botPts[i], rightPts[i], tip);
                }
                else
                {
                    AddQuadFlat(verts, tris, uvs, topPts[i], leftPts[i], leftPts[i + 1], topPts[i + 1]);
                    AddQuadFlat(verts, tris, uvs, topPts[i], topPts[i + 1], rightPts[i + 1], rightPts[i]);
                    AddQuadFlat(verts, tris, uvs, botPts[i], botPts[i + 1], leftPts[i + 1], leftPts[i]);
                    AddQuadFlat(verts, tris, uvs, botPts[i], rightPts[i], rightPts[i + 1], botPts[i + 1]);
                }
            }
        }

        private static Mesh CreateOrUpdateNurseryTrunkMesh()
        {
            const string path = "Assets/Meshes/NurseryTrunkMesh.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "NurseryTrunkMesh" };
                AssetDatabase.CreateAsset(mesh, path);
            }

            const int sides = 10;
            const int rings = 4;
            const float baseR = 1.0f;
            const float topR = 0.18f;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            for (int r = 0; r < rings; r++)
            {
                float t0 = (float)r / rings;
                float t1 = (float)(r + 1) / rings;
                float r0 = Mathf.Lerp(baseR, topR, t0);
                float r1 = Mathf.Lerp(baseR, topR, t1);

                for (int s = 0; s < sides; s++)
                {
                    float a0 = (float)s / sides * Mathf.PI * 2f;
                    float a1 = (float)(s + 1) / sides * Mathf.PI * 2f;
                    Vector3 p00 = new Vector3(Mathf.Cos(a0) * r0, t0, Mathf.Sin(a0) * r0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a1) * r0, t0, Mathf.Sin(a1) * r0);
                    Vector3 p01 = new Vector3(Mathf.Cos(a0) * r1, t1, Mathf.Sin(a0) * r1);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1) * r1, t1, Mathf.Sin(a1) * r1);
                    AddQuadFlat(verts, tris, uvs, p00, p01, p11, p10);
                }
            }

            Vector3 topCenter = new Vector3(0f, 1f, 0f);
            Vector3 botCenter = Vector3.zero;
            for (int s = 0; s < sides; s++)
            {
                float a0 = (float)s / sides * Mathf.PI * 2f;
                float a1 = (float)(s + 1) / sides * Mathf.PI * 2f;
                AddTriFlat(verts, tris, uvs,
                    topCenter,
                    new Vector3(Mathf.Cos(a1) * topR, 1f, Mathf.Sin(a1) * topR),
                    new Vector3(Mathf.Cos(a0) * topR, 1f, Mathf.Sin(a0) * topR));
                AddTriFlat(verts, tris, uvs,
                    botCenter,
                    new Vector3(Mathf.Cos(a0) * baseR, 0f, Mathf.Sin(a0) * baseR),
                    new Vector3(Mathf.Cos(a1) * baseR, 0f, Mathf.Sin(a1) * baseR));
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddTriFlat(List<Vector3> verts, List<int> tris, List<Vector2> uvs, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        private static void AddQuadFlat(List<Vector3> verts, List<int> tris, List<Vector2> uvs, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTriFlat(verts, tris, uvs, a, b, c);
            AddTriFlat(verts, tris, uvs, a, c, d);
        }

        private static GrabbableItem CreateSaplingPrefab(
            string prefabName,
            string displayName,
            TreeSize size,
            float heightScale,
            int tierCount,
            Material tagMat,
            NurseryAssets assets)
        {
            GameObject root = new GameObject(prefabName);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.15f;
            rb.linearDamping = 0.7f;
            rb.angularDamping = 0.85f;

            float totalH = 0.95f * heightScale;
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, totalH * 0.5f, 0f);
            col.size = new Vector3(0.55f * heightScale, totalH, 0.55f * heightScale);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject pot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pot.name = "Pot";
            UnityEngine.Object.DestroyImmediate(pot.GetComponent<Collider>());
            pot.transform.SetParent(visual.transform, false);
            pot.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            pot.transform.localScale = new Vector3(0.36f, 0.14f, 0.36f);
            pot.GetComponent<MeshRenderer>().sharedMaterial = assets.SaplingPot;

            GameObject potSoil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            potSoil.name = "PotSoil";
            UnityEngine.Object.DestroyImmediate(potSoil.GetComponent<Collider>());
            potSoil.transform.SetParent(visual.transform, false);
            potSoil.transform.localPosition = new Vector3(0f, 0.27f, 0f);
            potSoil.transform.localScale = new Vector3(0.32f, 0.02f, 0.32f);
            potSoil.GetComponent<MeshRenderer>().sharedMaterial = assets.Soil;

            GameObject tagBand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tagBand.name = "SizeBand";
            UnityEngine.Object.DestroyImmediate(tagBand.GetComponent<Collider>());
            tagBand.transform.SetParent(visual.transform, false);
            tagBand.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            tagBand.transform.localScale = new Vector3(0.38f, 0.035f, 0.38f);
            tagBand.GetComponent<MeshRenderer>().sharedMaterial = tagMat;

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Stem";
            UnityEngine.Object.DestroyImmediate(stem.GetComponent<Collider>());
            stem.transform.SetParent(visual.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0.26f + 0.34f * heightScale, 0f);
            stem.transform.localScale = new Vector3(0.06f * heightScale, 0.34f * heightScale, 0.06f * heightScale);
            stem.GetComponent<MeshRenderer>().sharedMaterial = assets.Bark;

            for (int t = 0; t < tierCount; t++)
            {
                float y = 0.40f * heightScale + t * 0.24f * heightScale;
                float bScale = Mathf.Lerp(0.46f, 0.28f, tierCount == 1 ? 0f : (float)t / (tierCount - 1)) * heightScale;
                Material bMat = t == tierCount - 1 ? assets.NurseryPineTip : (t == 0 ? assets.NurseryPineDeep : assets.NurseryPineFresh);
                for (int b = 0; b < 6; b++)
                {
                    float ang = b * 60f + t * 30f;
                    GameObject bough = CreateMeshObject($"Bough_{t}_{b}", assets.PineBoughMesh, bMat, visual.transform);
                    bough.transform.localPosition = new Vector3(0f, y, 0f);
                    bough.transform.localRotation = Quaternion.Euler(-16f, ang, 0f);
                    bough.transform.localScale = Vector3.one * bScale;
                }
            }

            GameObject topTuft = CreateMeshObject("CrownTip", assets.PineBoughMesh, assets.NurseryPineTip, visual.transform);
            topTuft.transform.localPosition = new Vector3(0f, 0.34f * heightScale + tierCount * 0.24f * heightScale, 0f);
            topTuft.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            topTuft.transform.localScale = Vector3.one * (0.28f * heightScale);

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                displayName,
                ItemCategory.Sapling,
                SocketType.None,
                new Vector3(0.34f, -0.24f, 1.0f),
                Vector3.zero,
                8.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>(),
                1f);

            SaplingItem sap = root.AddComponent<SaplingItem>();
            sap.Configure(size);

            return SaveNetworkItemPrefab(root, prefabName);
        }

        private static GrabbableItem CreateWateringCanPrefab(NurseryAssets assets)
        {
            GameObject root = new GameObject("WateringCan");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.4f;
            rb.linearDamping = 0.7f;
            rb.angularDamping = 0.85f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.24f, 0.05f);
            col.size = new Vector3(0.46f, 0.48f, 0.82f);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body";
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.22f, -0.05f);
            body.transform.localScale = new Vector3(0.40f, 0.22f, 0.40f);
            body.GetComponent<MeshRenderer>().sharedMaterial = assets.WaterCan;

            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "TopRim";
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            rim.transform.SetParent(visual.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.44f, -0.05f);
            rim.transform.localScale = new Vector3(0.24f, 0.02f, 0.24f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = assets.SwitchMetal;

            GameObject spout = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spout.name = "Spout";
            UnityEngine.Object.DestroyImmediate(spout.GetComponent<Collider>());
            spout.transform.SetParent(visual.transform, false);
            spout.transform.localPosition = new Vector3(0f, 0.29f, 0.24f);
            spout.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            spout.transform.localScale = new Vector3(0.08f, 0.22f, 0.08f);
            spout.GetComponent<MeshRenderer>().sharedMaterial = assets.WaterCan;

            GameObject rose = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rose.name = "Nozzle";
            UnityEngine.Object.DestroyImmediate(rose.GetComponent<Collider>());
            rose.transform.SetParent(visual.transform, false);
            rose.transform.localPosition = new Vector3(0f, 0.43f, 0.42f);
            rose.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            rose.transform.localScale = new Vector3(0.15f, 0.04f, 0.15f);
            rose.GetComponent<MeshRenderer>().sharedMaterial = assets.StandRed;

            GameObject handleTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handleTop.name = "HandleTop";
            UnityEngine.Object.DestroyImmediate(handleTop.GetComponent<Collider>());
            handleTop.transform.SetParent(visual.transform, false);
            handleTop.transform.localPosition = new Vector3(0f, 0.54f, -0.14f);
            handleTop.transform.localScale = new Vector3(0.06f, 0.05f, 0.30f);
            handleTop.GetComponent<MeshRenderer>().sharedMaterial = assets.WaterCan;

            GameObject handleBack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handleBack.name = "HandleBack";
            UnityEngine.Object.DestroyImmediate(handleBack.GetComponent<Collider>());
            handleBack.transform.SetParent(visual.transform, false);
            handleBack.transform.localPosition = new Vector3(0f, 0.34f, -0.28f);
            handleBack.transform.localScale = new Vector3(0.06f, 0.40f, 0.05f);
            handleBack.GetComponent<MeshRenderer>().sharedMaterial = assets.WaterCan;

            GameObject sprayObj = new GameObject("WaterSprayFX");
            sprayObj.transform.SetParent(visual.transform, false);
            sprayObj.transform.localPosition = new Vector3(0f, 0.43f, 0.46f);
            sprayObj.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            ParticleSystem ps = sprayObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.gravityModifier = 0.85f;
            main.startColor = new Color(0.55f, 0.88f, 1f, 0.9f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.06f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.WaterDrop;

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                "Watering Can",
                ItemCategory.Tool,
                SocketType.None,
                new Vector3(0.36f, -0.22f, 1.0f),
                Vector3.zero,
                8.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>(),
                1f);

            NurseryTool tool = root.AddComponent<NurseryTool>();
            tool.Configure(NurseryToolType.WateringCan, item, ps, Vector3.zero, Quaternion.identity);

            return SaveNetworkItemPrefab(root, "WateringCan");
        }

        private static PhysicsMaterial CreateOrUpdatePhysMat(string assetName, float dynamicFric, float staticFric, PhysicsMaterialCombine combine)
        {
            string path = $"{MatFolder}/{assetName}.physicMaterial";
            PhysicsMaterial pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial(assetName);
                AssetDatabase.CreateAsset(pm, path);
            }
            pm.dynamicFriction = dynamicFric;
            pm.staticFriction = staticFric;
            pm.bounciness = 0.05f;
            pm.frictionCombine = combine;
            pm.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        private static void ApplyPortableBranchScale(GrabbableItem branchPrefab, float portableScale)
        {
            if (branchPrefab == null)
                return;
            var so = new SerializedObject(branchPrefab);
            var prop = so.FindProperty("heldScaleMultiplier");
            if (prop != null && !Mathf.Approximately(prop.floatValue, portableScale))
            {
                prop.floatValue = portableScale;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(branchPrefab);
            }
        }

        private static BranchSled CreateBranchSledPrefab(NurseryAssets assets)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject root = new GameObject("ElfBranchSled");

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 12f;
            rb.linearDamping = 2.8f;
            rb.angularDamping = 3.5f;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            float[] runnerX = { -0.78f, 0.78f };
            for (int i = 0; i < runnerX.Length; i++)
            {
                GameObject skid = GameObject.CreatePrimitive(PrimitiveType.Cube);
                skid.name = $"SkiRunner_{i}";
                skid.transform.SetParent(root.transform, false);
                skid.transform.localPosition = new Vector3(runnerX[i], 0.08f, 0f);
                skid.transform.localScale = new Vector3(0.14f, 0.16f, 3.05f);
                skid.GetComponent<MeshRenderer>().sharedMaterial = assets.SwitchMetal;
                if (assets.SledSkidPhysMat != null)
                    skid.GetComponent<BoxCollider>().sharedMaterial = assets.SledSkidPhysMat;
            }

            GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "CargoBedFloor";
            bed.transform.SetParent(root.transform, false);
            bed.transform.localPosition = new Vector3(0f, 0.21f, 0f);
            bed.transform.localScale = new Vector3(1.95f, 0.10f, 2.85f);
            bed.GetComponent<MeshRenderer>().sharedMaterial = assets.WoodCrate;
            if (assets.SledCargoPhysMat != null)
                bed.GetComponent<BoxCollider>().sharedMaterial = assets.SledCargoPhysMat;

            GameObject leftWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leftWall.name = "WallLeft";
            leftWall.transform.SetParent(root.transform, false);
            leftWall.transform.localPosition = new Vector3(-0.98f, 0.48f, 0f);
            leftWall.transform.localScale = new Vector3(0.10f, 0.46f, 2.85f);
            leftWall.GetComponent<MeshRenderer>().sharedMaterial = assets.StandRed;

            GameObject rightWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightWall.name = "WallRight";
            rightWall.transform.SetParent(root.transform, false);
            rightWall.transform.localPosition = new Vector3(0.98f, 0.48f, 0f);
            rightWall.transform.localScale = new Vector3(0.10f, 0.46f, 2.85f);
            rightWall.GetComponent<MeshRenderer>().sharedMaterial = assets.StandRed;

            GameObject rearWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rearWall.name = "WallRear";
            rearWall.transform.SetParent(root.transform, false);
            rearWall.transform.localPosition = new Vector3(0f, 0.44f, -1.42f);
            rearWall.transform.localScale = new Vector3(2.05f, 0.38f, 0.10f);
            rearWall.GetComponent<MeshRenderer>().sharedMaterial = assets.CabinWood;

            GameObject frontWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frontWall.name = "WallFront";
            frontWall.transform.SetParent(root.transform, false);
            frontWall.transform.localPosition = new Vector3(0f, 0.48f, 1.42f);
            frontWall.transform.localScale = new Vector3(2.05f, 0.46f, 0.10f);
            frontWall.GetComponent<MeshRenderer>().sharedMaterial = assets.CabinWood;

            GameObject hitchBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hitchBar.name = "TowHitchHandle";
            hitchBar.transform.SetParent(root.transform, false);
            hitchBar.transform.localPosition = new Vector3(0f, 0.56f, 1.56f);
            hitchBar.transform.localScale = new Vector3(0.75f, 0.12f, 0.18f);
            hitchBar.GetComponent<MeshRenderer>().sharedMaterial = assets.SwitchMetal;

            GameObject hitchPt = new GameObject("HitchPoint");
            hitchPt.transform.SetParent(root.transform, false);
            hitchPt.transform.localPosition = new Vector3(0f, 0.56f, 1.66f);

            LineRenderer rope = root.AddComponent<LineRenderer>();
            rope.useWorldSpace = true;
            rope.positionCount = 2;
            rope.startWidth = 0.04f;
            rope.endWidth = 0.03f;
            rope.numCapVertices = 4;
            rope.sharedMaterial = assets.StandRed;
            rope.enabled = false;

            CreateWorldLabel(
                root.transform,
                new Vector3(0f, 0.92f, 1.48f),
                "BRANCH SLED",
                font,
                new Vector2(1.25f, 0.36f),
                26,
                Color.white,
                new Color(0.55f, 0.14f, 0.14f, 0.92f),
                180f);

            BranchSled sled = root.AddComponent<BranchSled>();
            sled.Configure(rb, hitchPt.transform, rope);

            if (root.GetComponent<NetworkObject>() == null)
                root.AddComponent<NetworkObject>();
            if (!root.TryGetComponent<NetworkTransform>(out NetworkTransform nt))
                nt = root.AddComponent<NetworkTransform>();
            nt.SetSynchronizeScale(false);

            string path = $"{PrefabFolder}/ElfBranchSled.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<BranchSled>();
        }

        private static GrabbableItem CreateButterKnifePrefab(NurseryAssets assets)
        {
            GameObject visual = new GameObject("Visual");
            CreateVisualBox("Handle", visual.transform, assets.CabinWood, new Vector3(0f, 0.11f, 0f), new Vector3(0.05f, 0.22f, 0.06f));
            CreateVisualBox("Bolster", visual.transform, assets.SwitchMetal, new Vector3(0f, 0.23f, 0f), new Vector3(0.055f, 0.03f, 0.065f));
            CreateVisualBox("Blade", visual.transform, assets.AxeSteel, new Vector3(0f, 0.39f, 0.005f), new Vector3(0.018f, 0.30f, 0.075f));
            CreateVisualBox("RoundedTip", visual.transform, assets.AxeSteel, new Vector3(0f, 0.54f, 0.005f), new Vector3(0.016f, 0.04f, 0.055f));

            return BuildCuttingToolPrefab(
                "ButterKnife",
                "Butter Knife",
                NurseryToolType.ButterKnife,
                0.7f,
                new Vector3(0f, 0.28f, 0f),
                new Vector3(0.14f, 0.58f, 0.16f),
                new Vector3(0.32f, -0.18f, 0.85f),
                new Vector3(58f, -12f, 0f),
                11.0f,
                visual);
        }

        private static GrabbableItem CreatePruningShearsPrefab(NurseryAssets assets)
        {
            GameObject visual = new GameObject("Visual");
            CreateVisualBox("GripLeft", visual.transform, assets.ShearsGrip, new Vector3(-0.045f, 0.14f, 0f), new Vector3(0.045f, 0.28f, 0.05f), Quaternion.Euler(0f, 0f, -12f));
            CreateVisualBox("GripRight", visual.transform, assets.ShearsGrip, new Vector3(0.045f, 0.14f, 0f), new Vector3(0.045f, 0.28f, 0.05f), Quaternion.Euler(0f, 0f, 12f));
            CreateVisualBox("Pivot", visual.transform, assets.SwitchMetal, new Vector3(0f, 0.27f, 0f), new Vector3(0.065f, 0.05f, 0.055f));
            CreateVisualBox("JawLeft", visual.transform, assets.AxeSteel, new Vector3(-0.02f, 0.39f, 0.01f), new Vector3(0.035f, 0.22f, 0.035f), Quaternion.Euler(0f, 0f, 10f));
            CreateVisualBox("JawRight", visual.transform, assets.AxeSteel, new Vector3(0.02f, 0.39f, -0.01f), new Vector3(0.035f, 0.22f, 0.035f), Quaternion.Euler(0f, 0f, -10f));

            return BuildCuttingToolPrefab(
                "PruningShears",
                "Pruning Shears",
                NurseryToolType.PruningShears,
                0.9f,
                new Vector3(0f, 0.25f, 0f),
                new Vector3(0.18f, 0.52f, 0.16f),
                new Vector3(0.32f, -0.18f, 0.88f),
                new Vector3(64f, -10f, 0f),
                10.0f,
                visual);
        }

        private static GrabbableItem CreateHandSawPrefab(NurseryAssets assets)
        {
            GameObject visual = new GameObject("Visual");
            CreateVisualBox("GripBack", visual.transform, assets.SawHandle, new Vector3(0f, 0.11f, -0.08f), new Vector3(0.06f, 0.22f, 0.055f));
            CreateVisualBox("GripTop", visual.transform, assets.SawHandle, new Vector3(0f, 0.20f, 0f), new Vector3(0.06f, 0.05f, 0.18f));
            CreateVisualBox("GripBottom", visual.transform, assets.SawHandle, new Vector3(0f, 0.02f, 0f), new Vector3(0.06f, 0.05f, 0.18f));
            CreateVisualBox("GripFront", visual.transform, assets.SawHandle, new Vector3(0f, 0.11f, 0.08f), new Vector3(0.065f, 0.22f, 0.06f));
            CreateVisualBox("SawBlade", visual.transform, assets.AxeSteel, new Vector3(0f, 0.12f, 0.42f), new Vector3(0.018f, 0.16f, 0.62f));
            CreateVisualBox("SawTeeth", visual.transform, assets.SwitchMetal, new Vector3(0f, 0.035f, 0.42f), new Vector3(0.022f, 0.025f, 0.60f));

            return BuildCuttingToolPrefab(
                "HandSaw",
                "Hand Saw",
                NurseryToolType.HandSaw,
                1.2f,
                new Vector3(0f, 0.12f, 0.34f),
                new Vector3(0.16f, 0.26f, 0.86f),
                new Vector3(0.34f, -0.20f, 0.90f),
                new Vector3(4f, -6f, 0f),
                9.5f,
                visual);
        }

        private static GameObject CreateVisualBox(string name, Transform parent, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot == default ? Quaternion.identity : localRot;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GrabbableItem BuildCuttingToolPrefab(
            string prefabName,
            string displayName,
            NurseryToolType toolType,
            float mass,
            Vector3 colCenter,
            Vector3 colSize,
            Vector3 holdOffset,
            Vector3 holdEuler,
            float throwForce,
            GameObject visual)
        {
            GameObject root = new GameObject(prefabName);
            visual.transform.SetParent(root.transform, false);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.7f;
            rb.angularDamping = 0.85f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = colCenter;
            col.size = colSize;

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                displayName,
                ItemCategory.Tool,
                SocketType.None,
                holdOffset,
                holdEuler,
                throwForce,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>(),
                1f);

            NurseryTool tool = root.AddComponent<NurseryTool>();
            tool.Configure(toolType, item, null, Vector3.zero, Quaternion.identity);

            return SaveNetworkItemPrefab(root, prefabName);
        }

        private static GrabbableItem CreateAxePrefab(NurseryAssets assets)
        {
            GameObject root = new GameObject("WoodcutterAxe");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.6f;
            rb.linearDamping = 0.7f;
            rb.angularDamping = 0.85f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.50f, 0.06f);
            col.size = new Vector3(0.24f, 1.05f, 0.48f);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "Handle";
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.transform.SetParent(visual.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            handle.transform.localScale = new Vector3(0.08f, 0.96f, 0.10f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = assets.AxeHandle;

            GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            grip.name = "GripWrap";
            UnityEngine.Object.DestroyImmediate(grip.GetComponent<Collider>());
            grip.transform.SetParent(visual.transform, false);
            grip.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            grip.transform.localScale = new Vector3(0.095f, 0.24f, 0.115f);
            grip.GetComponent<MeshRenderer>().sharedMaterial = assets.StandRed;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "AxeHead";
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(visual.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.84f, 0.08f);
            head.transform.localScale = new Vector3(0.11f, 0.24f, 0.34f);
            head.GetComponent<MeshRenderer>().sharedMaterial = assets.AxeSteel;

            GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "BladeEdge";
            UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
            blade.transform.SetParent(visual.transform, false);
            blade.transform.localPosition = new Vector3(0f, 0.84f, 0.25f);
            blade.transform.localScale = new Vector3(0.04f, 0.29f, 0.10f);
            blade.GetComponent<MeshRenderer>().sharedMaterial = assets.AxeSteel;

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                "Woodcutter Axe",
                ItemCategory.Tool,
                SocketType.None,
                new Vector3(0.36f, -0.22f, 0.98f),
                new Vector3(12f, -8f, 0f),
                9.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>(),
                1f);

            NurseryTool tool = root.AddComponent<NurseryTool>();
            tool.Configure(NurseryToolType.Axe, item, null, Vector3.zero, Quaternion.identity);

            return SaveNetworkItemPrefab(root, "WoodcutterAxe");
        }

        private static GrabbableItem SaveNetworkItemPrefab(GameObject root, string prefabName)
        {
            if (root.GetComponent<NetworkObject>() == null)
                root.AddComponent<NetworkObject>();
            if (!root.TryGetComponent<NetworkTransform>(out NetworkTransform nt))
                nt = root.AddComponent<NetworkTransform>();
            nt.SetSynchronizeScale(false);
            if (root.GetComponent<NetworkGrabbable>() == null)
                root.AddComponent<NetworkGrabbable>();

            string path = $"{PrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<GrabbableItem>();
        }

        private static void BuildCsgNurseryWing(NurseryAssets assets)
        {
            RemoveExistingSceneObject("/NurseryWingBrush");
            RemoveExistingSceneObject("/NurseryArchwayCut");

            Brush wing = BrushApi.Create(
                BrushShape.Box,
                new Vector3(76f, 11f, 8f),
                new Vector3(64f, 26f, 60f),
                Quaternion.identity,
                null,
                "NurseryWingBrush",
                false);
            BrushApi.SetOperation(wing, BrushOperation.Add);
            BrushApi.SetHollow(wing, true, 2.0f);
            if (assets.WarehouseWall != null)
                BrushApi.SetMaterial(wing, assets.WarehouseWall);

            Brush archCut = BrushApi.Create(
                BrushShape.Box,
                new Vector3(44f, 6.5f, 8f),
                new Vector3(6f, 13f, 22f),
                Quaternion.identity,
                null,
                "NurseryArchwayCut",
                false);
            BrushApi.SetOperation(archCut, BrushOperation.Subtract);
            if (assets.CabinWood != null)
                BrushApi.SetMaterial(archCut, assets.CabinWood);

            wing.transform.SetAsLastSibling();
            archCut.transform.SetAsLastSibling();
            BrushSync.RequestFullUpdate(wing);
            BrushSync.RequestFullUpdate(archCut);
            BrushApi.ForceUpdate();
        }

        private static void SetupNurserySnowExclusion()
        {
            GameObject snowExRoot = GameObject.Find("/Snow Exclusion");
            if (snowExRoot != null)
            {
                Transform staleChild = snowExRoot.transform.Find("Snow Exclusion (Nursery)");
                if (staleChild != null)
                    UnityEngine.Object.DestroyImmediate(staleChild.gameObject);
            }

            GameObject nurseryEx = GameObject.Find("/Snow Exclusion (Nursery)");
            if (nurseryEx == null)
                nurseryEx = new GameObject("Snow Exclusion (Nursery)");

            nurseryEx.layer = 2;
            nurseryEx.transform.position = new Vector3(76f, 11f, 8f);
            nurseryEx.transform.rotation = Quaternion.identity;
            nurseryEx.transform.localScale = new Vector3(66f, 28f, 62f);

            if (!nurseryEx.TryGetComponent<BoxCollider>(out BoxCollider box))
                box = nurseryEx.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = Vector3.one;

            SnowCoverageManager scm = UnityEngine.Object.FindAnyObjectByType<SnowCoverageManager>();
            if (scm != null)
            {
                var allZones = new List<BoxCollider>();
                if (snowExRoot != null)
                    allZones.AddRange(snowExRoot.GetComponentsInChildren<BoxCollider>(true));
                allZones.Add(box);

                var so = new SerializedObject(scm);
                var prop = so.FindProperty("indoorExclusionZones");
                if (prop != null)
                {
                    prop.ClearArray();
                    for (int i = 0; i < allZones.Count; i++)
                    {
                        prop.InsertArrayElementAtIndex(i);
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = allZones[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(scm);
                }
            }
        }

        private static void ReplaceBranchCratesWithSaplingCrates(NurseryAssets assets)
        {
            GameObject cratesRoot = GameObject.Find("/SupplyCrates");
            if (cratesRoot == null)
                cratesRoot = new GameObject("SupplyCrates");

            if (cratesRoot.GetComponent<NetworkObject>() == null)
                cratesRoot.AddComponent<NetworkObject>();

            string[] oldCrates =
            {
                "Crate_LargeBranches",
                "Crate_MediumBranches",
                "Crate_SmallBranches",
                "Crate_SmallSaplings",
                "Crate_MediumSaplings",
                "Crate_LargeSaplings"
            };
            for (int i = 0; i < oldCrates.Length; i++)
            {
                Transform t = cratesRoot.transform.Find(oldCrates[i]);
                if (t != null)
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
            }

            CreateSaplingCrate(cratesRoot.transform, "Crate_SmallSaplings", "Small Saplings", new Vector3(52f, 0f, -14f), 0f, assets.SaplingSmall, assets);
            CreateSaplingCrate(cratesRoot.transform, "Crate_MediumSaplings", "Medium Saplings", new Vector3(57f, 0f, -14f), 0f, assets.SaplingMedium, assets);
            CreateSaplingCrate(cratesRoot.transform, "Crate_LargeSaplings", "Large Saplings", new Vector3(62f, 0f, -14f), 0f, assets.SaplingLarge, assets);
        }

        private static void CreateSaplingCrate(
            Transform parent,
            string crateName,
            string label,
            Vector3 worldPos,
            float yaw,
            GrabbableItem saplingPrefab,
            NurseryAssets assets)
        {
            GameObject crateObj = new GameObject(crateName);
            crateObj.transform.SetParent(parent, false);
            crateObj.transform.position = worldPos;
            crateObj.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject visual = new GameObject("CrateVisual");
            visual.transform.SetParent(crateObj.transform, false);

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "CrateBox";
            box.transform.SetParent(visual.transform, false);
            box.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            box.transform.localScale = new Vector3(1.25f, 0.9f, 1.25f);
            box.GetComponent<MeshRenderer>().sharedMaterial = assets.WoodCrate;

            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rim.name = "CrateSoilTop";
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            rim.transform.SetParent(visual.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            rim.transform.localScale = new Vector3(1.18f, 0.06f, 1.18f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = assets.Soil;

            GameObject spawnPt = new GameObject("SpawnPoint");
            spawnPt.transform.SetParent(crateObj.transform, false);
            spawnPt.transform.localPosition = new Vector3(0f, 1.35f, 0f);

            if (saplingPrefab != null && saplingPrefab.VisualRoot != null)
            {
                GameObject preview = UnityEngine.Object.Instantiate(saplingPrefab.VisualRoot.gameObject, crateObj.transform);
                preview.name = "CratePreviewProp";
                preview.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                preview.transform.localRotation = Quaternion.Euler(8f, 20f, 0f);
                preview.transform.localScale = Vector3.one * 0.72f;
                foreach (var c in preview.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateWorldLabel(crateObj.transform, new Vector3(0f, 2.05f, 0.01f), label, font, new Vector2(1.85f, 0.50f), 64, Color.white, new Color(0.06f, 0.14f, 0.10f, 0.90f), 180f);
            CreateWorldLabel(crateObj.transform, new Vector3(0f, 2.05f, -0.01f), label, font, new Vector2(1.85f, 0.50f), 64, Color.white, new Color(0.06f, 0.14f, 0.10f, 0.90f), 0f);

            SupplyCrate sc = crateObj.AddComponent<SupplyCrate>();
            sc.Configure(label, new[] { saplingPrefab }, spawnPt.transform, visual.transform);
        }

        private static void BuildNurseryArea(NurseryAssets assets)
        {
            RemoveExistingSceneObject("/NurseryArea");
            GameObject area = new GameObject("NurseryArea");

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildArchwayAndSigns(area.transform, font, assets);
            BuildNurseryLights(area.transform, assets);

            Vector3[] plotPositions =
            {
                new Vector3(66f, 0f, -4f),
                new Vector3(66f, 0f, 20f),
                new Vector3(86f, 0f, -4f),
                new Vector3(86f, 0f, 20f)
            };

            for (int i = 0; i < plotPositions.Length; i++)
                BuildGrowPlot(area.transform, i, plotPositions[i], font, assets);

            BuildToolWorkbench(area.transform, new Vector3(55.5f, 0f, 27.5f), font, assets);

            if (assets.BranchSledPrefab != null)
            {
                GameObject sledInst = (GameObject)PrefabUtility.InstantiatePrefab(assets.BranchSledPrefab.gameObject, area.transform);
                sledInst.name = "ElfBranchSled";
                sledInst.transform.SetPositionAndRotation(new Vector3(53.5f, 0.28f, 12.5f), Quaternion.Euler(0f, 90f, 0f));
            }
        }

        private static void BuildArchwayAndSigns(Transform parent, Font font, NurseryAssets assets)
        {
            GameObject archGroup = new GameObject("ArchwayAndSigns");
            archGroup.transform.SetParent(parent, false);

            CreateWorldLabel(
                archGroup.transform,
                new Vector3(41.85f, 14.2f, 8f),
                "TREE NURSERY ->\nGrow Saplings & Chop Branches",
                font,
                new Vector2(8.4f, 2.4f),
                96,
                new Color(1f, 0.90f, 0.42f),
                new Color(0.06f, 0.12f, 0.08f, 0.92f),
                90f);

            CreateWorldLabel(
                archGroup.transform,
                new Vector3(46.15f, 14.2f, 8f),
                "<- MAIN TREE ROOM",
                font,
                new Vector2(7.2f, 1.8f),
                96,
                Color.white,
                new Color(0.08f, 0.12f, 0.18f, 0.88f),
                -90f);

            GameObject notePost = new GameObject("ElfWorkNotePost");
            notePost.transform.SetParent(archGroup.transform, false);
            notePost.transform.position = new Vector3(-13.5f, 0f, -15f);
            notePost.transform.rotation = Quaternion.Euler(0f, 32f, 0f);

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "SignPost";
            post.transform.SetParent(notePost.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            post.transform.localScale = new Vector3(0.18f, 1.8f, 0.18f);
            post.GetComponent<MeshRenderer>().sharedMaterial = assets.WoodCrate;

            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "SignBoard";
            board.transform.SetParent(notePost.transform, false);
            board.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            board.transform.localScale = new Vector3(2.2f, 1.35f, 0.10f);
            board.GetComponent<MeshRenderer>().sharedMaterial = assets.SnowCap;

            CreateWorldLabel(
                notePost.transform,
                new Vector3(0f, 1.65f, -0.07f),
                "ELF WORK NOTE:\n1) Hold LMB on log to lift!\n2) Visit East Tree Nursery ->\n   Plant Sapling, Water, Wait ~1m, Chop w/ Axe!\n3) Hang Baubles, Lights, Star -> Pull Switch!",
                font,
                new Vector2(2.1f, 1.25f),
                20,
                Color.black,
                new Color(1f, 0.96f, 0.82f, 0.96f),
                0f);
        }

        private static void BuildNurseryLights(Transform parent, NurseryAssets assets)
        {
            GameObject lightsRoot = new GameObject("NurseryLights");
            lightsRoot.transform.SetParent(parent, false);

            Vector3[] positions =
            {
                new Vector3(56f, 21.6f, 8f),
                new Vector3(66f, 21.6f, -4f),
                new Vector3(66f, 21.6f, 20f),
                new Vector3(86f, 21.6f, -4f),
                new Vector3(86f, 21.6f, 20f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject fixture = new GameObject($"NurseryLight_{i}");
                fixture.transform.SetParent(lightsRoot.transform, false);
                fixture.transform.position = positions[i];
                fixture.transform.rotation = Quaternion.Euler(270f, 90f, 0f);

                if (assets.HangingLightMesh != null && assets.HangingLightMat != null)
                {
                    MeshFilter mf = fixture.AddComponent<MeshFilter>();
                    mf.sharedMesh = assets.HangingLightMesh;
                    MeshRenderer mr = fixture.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = assets.HangingLightMat;
                }

                GameObject spotGo = new GameObject("Spot Light");
                spotGo.transform.SetParent(fixture.transform, false);
                spotGo.transform.localPosition = Vector3.zero;
                spotGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Light l = spotGo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1.0f, 0.95f, 0.80f);
                l.intensity = 860f;
                l.range = 64f;
                l.spotAngle = 132f;
                l.shadows = i == 0 ? LightShadows.Soft : LightShadows.None;
            }

            Vector3[] fillPositions =
            {
                new Vector3(64f, 14f, 8f),
                new Vector3(88f, 14f, 8f)
            };
            for (int i = 0; i < fillPositions.Length; i++)
            {
                GameObject fillGo = new GameObject($"NurseryFillLight_{i}");
                fillGo.transform.SetParent(lightsRoot.transform, false);
                fillGo.transform.position = fillPositions[i];
                Light fl = fillGo.AddComponent<Light>();
                fl.type = LightType.Point;
                fl.color = new Color(0.95f, 0.98f, 0.88f);
                fl.intensity = 95f;
                fl.range = 58f;
                fl.shadows = LightShadows.None;
            }
        }

        private static void BuildGrowPlot(Transform parent, int index, Vector3 worldPos, Font font, NurseryAssets assets)
        {
            GameObject plotGo = new GameObject($"TreeGrowPlot_{index + 1}");
            plotGo.transform.SetParent(parent, false);
            plotGo.transform.position = worldPos;

            if (plotGo.GetComponent<NetworkObject>() == null)
                plotGo.AddComponent<NetworkObject>();

            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "TimberFrame";
            frame.transform.SetParent(plotGo.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            frame.transform.localScale = new Vector3(4.3f, 0.44f, 4.3f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = assets.CabinWood;

            GameObject soil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soil.name = "SoilBed";
            soil.transform.SetParent(plotGo.transform, false);
            soil.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            soil.transform.localScale = new Vector3(3.6f, 0.42f, 3.6f);
            MeshRenderer soilMr = soil.GetComponent<MeshRenderer>();
            soilMr.sharedMaterial = assets.Soil;

            GameObject highlight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            highlight.name = "PlantHighlight";
            UnityEngine.Object.DestroyImmediate(highlight.GetComponent<Collider>());
            highlight.transform.SetParent(plotGo.transform, false);
            highlight.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            highlight.transform.localScale = new Vector3(3.8f, 0.05f, 3.8f);
            MeshRenderer highlightMr = highlight.GetComponent<MeshRenderer>();
            highlightMr.sharedMaterial = assets.PlotHighlight;
            highlightMr.enabled = false;

            GameObject attachPt = new GameObject("SaplingAttachPoint");
            attachPt.transform.SetParent(plotGo.transform, false);
            attachPt.transform.localPosition = new Vector3(0f, 0.48f, 0f);

            Text statusLabel = CreateWorldLabel(
                plotGo.transform,
                new Vector3(-2.35f, 1.05f, 0f),
                $"PLOT {index + 1}\nEMPTY — PLANT SAPLING",
                font,
                new Vector2(2.8f, 1.05f),
                46,
                Color.white,
                new Color(0.06f, 0.10f, 0.14f, 0.90f),
                90f);

            ParticleSystem plantFx = CreatePlotParticles(plotGo.transform, "PlantDustFX", assets.WoodChip, new Color(0.55f, 0.38f, 0.22f, 0.9f), 22, 3.5f, 0.14f);
            ParticleSystem waterFx = CreatePlotParticles(plotGo.transform, "WaterSplashFX", assets.WaterDrop, new Color(0.48f, 0.85f, 1f, 0.9f), 32, 4.5f, 0.15f);
            ParticleSystem growFx = CreatePlotParticles(plotGo.transform, "GrowCompleteFX", assets.SnowParticle, new Color(0.45f, 1f, 0.55f, 1f), 42, 6.5f, 0.26f);
            ParticleSystem chopFx = CreatePlotParticles(plotGo.transform, "ChopChipsFX", assets.WoodChip, new Color(0.75f, 0.55f, 0.30f, 0.95f), 28, 5.5f, 0.18f);

            TreeGrowPlot plot = plotGo.AddComponent<TreeGrowPlot>();

            TreeGrowPlot.SizeTreeRig smallRig = BuildTreeRig(plot, plotGo.transform, "SmallTreeRig", TreeSize.Small, 5.2f, 0.30f, 3, 2.5f, 0.28f, assets);
            TreeGrowPlot.SizeTreeRig mediumRig = BuildTreeRig(plot, plotGo.transform, "MediumTreeRig", TreeSize.Medium, 7.0f, 0.38f, 4, 3.2f, 0.24f, assets);
            TreeGrowPlot.SizeTreeRig largeRig = BuildTreeRig(plot, plotGo.transform, "LargeTreeRig", TreeSize.Large, 8.8f, 0.48f, 5, 3.9f, 0.20f, assets);

            plot.Configure(
                $"Plot {index + 1}",
                attachPt.transform,
                soilMr,
                highlightMr,
                statusLabel,
                plantFx,
                waterFx,
                growFx,
                chopFx,
                assets.BranchSmall,
                assets.BranchMedium,
                assets.BranchLarge,
                smallRig,
                mediumRig,
                largeRig);
        }

        private static TreeGrowPlot.SizeTreeRig BuildTreeRig(
            TreeGrowPlot plot,
            Transform plotRoot,
            string rigName,
            TreeSize size,
            float trunkHeight,
            float trunkRadius,
            int branchCount,
            float branchLength,
            float minScale,
            NurseryAssets assets)
        {
            GameObject rigRoot = new GameObject(rigName);
            rigRoot.transform.SetParent(plotRoot, false);
            rigRoot.transform.localPosition = new Vector3(0f, 0.46f, 0f);

            GameObject scaleRoot = new GameObject("ScaleRoot");
            scaleRoot.transform.SetParent(rigRoot.transform, false);

            GameObject trunk = CreateMeshObject("Trunk", assets.NurseryTrunkMesh, assets.Bark, scaleRoot.transform);
            trunk.transform.localPosition = Vector3.zero;
            trunk.transform.localScale = new Vector3(trunkRadius, trunkHeight, trunkRadius);
            CapsuleCollider trunkCol = trunk.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 0.5f, 0f);
            trunkCol.radius = 0.65f;
            trunkCol.height = 1.0f;

            float topBranchY = Mathf.Min(5.0f, trunkHeight - 1.75f);
            float crownBottomY = topBranchY + 0.60f;
            float crownTopY = trunkHeight - 0.22f;
            const int crownTiers = 4;
            for (int ct = 0; ct < crownTiers; ct++)
            {
                float u = (float)ct / (crownTiers - 1);
                float cHeight = Mathf.Lerp(crownBottomY, crownTopY, u);
                float cScale = branchLength * Mathf.Lerp(0.78f, 0.30f, u);
                float cPitch = Mathf.Lerp(16f, 2f, u);
                int cCount = ct < 2 ? 6 : (ct == 2 ? 5 : 4);
                Material cMat = ct == 0 ? assets.NurseryPineDeep : (ct < 3 ? assets.NurseryPineFresh : assets.NurseryPineTip);

                for (int c = 0; c < cCount; c++)
                {
                    float cYaw = c * (360f / cCount) + ct * 28f;
                    GameObject crown = CreateMeshObject($"Crown_{ct}_{c}", assets.PineBoughMesh, cMat, scaleRoot.transform);
                    crown.transform.localPosition = new Vector3(0f, cHeight, 0f);
                    crown.transform.localRotation = Quaternion.Euler(cPitch, cYaw, 0f);
                    crown.transform.localScale = Vector3.one * cScale;
                }
            }

            for (int a = 0; a < 4; a++)
            {
                GameObject apexSide = CreateMeshObject($"CrownApexRing_{a}", assets.PineBoughMesh, assets.NurseryPineTip, scaleRoot.transform);
                apexSide.transform.localPosition = new Vector3(0f, trunkHeight - 0.14f, 0f);
                apexSide.transform.localRotation = Quaternion.Euler(-56f, a * 90f + 15f, 0f);
                apexSide.transform.localScale = Vector3.one * (branchLength * 0.20f);
            }

            GameObject apex = CreateMeshObject("CrownApex", assets.PineBoughMesh, assets.NurseryPineTip, scaleRoot.transform);
            apex.transform.localPosition = new Vector3(0f, trunkHeight - 0.06f, 0f);
            apex.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            apex.transform.localScale = Vector3.one * (branchLength * 0.16f);

            var branches = new HarvestableBranch[branchCount];
            for (int i = 0; i < branchCount; i++)
            {
                float t = branchCount <= 1 ? 0.5f : (float)i / (branchCount - 1);
                float y = Mathf.Lerp(1.85f, topBranchY, t);
                float yaw = i * (360f / branchCount) + 18f;

                GameObject branchRoot = new GameObject($"HarvestBranch_{i}");
                branchRoot.transform.SetParent(scaleRoot.transform, false);
                branchRoot.transform.localPosition = new Vector3(0f, y, 0f);
                branchRoot.transform.localRotation = Quaternion.Euler(10f, yaw, 0f);

                BoxCollider bCol = branchRoot.AddComponent<BoxCollider>();
                bCol.center = new Vector3(0f, 0f, branchLength * 0.5f);
                bCol.size = new Vector3(branchLength * 0.72f, 1.05f, branchLength * 1.02f);

                var renderers = new List<Renderer>();

                GameObject stem = CreateMeshObject("BranchStem", assets.NurseryTrunkMesh, assets.Bark, branchRoot.transform);
                stem.transform.localPosition = Vector3.zero;
                stem.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                stem.transform.localScale = new Vector3(0.11f, branchLength * 0.90f, 0.11f);
                MeshRenderer stemMr = stem.GetComponent<MeshRenderer>();
                renderers.Add(stemMr);

                const int subClusters = 3;
                for (int k = 0; k < subClusters; k++)
                {
                    float kt = (float)k / (subClusters - 1);
                    float z = Mathf.Lerp(branchLength * 0.08f, branchLength * 0.58f, kt);
                    float fScale = Mathf.Lerp(1.18f, 0.78f, kt) * (branchLength * 0.62f);
                    Material sideMat = k == 0 ? assets.NurseryPineDeep : (k == 1 ? assets.NurseryPineFresh : assets.NurseryPineTip);
                    Material topMat = k == 2 ? assets.NurseryPineTip : assets.NurseryPineFresh;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        GameObject bough = CreateMeshObject($"Foliage_{k}_{side}", assets.PineBoughMesh, sideMat, branchRoot.transform);
                        bough.transform.localPosition = new Vector3(side * 0.08f, 0.02f, z);
                        bough.transform.localRotation = Quaternion.Euler(6f, side * 34f, side * -10f);
                        bough.transform.localScale = new Vector3(fScale * 1.05f, fScale * 0.90f, fScale);
                        renderers.Add(bough.GetComponent<MeshRenderer>());
                    }

                    GameObject centerBough = CreateMeshObject($"Foliage_{k}_C", assets.PineBoughMesh, topMat, branchRoot.transform);
                    centerBough.transform.localPosition = new Vector3(0f, 0.08f, z);
                    centerBough.transform.localRotation = Quaternion.Euler(2f, 0f, 0f);
                    centerBough.transform.localScale = new Vector3(fScale * 0.95f, fScale * 0.85f, fScale * 1.08f);
                    renderers.Add(centerBough.GetComponent<MeshRenderer>());
                }

                GameObject cutPt = new GameObject("CutPoint");
                cutPt.transform.SetParent(branchRoot.transform, false);
                cutPt.transform.localPosition = new Vector3(0f, 0f, branchLength * 0.35f);

                HarvestableBranch hb = branchRoot.AddComponent<HarvestableBranch>();
                hb.Configure(plot, i, cutPt.transform, bCol, renderers.ToArray());
                branches[i] = hb;
            }

            rigRoot.SetActive(false);

            return new TreeGrowPlot.SizeTreeRig
            {
                root = rigRoot,
                scaleRoot = scaleRoot.transform,
                trunkCollider = trunkCol,
                branches = branches,
                minScale = minScale,
                maxScale = 1.0f
            };
        }

        private static ParticleSystem CreatePlotParticles(
            Transform parent,
            string objName,
            Material mat,
            Color color,
            int burstCount,
            float speed,
            float size)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
            main.startColor = color;
            main.gravityModifier = 0.45f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.9f;
            if (mat != null)
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static void BuildToolWorkbench(Transform parent, Vector3 worldPos, Font font, NurseryAssets assets)
        {
            GameObject bench = new GameObject("NurseryWorkbench");
            bench.transform.SetParent(parent, false);
            bench.transform.position = worldPos;

            GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "TableTop";
            top.transform.SetParent(bench.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            top.transform.localScale = new Vector3(9.8f, 0.14f, 2.0f);
            top.GetComponent<MeshRenderer>().sharedMaterial = assets.WoodCrate;

            float[] lx = { -4.4f, 4.4f };
            float[] lz = { -0.78f, 0.78f };
            for (int ix = 0; ix < lx.Length; ix++)
            for (int iz = 0; iz < lz.Length; iz++)
            {
                GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leg.name = $"Leg_{ix}_{iz}";
                leg.transform.SetParent(bench.transform, false);
                leg.transform.localPosition = new Vector3(lx[ix], 0.45f, lz[iz]);
                leg.transform.localScale = new Vector3(0.18f, 0.90f, 0.18f);
                leg.GetComponent<MeshRenderer>().sharedMaterial = assets.CabinWood;
            }

            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "WaterBarrel";
            barrel.transform.SetParent(bench.transform, false);
            barrel.transform.localPosition = new Vector3(-5.85f, 0.65f, 0f);
            barrel.transform.localScale = new Vector3(1.2f, 0.65f, 1.2f);
            barrel.GetComponent<MeshRenderer>().sharedMaterial = assets.CabinWood;

            GameObject waterSurface = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waterSurface.name = "BarrelWater";
            UnityEngine.Object.DestroyImmediate(waterSurface.GetComponent<Collider>());
            waterSurface.transform.SetParent(bench.transform, false);
            waterSurface.transform.localPosition = new Vector3(-5.85f, 1.28f, 0f);
            waterSurface.transform.localScale = new Vector3(1.06f, 0.03f, 1.06f);
            waterSurface.GetComponent<MeshRenderer>().sharedMaterial = assets.WaterDrop;

            GameObject guideBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            guideBoard.name = "NurseryGuideBoard";
            guideBoard.transform.SetParent(bench.transform, false);
            guideBoard.transform.localPosition = new Vector3(0f, 2.45f, 0.92f);
            guideBoard.transform.localScale = new Vector3(6.6f, 1.55f, 0.10f);
            guideBoard.GetComponent<MeshRenderer>().sharedMaterial = assets.SnowCap;

            Text progressionBoardLabel = CreateWorldLabel(
                bench.transform,
                new Vector3(0f, 2.45f, 0.85f),
                "NURSERY WORKBENCH & CUTTING TOOLS\nBranches Cut: 0  |  Next: Pruning Shears (0/2)\nStarter: Butter Knife (Scramble) -> Shears (Pinch) -> Saw (Sweep) -> Axe (Strike)",
                font,
                new Vector2(6.4f, 1.45f),
                32,
                Color.black,
                new Color(1f, 0.96f, 0.84f, 0.96f),
                0f);

            var toolsList = new List<NurseryTool>();
            var progressionEntries = new List<NurseryProgressionManager.WorkbenchToolEntry>();

            Vector3[] canOffsets = { new Vector3(-4.2f, 1.03f, 0f), new Vector3(-3.1f, 1.03f, 0f) };
            for (int i = 0; i < canOffsets.Length; i++)
            {
                if (assets.WateringCanPrefab == null)
                    continue;
                Vector3 wp = bench.transform.TransformPoint(canOffsets[i]);
                Quaternion wr = Quaternion.Euler(0f, 180f, 0f);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(assets.WateringCanPrefab.gameObject, bench.transform);
                inst.name = $"WateringCan_{i + 1}";
                inst.transform.SetPositionAndRotation(wp, wr);
                if (inst.TryGetComponent<NurseryTool>(out NurseryTool nt))
                {
                    nt.Configure(NurseryToolType.WateringCan, inst.GetComponent<GrabbableItem>(), inst.GetComponentInChildren<ParticleSystem>(true), wp, wr);
                    toolsList.Add(nt);
                }
            }

            CreateWorldLabel(
                bench.transform,
                new Vector3(-1.35f, 1.45f, 0.55f),
                "STARTER\nBUTTER KNIFE",
                font,
                new Vector2(1.25f, 0.42f),
                24,
                new Color(0.55f, 1f, 0.62f, 1f),
                new Color(0.08f, 0.14f, 0.10f, 0.90f),
                0f);

            Vector3[] knifeOffsets = { new Vector3(-1.75f, 1.08f, -0.25f), new Vector3(-0.95f, 1.08f, -0.25f) };
            for (int i = 0; i < knifeOffsets.Length; i++)
            {
                if (assets.ButterKnifePrefab == null)
                    continue;
                NurseryTool nt = SpawnBenchCuttingTool(
                    assets.ButterKnifePrefab,
                    $"ButterKnife_{i + 1}",
                    NurseryToolType.ButterKnife,
                    bench.transform,
                    knifeOffsets[i],
                    Quaternion.Euler(90f, 10f * i, 0f));
                if (nt != null)
                {
                    toolsList.Add(nt);
                    progressionEntries.Add(new NurseryProgressionManager.WorkbenchToolEntry
                    {
                        tool = nt,
                        stand = null,
                        requiredCuts = 0
                    });
                }
            }

            SpawnUnlockableBenchSlot(
                bench.transform,
                assets.PruningShearsPrefab,
                "PruningShears_1",
                NurseryToolType.PruningShears,
                new Vector3(0.25f, 1.08f, -0.22f),
                Quaternion.Euler(90f, 0f, 0f),
                font,
                assets,
                toolsList,
                progressionEntries);

            SpawnUnlockableBenchSlot(
                bench.transform,
                assets.HandSawPrefab,
                "HandSaw_1",
                NurseryToolType.HandSaw,
                new Vector3(1.55f, 1.12f, 0.30f),
                Quaternion.Euler(0f, 180f, 90f),
                font,
                assets,
                toolsList,
                progressionEntries);

            SpawnUnlockableBenchSlot(
                bench.transform,
                assets.AxePrefab,
                "WoodcutterAxe_1",
                NurseryToolType.Axe,
                new Vector3(2.85f, 1.10f, -0.32f),
                Quaternion.Euler(90f, 12f, 0f),
                font,
                assets,
                toolsList,
                progressionEntries);

            GameObject resetBtn = GameObject.CreatePrimitive(PrimitiveType.Cube);
            resetBtn.name = "ResetToolsButton";
            resetBtn.transform.SetParent(bench.transform, false);
            resetBtn.transform.localPosition = new Vector3(4.25f, 1.06f, 0f);
            resetBtn.transform.localScale = new Vector3(0.55f, 0.22f, 0.55f);
            resetBtn.GetComponent<MeshRenderer>().sharedMaterial = assets.StandRed;
            if (resetBtn.GetComponent<NetworkObject>() == null)
                resetBtn.AddComponent<NetworkObject>();
            ToolWorkbenchReset resetComp = resetBtn.AddComponent<ToolWorkbenchReset>();
            resetComp.Configure(toolsList.ToArray());

            CreateWorldLabel(
                bench.transform,
                new Vector3(4.25f, 1.60f, 0f),
                "RETURN TOOLS",
                font,
                new Vector2(1.15f, 0.40f),
                24,
                Color.white,
                new Color(0.55f, 0.14f, 0.14f, 0.90f),
                0f);

            GameObject progGo = new GameObject("NurseryProgression");
            progGo.transform.SetParent(parent, false);
            progGo.AddComponent<NetworkObject>();
            NurseryProgressionManager progMgr = progGo.AddComponent<NurseryProgressionManager>();
            progMgr.Configure(progressionEntries.ToArray(), progressionBoardLabel);
        }

        private static NurseryTool SpawnBenchCuttingTool(
            GrabbableItem prefab,
            string instanceName,
            NurseryToolType type,
            Transform bench,
            Vector3 localPos,
            Quaternion localRot)
        {
            Vector3 wp = bench.TransformPoint(localPos);
            Quaternion wr = bench.rotation * localRot;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, bench);
            inst.name = instanceName;
            inst.transform.SetPositionAndRotation(wp, wr);
            if (!inst.TryGetComponent<NurseryTool>(out NurseryTool nt))
                return null;
            nt.Configure(type, inst.GetComponent<GrabbableItem>(), null, wp, wr);
            return nt;
        }

        private static void SpawnUnlockableBenchSlot(
            Transform bench,
            GrabbableItem prefab,
            string instanceName,
            NurseryToolType type,
            Vector3 localPos,
            Quaternion localRot,
            Font font,
            NurseryAssets assets,
            List<NurseryTool> toolsList,
            List<NurseryProgressionManager.WorkbenchToolEntry> progressionEntries)
        {
            if (prefab == null)
                return;

            NurseryTool tool = SpawnBenchCuttingTool(prefab, instanceName, type, bench, localPos, localRot);
            if (tool == null)
                return;

            int reqCuts = NurseryDefaults.GetUnlockCutsRequired(type);
            toolsList.Add(tool);

            GameObject standGo = new GameObject($"Stand_{instanceName}");
            standGo.transform.SetParent(bench, false);
            standGo.transform.localPosition = new Vector3(localPos.x, 1.24f, 0f);

            GameObject cage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cage.name = "LockedCage";
            cage.transform.SetParent(standGo.transform, false);
            cage.transform.localPosition = Vector3.zero;
            cage.transform.localScale = new Vector3(0.95f, 0.48f, 1.30f);
            MeshRenderer cageMr = cage.GetComponent<MeshRenderer>();
            cageMr.sharedMaterial = assets.LockedCage;
            BoxCollider cageCol = cage.GetComponent<BoxCollider>();

            Text plaque = CreateWorldLabel(
                standGo.transform,
                new Vector3(0f, 0.36f, 0.55f),
                $"{NurseryDefaults.GetToolDisplayName(type).ToUpperInvariant()}\nLOCKED (0/{reqCuts})",
                font,
                new Vector2(1.25f, 0.44f),
                24,
                new Color(1f, 0.72f, 0.45f, 1f),
                new Color(0.12f, 0.08f, 0.10f, 0.90f),
                0f);

            LockedToolStand stand = cage.AddComponent<LockedToolStand>();
            stand.Configure(type, reqCuts, cageMr, cageCol, plaque);
            stand.ApplyProgress(0);

            progressionEntries.Add(new NurseryProgressionManager.WorkbenchToolEntry
            {
                tool = tool,
                stand = stand,
                requiredCuts = reqCuts
            });
        }

        private static void UpdateHudIntroText()
        {
            PrototypeHUD hud = UnityEngine.Object.FindAnyObjectByType<PrototypeHUD>();
            if (hud == null)
                return;

            var so = new SerializedObject(hud);
            GameObject introPanel = so.FindProperty("introPanel")?.objectReferenceValue as GameObject;
            if (introPanel == null)
                return;

            Transform bodyTf = introPanel.transform.Find("IntroBody");
            if (bodyTf != null && bodyTf.TryGetComponent<Text>(out Text bodyText))
            {
                bodyText.text =
                    "Disaster at the North Pole! The village tree didn't show up —\n" +
                    "but we found an enormous fallen evergreen right here in the warehouse.\n\n" +
                    "1. Hold [LMB / E] on the fallen log lever to stand it upright.\n" +
                    "2. Grow saplings & chop branches in the East Nursery; grab decorations from crates.\n" +
                    "3. Use the Elf Ladder or carry the Spring Pad to reach high sockets.\n" +
                    "4. Place the Star on top, then pull the Lights-On Switch!\n\n" +
                    "(Controls: WASD Move | Space Jump | LMB/E Grab | RMB Throw | F12 Photo)";
                EditorUtility.SetDirty(bodyText);
            }
        }

        private static void EnsureNurseryAudio()
        {
            GameObject gameSystems = GameObject.Find("/GameSystems");
            if (gameSystems == null)
                gameSystems = new GameObject("GameSystems");
            if (gameSystems.GetComponent<NurseryAudio>() == null)
                gameSystems.AddComponent<NurseryAudio>();
        }

        private static void RegisterNetworkPrefabsAndSceneObjects(Scene scene)
        {
            var spawnableNobs = new List<NetworkObject>();
            GameObject playerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerAsset != null && playerAsset.TryGetComponent<NetworkObject>(out NetworkObject playerNob))
                spawnableNobs.Add(playerNob);

            string[] prefabPaths = Directory.GetFiles(PrefabFolder, "*.prefab", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string assetPath = prefabPaths[i].Replace('\\', '/');
                if (assetPath == PlayerPrefabPath)
                    continue;
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (asset != null && asset.TryGetComponent<NetworkObject>(out NetworkObject nob))
                    spawnableNobs.Add(nob);
            }

            DefaultPrefabObjects dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(DefaultPrefabsPath);
            if (dpo == null)
            {
                dpo = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
                AssetDatabase.CreateAsset(dpo, DefaultPrefabsPath);
            }
            dpo.Clear();
            dpo.AddObjects(spawnableNobs.ToArray(), checkForDuplicates: true, initializeAdded: false);
            EditorUtility.SetDirty(dpo);

            NetworkManager nm = UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
            if (nm != null)
            {
                var nmSo = new SerializedObject(nm);
                var prop = nmSo.FindProperty("_spawnablePrefabs");
                if (prop != null)
                    prop.objectReferenceValue = dpo;
                nmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(nm);
            }

            MethodInfo removeDupMethod = typeof(NetworkObject).GetMethod(
                "RemoveDuplicateNetworkObjects",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo reserializeMethod = typeof(NetworkObject).GetMethod(
                "ReserializeEditorSetValues",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo createSceneIdMethod = typeof(NetworkObject).GetMethod(
                "CreateSceneId",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(Scene), typeof(bool), typeof(int).MakeByRefType() },
                null);

            for (int i = 0; i < spawnableNobs.Count; i++)
            {
                NetworkObject nob = spawnableNobs[i];
                if (nob == null)
                    continue;
                removeDupMethod?.Invoke(nob, null);
                reserializeMethod?.Invoke(nob, new object[] { true, false });
                EditorUtility.SetDirty(nob);
            }

            if (createSceneIdMethod != null)
            {
                object[] args = { scene, true, 0 };
                createSceneIdMethod.Invoke(null, args);
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (NetworkObject nob in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    removeDupMethod?.Invoke(nob, null);
                    reserializeMethod?.Invoke(nob, new object[] { true, false });
                    EditorUtility.SetDirty(nob);
                }
            }
        }

        private static void RemoveExistingSceneObject(string path)
        {
            GameObject existing = GameObject.Find(path);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);
        }

        private static GameObject CreateMeshObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static Text CreateWorldLabel(
            Transform parent,
            Vector3 localPos,
            string content,
            Font font,
            Vector2 worldSize,
            int fontSize,
            Color textColor,
            Color bgColor,
            float localYaw)
        {
            GameObject canvasObj = new GameObject("WorldLabelCanvas");
            canvasObj.transform.SetParent(parent, false);
            canvasObj.transform.localPosition = localPos;
            canvasObj.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            Canvas c = canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform crt = canvasObj.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(worldSize.x * 200f, worldSize.y * 200f);
            crt.localScale = Vector3.one * 0.005f;

            Image bg = canvasObj.AddComponent<Image>();
            bg.color = bgColor;

            GameObject txtGo = new GameObject("Label");
            txtGo.transform.SetParent(canvasObj.transform, false);
            Text txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = textColor;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(6f, 6f);
            txt.rectTransform.offsetMax = new Vector2(-6f, -6f);
            return txt;
        }
    }
}
