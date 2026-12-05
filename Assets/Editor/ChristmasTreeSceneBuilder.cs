using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChristmasTree.Editor
{
    public static class ChristmasTreeSceneBuilder
    {
        private const string RootFolder = "Assets";
        private const string MatFolder = RootFolder + "/Materials";
        private const string PrefabFolder = RootFolder + "/Prefabs";
        private const string SettingsFolder = RootFolder + "/Settings";
        private const string AnimFolder = RootFolder + "/Animations";
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";

        private class MaterialSet
        {
            public Material Snow;
            public Material Bark;
            public Material PineDark;
            public Material PineSnowTip;
            public Material WoodCrate;
            public Material SnowCap;
            public Material StandRed;
            public Material StandGreen;
            public Material ElfSleeve;
            public Material ElfMitten;
            public Material GoldCap;
            public Material[] Baubles;
            public Material FairyWire;
            public Material[] FairyBulbs;
            public Material[] PresentWraps;
            public Material[] PresentRibbons;
            public Material StarGold;
            public Material GhostHologram;
            public Material SocketOrb;
            public Material LanternGlow;
            public Material CabinWood;
            public Material CabinRoof;
            public Material VillageDark;
            public Material VillageWindow;
            public Material SwitchMetal;
            public Material SwitchRed;
            public Material SwitchGreen;
            public Material BoostRed;
            public Material BoostWhite;
            public Material SnowParticle;
        }

        private class PrefabSet
        {
            public GrabbableItem BranchLarge;
            public GrabbableItem BranchMedium;
            public GrabbableItem BranchSmall;
            public GrabbableItem[] Baubles;
            public GrabbableItem FairyLights;
            public GrabbableItem[] Presents;
            public GrabbableItem StarTopper;
        }

        [MenuItem("Tools/Christmas Tree/Build Prototype Scene")]
        public static void BuildScene()
        {
            ProceduralMeshFactory.EnsureFolder(RootFolder);
            ProceduralMeshFactory.EnsureFolder(MatFolder);
            ProceduralMeshFactory.EnsureFolder(PrefabFolder);
            ProceduralMeshFactory.EnsureFolder(SettingsFolder);
            ProceduralMeshFactory.EnsureFolder(AnimFolder);
            ProceduralMeshFactory.EnsureFolder("Assets/Scenes");

            var elfAssets = EnsureHumanoidAssetsAndBuildController();

            Mesh trunkMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreateTrunkMesh(), "TrunkMesh");
            Mesh boughMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreatePineBoughMesh(), "PineBoughMesh");
            Mesh starMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreateStarMesh(), "StarMesh");
            Mesh fairyArcMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreateFairyArcMesh(), "FairyArcMesh");
            Mesh pineBackdropMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreatePineBackdropMesh(), "PineBackdropMesh");
            Mesh snowGroundMesh = ProceduralMeshFactory.SaveMeshAsset(ProceduralMeshFactory.CreateSnowGroundMesh(), "SnowGroundMesh");
            Texture2D snowflakeTex = ProceduralMeshFactory.CreateSnowflakeTexture();

            MaterialSet mats = CreateMaterials(snowflakeTex);
            VolumeProfile volumeProfile = CreateVolumeProfile();
            PrefabSet prefabs = CreatePrefabs(mats, boughMesh, starMesh, fairyArcMesh);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLightingAndAtmosphere(volumeProfile);
            BuildSnowGround(snowGroundMesh, mats);
            BuildForestRing(pineBackdropMesh, mats);

            var envGlowables = new List<GlowableVisual>();
            BuildElfWorkshop(mats, envGlowables);
            BuildDistantVillage(mats, envGlowables);
            BuildClearingLanterns(mats, envGlowables);
            ParticleSystem snowFx = BuildSnowfallFX(mats);

            var treeData = BuildTreeRoot(trunkMesh, mats);
            BuildElfLadder(mats);
            BuildBoostPad(mats);
            BuildSupplyCrates(prefabs, mats);

            var playerRefs = BuildElfPlayer(mats, elfAssets.model, elfAssets.avatar, elfAssets.controller);
            var switchRefs = BuildFinaleSwitchPost(mats);
            var hudRefs = BuildHUDAndSystems(treeData.tracker, playerRefs.controller, playerRefs.grabber);

            playerRefs.grabber.Configure(
                playerRefs.camera,
                playerRefs.holdPoint,
                playerRefs.controller,
                treeData.tracker,
                mats.GhostHologram,
                playerRefs.sparkleFx);

            switchRefs.finaleController.Configure(
                treeData.tracker,
                switchRefs.leverPivot,
                playerRefs.camera,
                playerRefs.controller,
                playerRefs.grabber,
                hudRefs.hud,
                snowFx,
                envGlowables.ToArray(),
                treeData.treeLights);

            switchRefs.finaleSwitch.Configure(
                treeData.tracker,
                switchRefs.finaleController,
                switchRefs.indicatorRenderer,
                switchRefs.leverPivot);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ChristmasTree] Built prototype scene at " + ScenePath);
        }

        private static MaterialSet CreateMaterials(Texture2D snowflakeTex)
        {
            var m = new MaterialSet
            {
                Snow = CreateLitMat("Mat_Snow", new Color(0.88f, 0.93f, 0.98f), 0.18f, 0f),
                Bark = CreateLitMat("Mat_Bark", new Color(0.32f, 0.21f, 0.13f), 0.15f, 0f),
                PineDark = CreateFoliageMat("Mat_PineDark", new Color(0.11f, 0.34f, 0.18f), 0.22f, new Color(0.45f, 0.88f, 0.28f)),
                PineSnowTip = CreateFoliageMat("Mat_PineSnowTip", new Color(0.68f, 0.80f, 0.78f), 0.22f, new Color(0.55f, 0.90f, 0.68f)),
                WoodCrate = CreateLitMat("Mat_WoodCrate", new Color(0.55f, 0.36f, 0.20f), 0.20f, 0f),
                SnowCap = CreateLitMat("Mat_SnowCap", new Color(0.92f, 0.96f, 1.0f), 0.25f, 0f),
                StandRed = CreateLitMat("Mat_StandRed", new Color(0.75f, 0.14f, 0.14f), 0.45f, 0.2f),
                StandGreen = CreateLitMat("Mat_StandGreen", new Color(0.15f, 0.45f, 0.20f), 0.40f, 0.15f),
                ElfSleeve = CreateLitMat("Mat_ElfSleeve", new Color(0.16f, 0.56f, 0.24f), 0.25f, 0f),
                ElfMitten = CreateLitMat("Mat_ElfMitten", new Color(0.84f, 0.16f, 0.16f), 0.30f, 0f),
                GoldCap = CreateLitMat("Mat_GoldCap", new Color(0.95f, 0.78f, 0.24f), 0.75f, 0.85f),
                FairyWire = CreateLitMat("Mat_FairyWire", new Color(0.12f, 0.16f, 0.12f), 0.2f, 0.1f),
                StarGold = CreateLitMat("Mat_StarGold", new Color(1f, 0.84f, 0.24f), 0.8f, 0.6f, new Color(1f, 0.8f, 0.2f) * 0.15f),
                SocketOrb = CreateLitMat("Mat_SocketOrb", new Color(0.5f, 0.95f, 0.85f), 0.5f, 0f, new Color(0.5f, 0.95f, 0.85f)),
                LanternGlow = CreateLitMat("Mat_LanternGlow", new Color(1f, 0.82f, 0.42f), 0.3f, 0f, new Color(1f, 0.74f, 0.32f) * 1.4f),
                CabinWood = CreateLitMat("Mat_CabinWood", new Color(0.42f, 0.25f, 0.15f), 0.2f, 0f),
                CabinRoof = CreateLitMat("Mat_CabinRoof", new Color(0.90f, 0.94f, 0.99f), 0.2f, 0f),
                VillageDark = CreateLitMat("Mat_VillageDark", new Color(0.12f, 0.14f, 0.20f), 0.15f, 0f),
                VillageWindow = CreateLitMat("Mat_VillageWindow", new Color(1f, 0.80f, 0.35f), 0.2f, 0f, new Color(1f, 0.78f, 0.30f) * 1.2f),
                SwitchMetal = CreateLitMat("Mat_SwitchMetal", new Color(0.28f, 0.30f, 0.34f), 0.6f, 0.75f),
                SwitchRed = CreateLitMat("Mat_SwitchRed", new Color(0.88f, 0.16f, 0.16f), 0.5f, 0.2f, new Color(0.88f, 0.16f, 0.16f) * 0.6f),
                SwitchGreen = CreateLitMat("Mat_SwitchGreen", new Color(0.2f, 0.9f, 0.3f), 0.5f, 0.1f, new Color(0.2f, 0.9f, 0.3f) * 1.5f),
                BoostRed = CreateLitMat("Mat_BoostRed", new Color(0.86f, 0.16f, 0.18f), 0.45f, 0.1f),
                BoostWhite = CreateLitMat("Mat_BoostWhite", new Color(0.96f, 0.96f, 0.98f), 0.45f, 0.05f),
            };

            Color[] baubleColors =
            {
                new Color(0.90f, 0.14f, 0.18f),
                new Color(0.96f, 0.76f, 0.18f),
                new Color(0.18f, 0.48f, 0.92f),
                new Color(0.18f, 0.75f, 0.36f),
                new Color(0.92f, 0.32f, 0.68f)
            };
            m.Baubles = new Material[baubleColors.Length];
            for (int i = 0; i < baubleColors.Length; i++)
                m.Baubles[i] = CreateLitMat($"Mat_Bauble_{i}", baubleColors[i], 0.85f, 0.45f, Color.black);

            Color[] bulbColors =
            {
                new Color(1f, 0.30f, 0.25f),
                new Color(1f, 0.82f, 0.22f),
                new Color(0.28f, 0.88f, 0.42f),
                new Color(0.30f, 0.68f, 1f),
                new Color(1f, 0.48f, 0.82f)
            };
            m.FairyBulbs = new Material[bulbColors.Length];
            for (int i = 0; i < bulbColors.Length; i++)
                m.FairyBulbs[i] = CreateLitMat($"Mat_Bulb_{i}", bulbColors[i], 0.7f, 0f, Color.black);

            Color[] wrapColors =
            {
                new Color(0.82f, 0.16f, 0.18f),
                new Color(0.18f, 0.44f, 0.82f),
                new Color(0.16f, 0.62f, 0.28f),
                new Color(0.88f, 0.68f, 0.18f)
            };
            Color[] ribbonColors =
            {
                new Color(0.98f, 0.82f, 0.25f),
                new Color(0.95f, 0.95f, 0.98f),
                new Color(0.90f, 0.20f, 0.22f),
                new Color(0.78f, 0.14f, 0.16f)
            };
            m.PresentWraps = new Material[wrapColors.Length];
            m.PresentRibbons = new Material[wrapColors.Length];
            for (int i = 0; i < wrapColors.Length; i++)
            {
                m.PresentWraps[i] = CreateLitMat($"Mat_PresentWrap_{i}", wrapColors[i], 0.35f, 0f);
                m.PresentRibbons[i] = CreateLitMat($"Mat_PresentRibbon_{i}", ribbonColors[i], 0.6f, 0.2f);
            }

            m.GhostHologram = CreateTransparentUnlitMat("Mat_GhostHologram", new Color(0.45f, 0.95f, 0.78f, 0.42f));
            m.SnowParticle = CreateParticleMat("Mat_SnowParticle", snowflakeTex);

            return m;
        }

        private static Material CreateLitMat(string matName, Color baseColor, float smoothness, float metallic, Color? emission = null)
        {
            string path = $"{MatFolder}/{matName}.mat";

            Shader shader = Shader.Find("Universal Render Pipeline/Custom/TriplanarLit")
                         ?? Shader.Find("Universal Render Pipeline/Lit");

            // Reuse an existing material rather than replacing it: rebuilding the scene used to
            // delete Mat_Bark and recreate it flat, discarding the texture maps authored for it.
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
                mat = new Material(shader) { name = matName };
            else if (mat.shader != shader)
                mat.shader = shader;

            // An authored base map wins over the flat colour these materials are built with.
            bool hasBaseMap = mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null;
            if (!hasBaseMap)
                mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            bool isStaticWorld = matName == "Mat_Snow"
                              || matName == "Mat_CabinWood"
                              || matName == "Mat_CabinRoof"
                              || matName == "Mat_VillageDark"
                              || matName == "Mat_VillageWindow"
                              || matName == "Mat_LanternGlow";
            if (mat.HasProperty("_ObjectSpace"))
                mat.SetFloat("_ObjectSpace", isStaticWorld ? 0f : 1f);
            if (mat.HasProperty("_TriplanarScale"))
                mat.SetFloat("_TriplanarScale", isStaticWorld ? 0.25f : 0.75f);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (mat.HasProperty("_EmissionColor"))
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
            {
                AssetDatabase.CreateAsset(mat, path);
                return AssetDatabase.LoadAssetAtPath<Material>(path);
            }

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material CreateFoliageMat(string matName, Color baseColor, float smoothness, Color sssColor)
        {
            string path = $"{MatFolder}/{matName}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                AssetDatabase.DeleteAsset(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Custom/FoliageSSS")
                         ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = new Material(shader) { name = matName };
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_SSSColor"))
                mat.SetColor("_SSSColor", sssColor);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Material CreateTransparentUnlitMat(string matName, Color color)
        {
            string path = $"{MatFolder}/{matName}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                AssetDatabase.DeleteAsset(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(shader) { name = matName };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Material CreateParticleMat(string matName, Texture2D tex)
        {
            string path = $"{MatFolder}/{matName}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                AssetDatabase.DeleteAsset(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat = new Material(shader) { name = matName };
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.85f));
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static VolumeProfile CreateVolumeProfile()
        {
            string path = $"{SettingsFolder}/ChristmasTreeVolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
                AssetDatabase.DeleteAsset(path);

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.55f);
            bloom.scatter.Override(0.65f);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static PrefabSet CreatePrefabs(MaterialSet mats, Mesh boughMesh, Mesh starMesh, Mesh fairyArcMesh)
        {
            var set = new PrefabSet();

            set.BranchLarge = CreateBranchPrefab("Branch_Large", "Large Branch", SocketType.BranchLarge, 20.0f, 3, 0.12f, mats, boughMesh);
            set.BranchMedium = CreateBranchPrefab("Branch_Medium", "Medium Branch", SocketType.BranchMedium, 14.0f, 2, 0.14f, mats, boughMesh);
            set.BranchSmall = CreateBranchPrefab("Branch_Small", "Small Branch", SocketType.BranchSmall, 9.0f, 1, 0.16f, mats, boughMesh);

            string[] baubleNames = { "Red", "Gold", "Blue", "Green", "Pink" };
            Color[] baubleGlowColors =
            {
                new Color(1f, 0.25f, 0.25f),
                new Color(1f, 0.82f, 0.25f),
                new Color(0.35f, 0.65f, 1f),
                new Color(0.3f, 0.95f, 0.45f),
                new Color(1f, 0.45f, 0.82f)
            };
            set.Baubles = new GrabbableItem[baubleNames.Length];
            for (int i = 0; i < baubleNames.Length; i++)
            {
                set.Baubles[i] = CreateBaublePrefab(
                    $"Bauble_{baubleNames[i]}",
                    $"{baubleNames[i]} Bauble",
                    mats.Baubles[i],
                    mats.GoldCap,
                    baubleGlowColors[i]);
            }

            set.FairyLights = CreateFairyLightsPrefab(mats, fairyArcMesh);

            string[] presentNames = { "Red", "Blue", "Green", "Gold" };
            Vector3[] presentSizes =
            {
                new Vector3(1.6f, 1.25f, 1.6f),
                new Vector3(1.9f, 1.05f, 1.35f),
                new Vector3(1.3f, 1.55f, 1.3f),
                new Vector3(1.75f, 1.20f, 1.75f)
            };
            set.Presents = new GrabbableItem[presentNames.Length];
            for (int i = 0; i < presentNames.Length; i++)
            {
                set.Presents[i] = CreatePresentPrefab(
                    $"Present_{presentNames[i]}",
                    $"{presentNames[i]} Present",
                    presentSizes[i],
                    mats.PresentWraps[i],
                    mats.PresentRibbons[i]);
            }

            set.StarTopper = CreateStarPrefab(mats, starMesh);
            return set;
        }

        private static GrabbableItem CreateBranchPrefab(
            string prefabName,
            string displayName,
            SocketType socketType,
            float length,
            int baubleSocketCount,
            float heldScale,
            MaterialSet mats,
            Mesh boughMesh)
        {
            GameObject root = new GameObject(prefabName);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 3.5f;
            rb.linearDamping = 0.6f;
            rb.angularDamping = 0.8f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.2f, length * 0.45f);
            col.size = new Vector3(length * 0.35f, length * 0.16f, length * 0.92f);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stem.name = "Stem";
            UnityEngine.Object.DestroyImmediate(stem.GetComponent<Collider>());
            stem.transform.SetParent(visual.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0f, length * 0.45f);
            stem.transform.localScale = new Vector3(length * 0.055f, length * 0.05f, length * 0.9f);
            stem.GetComponent<MeshRenderer>().sharedMaterial = mats.Bark;

            int clusters = baubleSocketCount + 1;
            for (int i = 0; i < clusters; i++)
            {
                float t = (i + 0.5f) / clusters;
                float z = Mathf.Lerp(length * 0.12f, length * 0.78f, t);
                float scaleFactor = Mathf.Lerp(1.05f, 0.58f, t) * (length / 1.5f);

                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject bough = CreateMeshObject("Bough", boughMesh, mats.PineDark, visual.transform);
                    bough.transform.localPosition = new Vector3(side * (length * 0.04f), length * 0.01f, z);
                    bough.transform.localRotation = Quaternion.Euler(10f, side * 32f, side * -10f);
                    bough.transform.localScale = new Vector3(scaleFactor * 1.05f, scaleFactor * 0.85f, scaleFactor * 0.85f);
                }

                GameObject centerBough = CreateMeshObject("BoughSnow", boughMesh, i % 2 == 0 ? mats.PineSnowTip : mats.PineDark, visual.transform);
                centerBough.transform.localPosition = new Vector3(0f, length * 0.05f, z);
                centerBough.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                centerBough.transform.localScale = new Vector3(scaleFactor * 0.92f, scaleFactor * 0.78f, scaleFactor * 0.88f);
            }

            var childSockets = new AttachSocket[baubleSocketCount];
            for (int i = 0; i < baubleSocketCount; i++)
            {
                float t = (i + 1f) / (baubleSocketCount + 0.5f);
                float z = Mathf.Lerp(length * 0.25f, length * 0.86f, t);
                float x = (i % 2 == 0 ? length * 0.11f : -length * 0.11f);

                GameObject sockObj = new GameObject($"BaubleSocket_{i}");
                sockObj.transform.SetParent(visual.transform, false);
                sockObj.transform.localPosition = new Vector3(x, -length * 0.06f, z);

                AttachSocket sock = sockObj.AddComponent<AttachSocket>();
                MeshRenderer ind = CreateSocketIndicator(sockObj.transform, mats.SocketOrb, 1.1f);
                sock.Configure(SocketType.Bauble, string.Empty, false, false, sockObj.transform, ind);
                childSockets[i] = sock;
            }

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                displayName,
                ItemCategory.Branch,
                socketType,
                new Vector3(0.32f, -0.24f, 1.05f),
                new Vector3(0f, -15f, 0f),
                9.5f,
                false,
                visual.transform,
                childSockets,
                Array.Empty<GlowableVisual>(),
                heldScale);

            return SavePrefab(root, prefabName);
        }

        private static GrabbableItem CreateBaublePrefab(
            string prefabName,
            string displayName,
            Material bodyMat,
            Material capMat,
            Color glowColor)
        {
            GameObject root = new GameObject(prefabName);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.35f;
            rb.linearDamping = 0.5f;
            rb.angularDamping = 0.7f;

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, -0.85f, 0f);
            col.radius = 0.82f;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Sphere";
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(visual.transform, false);
            sphere.transform.localPosition = new Vector3(0f, -0.85f, 0f);
            sphere.transform.localScale = Vector3.one * 1.4f;
            MeshRenderer sphereMr = sphere.GetComponent<MeshRenderer>();
            sphereMr.sharedMaterial = bodyMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "Cap";
            UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(visual.transform, false);
            cap.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            cap.transform.localScale = new Vector3(0.38f, 0.16f, 0.38f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = capMat;

            GlowableVisual glow = sphere.AddComponent<GlowableVisual>();
            glow.Configure(sphereMr, glowColor, 0f, 3.2f, null, 0f, 0f, true, false);

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                displayName,
                ItemCategory.Bauble,
                SocketType.Bauble,
                new Vector3(0.28f, -0.10f, 0.78f),
                Vector3.zero,
                11f,
                true,
                visual.transform,
                Array.Empty<AttachSocket>(),
                new[] { glow },
                0.22f);

            return SavePrefab(root, prefabName);
        }

        private static GrabbableItem CreateFairyLightsPrefab(MaterialSet mats, Mesh fairyArcMesh)
        {
            GameObject root = new GameObject("FairyLights_String");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.45f;
            rb.linearDamping = 0.7f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.08f, 0.12f);
            col.size = new Vector3(1.65f, 0.25f, 0.40f);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            CreateMeshObject("WireArc", fairyArcMesh, mats.FairyWire, visual.transform);

            Color[] bulbGlowCols =
            {
                new Color(1f, 0.30f, 0.22f),
                new Color(1f, 0.84f, 0.22f),
                new Color(0.25f, 0.95f, 0.45f),
                new Color(0.30f, 0.72f, 1f),
                new Color(1f, 0.45f, 0.85f)
            };

            const int bulbCount = 8;
            var glows = new GlowableVisual[bulbCount];
            for (int i = 0; i < bulbCount; i++)
            {
                float t = (i + 0.5f) / bulbCount;
                float x = Mathf.Lerp(-0.92f, 0.92f, t);
                float y = -Mathf.Sin(t * Mathf.PI) * 0.22f - 0.04f;
                float z = Mathf.Sin(t * Mathf.PI) * 0.26f;

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = $"Bulb_{i}";
                UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(visual.transform, false);
                bulb.transform.localPosition = new Vector3(x, y, z);
                bulb.transform.localScale = Vector3.one * 0.085f;
                MeshRenderer mr = bulb.GetComponent<MeshRenderer>();
                int ci = i % mats.FairyBulbs.Length;
                mr.sharedMaterial = mats.FairyBulbs[ci];

                GlowableVisual gv = bulb.AddComponent<GlowableVisual>();
                gv.Configure(mr, bulbGlowCols[ci], 0f, 4.2f, null, 0f, 0f, true, false);
                glows[i] = gv;
            }

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                "Fairy Lights",
                ItemCategory.FairyLights,
                SocketType.FairyLights,
                new Vector3(0.05f, -0.22f, 0.95f),
                Vector3.zero,
                8.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                glows);

            return SavePrefab(root, "FairyLights_String");
        }

        private static GrabbableItem CreatePresentPrefab(
            string prefabName,
            string displayName,
            Vector3 size,
            Material wrapMat,
            Material ribbonMat)
        {
            GameObject root = new GameObject(prefabName);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.6f;
            rb.linearDamping = 0.6f;
            rb.angularDamping = 0.8f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.5f, 0f);
            col.size = size;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Box";
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(visual.transform, false);
            box.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = wrapMat;

            GameObject rib1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rib1.name = "RibbonX";
            UnityEngine.Object.DestroyImmediate(rib1.GetComponent<Collider>());
            rib1.transform.SetParent(visual.transform, false);
            rib1.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            rib1.transform.localScale = new Vector3(size.x + 0.02f, size.y + 0.02f, 0.08f);
            rib1.GetComponent<MeshRenderer>().sharedMaterial = ribbonMat;

            GameObject rib2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rib2.name = "RibbonZ";
            UnityEngine.Object.DestroyImmediate(rib2.GetComponent<Collider>());
            rib2.transform.SetParent(visual.transform, false);
            rib2.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            rib2.transform.localScale = new Vector3(0.08f, size.y + 0.02f, size.z + 0.02f);
            rib2.GetComponent<MeshRenderer>().sharedMaterial = ribbonMat;

            GameObject bow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bow.name = "Bow";
            UnityEngine.Object.DestroyImmediate(bow.GetComponent<Collider>());
            bow.transform.SetParent(visual.transform, false);
            bow.transform.localPosition = new Vector3(0f, size.y + 0.04f, 0f);
            bow.transform.localScale = new Vector3(0.16f, 0.08f, 0.16f);
            bow.GetComponent<MeshRenderer>().sharedMaterial = ribbonMat;

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                displayName,
                ItemCategory.Present,
                SocketType.None,
                new Vector3(0.28f, -0.32f, 0.92f),
                new Vector3(0f, 18f, 0f),
                7.5f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>(),
                0.55f);

            root.AddComponent<PresentSettler>();
            return SavePrefab(root, prefabName);
        }

        private static GrabbableItem CreateStarPrefab(MaterialSet mats, Mesh starMesh)
        {
            GameObject root = new GameObject("Star_Topper");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.9f;
            rb.linearDamping = 0.6f;

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 2.8f, 0f);
            col.radius = 3.0f;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject starObj = CreateMeshObject("StarMesh", starMesh, mats.StarGold, visual.transform);
            starObj.transform.localPosition = new Vector3(0f, 2.9f, 0f);
            starObj.transform.localScale = Vector3.one * 8.5f;
            MeshRenderer starMr = starObj.GetComponent<MeshRenderer>();

            GameObject lightObj = new GameObject("StarLight");
            lightObj.transform.SetParent(starObj.transform, false);
            Light starLight = lightObj.AddComponent<Light>();
            starLight.type = LightType.Point;
            starLight.color = new Color(1f, 0.85f, 0.35f);
            starLight.range = 85f;
            starLight.intensity = 0f;
            starLight.enabled = false;

            GlowableVisual glow = starObj.AddComponent<GlowableVisual>();
            glow.Configure(starMr, new Color(1f, 0.86f, 0.32f), 0.12f, 5.2f, starLight, 0f, 32f, true, true);

            GameObject burstObj = new GameObject("StarBurstFX");
            burstObj.transform.SetParent(starObj.transform, false);
            ParticleSystem ps = burstObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 14.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(1f, 0.88f, 0.35f, 1f);
            main.gravityModifier = 0.25f;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 64) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.6f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.SnowParticle;

            GrabbableItem item = root.AddComponent<GrabbableItem>();
            item.Configure(
                "Star Topper",
                ItemCategory.Star,
                SocketType.StarTopper,
                new Vector3(0.28f, -0.18f, 0.90f),
                Vector3.zero,
                8.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                new[] { glow },
                0.12f);

            return SavePrefab(root, "Star_Topper");
        }

        private static GrabbableItem SavePrefab(GameObject root, string prefabName)
        {
            string path = $"{PrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<GrabbableItem>();
        }

        private static void SetupLightingAndAtmosphere(VolumeProfile profile)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.32f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.22f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.14f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.13f, 0.22f);
            RenderSettings.fogDensity = 0.0045f;

            GameObject sunObj = new GameObject("MoonDirectionalLight");
            sunObj.transform.rotation = Quaternion.Euler(36f, -35f, 0f);
            Light dirLight = sunObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.68f, 0.80f, 1.0f);
            dirLight.intensity = 1.05f;
            dirLight.shadows = LightShadows.Soft;

            GameObject volObj = new GameObject("GlobalVolume");
            Volume vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildSnowGround(Mesh snowGroundMesh, MaterialSet mats)
        {
            GameObject ground = CreateMeshObject("SnowGround", snowGroundMesh, mats.Snow, null);
            ground.isStatic = true;
            MeshCollider mc = ground.AddComponent<MeshCollider>();
            mc.sharedMesh = snowGroundMesh;
        }

        private static void BuildForestRing(Mesh pineBackdropMesh, MaterialSet mats)
        {
            GameObject forest = new GameObject("ForestRing");
            System.Random rng = new System.Random(2026);
            const int treeCount = 48;
            for (int i = 0; i < treeCount; i++)
            {
                float angle = (float)i / treeCount * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.12);
                float radius = 68f + (float)(rng.NextDouble() * 36.0);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (z > 65f && Mathf.Abs(x) < 35f)
                    continue;

                GameObject pine = CreateMeshObject($"BackdropPine_{i}", pineBackdropMesh, mats.PineDark, forest.transform);
                pine.transform.position = new Vector3(x, -0.1f, z);
                pine.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                float scale = 3.2f + (float)(rng.NextDouble() * 2.8f);
                pine.transform.localScale = Vector3.one * scale;
                pine.isStatic = true;
            }
        }

        private static void BuildElfWorkshop(MaterialSet mats, List<GlowableVisual> envGlowables)
        {
            GameObject cabin = new GameObject("ElfWorkshop");
            cabin.transform.position = new Vector3(-34f, 0f, 22f);
            cabin.transform.rotation = Quaternion.Euler(0f, 28f, 0f);
            cabin.transform.localScale = Vector3.one * 2.2f;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "CabinBody";
            body.transform.SetParent(cabin.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            body.transform.localScale = new Vector3(4.2f, 2.8f, 3.4f);
            body.GetComponent<MeshRenderer>().sharedMaterial = mats.CabinWood;

            GameObject roofL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roofL.name = "RoofLeft";
            roofL.transform.SetParent(cabin.transform, false);
            roofL.transform.localPosition = new Vector3(-1.15f, 3.25f, 0f);
            roofL.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            roofL.transform.localScale = new Vector3(2.8f, 0.25f, 3.9f);
            roofL.GetComponent<MeshRenderer>().sharedMaterial = mats.CabinRoof;

            GameObject roofR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roofR.name = "RoofRight";
            roofR.transform.SetParent(cabin.transform, false);
            roofR.transform.localPosition = new Vector3(1.15f, 3.25f, 0f);
            roofR.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            roofR.transform.localScale = new Vector3(2.8f, 0.25f, 3.9f);
            roofR.GetComponent<MeshRenderer>().sharedMaterial = mats.CabinRoof;

            GameObject chimney = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chimney.name = "Chimney";
            chimney.transform.SetParent(cabin.transform, false);
            chimney.transform.localPosition = new Vector3(1.2f, 4.1f, -0.7f);
            chimney.transform.localScale = new Vector3(0.65f, 1.5f, 0.65f);
            chimney.GetComponent<MeshRenderer>().sharedMaterial = mats.SwitchMetal;

            Vector3[] winPositions =
            {
                new Vector3(-1.1f, 1.5f, -1.72f),
                new Vector3(1.1f, 1.5f, -1.72f),
                new Vector3(2.12f, 1.5f, 0f)
            };
            for (int i = 0; i < winPositions.Length; i++)
            {
                GameObject win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                win.name = $"Window_{i}";
                win.transform.SetParent(cabin.transform, false);
                win.transform.localPosition = winPositions[i];
                win.transform.localScale = i < 2 ? new Vector3(0.85f, 0.85f, 0.08f) : new Vector3(0.08f, 0.85f, 0.85f);
                MeshRenderer mr = win.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats.VillageWindow;
                GlowableVisual gv = win.AddComponent<GlowableVisual>();
                gv.Configure(mr, new Color(1f, 0.78f, 0.30f), 1.0f, 3.4f, null, 0f, 0f, false, false);
                envGlowables.Add(gv);
            }

            GameObject smokeObj = new GameObject("ChimneySmoke");
            smokeObj.transform.SetParent(cabin.transform, false);
            smokeObj.transform.localPosition = new Vector3(1.2f, 4.9f, -0.7f);
            ParticleSystem ps = smokeObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 4f;
            main.startSpeed = 0.9f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startColor = new Color(0.85f, 0.88f, 0.95f, 0.3f);
            var emission = ps.emission;
            emission.rateOverTime = 5f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.SnowParticle;
        }

        private static void BuildDistantVillage(MaterialSet mats, List<GlowableVisual> envGlowables)
        {
            GameObject village = new GameObject("DistantVillage");
            float[] xs = { -42f, -25f, -8f, 10f, 28f, 44f };
            float[] zs = { 115f, 122f, 118f, 125f, 116f, 121f };
            float[] heights = { 7.2f, 9.3f, 14.5f, 8.1f, 10.2f, 6.9f };

            for (int i = 0; i < xs.Length; i++)
            {
                GameObject house = new GameObject($"VillageHouse_{i}");
                house.transform.SetParent(village.transform, false);
                house.transform.position = new Vector3(xs[i], 1.2f, zs[i]);

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.transform.SetParent(house.transform, false);
                body.transform.localPosition = new Vector3(0f, heights[i] * 0.5f, 0f);
                body.transform.localScale = new Vector3(7.2f, heights[i], 6.6f);
                body.GetComponent<MeshRenderer>().sharedMaterial = mats.VillageDark;

                GameObject win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                win.transform.SetParent(house.transform, false);
                win.transform.localPosition = new Vector3(0f, heights[i] * 0.5f, -3.35f);
                win.transform.localScale = new Vector3(2.1f, 2.1f, 0.25f);
                MeshRenderer mr = win.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats.VillageWindow;
                GlowableVisual gv = win.AddComponent<GlowableVisual>();
                gv.Configure(mr, new Color(1f, 0.78f, 0.30f), 1.0f, 3.8f, null, 0f, 0f, false, false);
                envGlowables.Add(gv);
            }
        }

        private static void BuildClearingLanterns(MaterialSet mats, List<GlowableVisual> envGlowables)
        {
            GameObject lanterns = new GameObject("ClearingLanterns");
            const int count = 8;
            const float radius = 28.0f;

            for (int i = 0; i < count; i++)
            {
                float angle = (float)i / count * Mathf.PI * 2f + 0.35f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                GameObject post = new GameObject($"Lantern_{i}");
                post.transform.SetParent(lanterns.transform, false);
                post.transform.position = pos;
                post.transform.localScale = Vector3.one * 2.4f;

                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.transform.SetParent(post.transform, false);
                pole.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                pole.transform.localScale = new Vector3(0.12f, 1.35f, 0.12f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = mats.Bark;

                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.transform.SetParent(post.transform, false);
                cap.transform.localPosition = new Vector3(0f, 2.95f, 0f);
                cap.transform.localScale = new Vector3(0.42f, 0.09f, 0.42f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = mats.SwitchMetal;

                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "LanternBox";
                box.transform.SetParent(post.transform, false);
                box.transform.localPosition = new Vector3(0f, 2.74f, 0f);
                box.transform.localScale = new Vector3(0.30f, 0.34f, 0.30f);
                MeshRenderer mr = box.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats.LanternGlow;

                Light pt = null;
                if (i % 2 == 0)
                {
                    GameObject lightObj = new GameObject("PointLight");
                    lightObj.transform.SetParent(box.transform, false);
                    pt = lightObj.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1f, 0.76f, 0.38f);
                    pt.range = 13f;
                    pt.intensity = 2.6f;
                }

                GlowableVisual gv = box.AddComponent<GlowableVisual>();
                gv.Configure(mr, new Color(1f, 0.75f, 0.32f), 1.3f, 3.6f, pt, 2.6f, 5.2f, false, false);
                envGlowables.Add(gv);
            }
        }

        private static ParticleSystem BuildSnowfallFX(MaterialSet mats)
        {
            GameObject snowObj = new GameObject("SnowfallFX");
            snowObj.transform.position = new Vector3(0f, 65f, 0f);
            ParticleSystem ps = snowObj.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.startLifetime = 24f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.maxParticles = 2500;
            main.startColor = new Color(0.95f, 0.98f, 1f, 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 90f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 1f, 110f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -0.9f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.SnowParticle;
            return ps;
        }

        private static (TreeStateTracker tracker, Light[] treeLights) BuildTreeRoot(Mesh trunkMesh, MaterialSet mats)
        {
            GameObject treeRoot = new GameObject("TreeRoot");
            TreeStateTracker tracker = treeRoot.AddComponent<TreeStateTracker>();
            TreeTrunkController trunkCtrl = treeRoot.AddComponent<TreeTrunkController>();

            GameObject standBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            standBase.name = "TreeStandBase";
            standBase.transform.SetParent(treeRoot.transform, false);
            standBase.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            standBase.transform.localScale = new Vector3(15.5f, 1.1f, 15.5f);
            standBase.GetComponent<MeshRenderer>().sharedMaterial = mats.StandRed;

            GameObject standCollar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            standCollar.name = "TreeStandCollar";
            standCollar.transform.SetParent(treeRoot.transform, false);
            standCollar.transform.localPosition = new Vector3(0f, 2.8f, 0f);
            standCollar.transform.localScale = new Vector3(9.5f, 1.8f, 9.5f);
            standCollar.GetComponent<MeshRenderer>().sharedMaterial = mats.StandGreen;

            GameObject clamps = new GameObject("StandClamps");
            clamps.transform.SetParent(treeRoot.transform, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leg.transform.SetParent(clamps.transform, false);
                leg.transform.localPosition = new Vector3(Mathf.Cos(a) * 6.2f, 2.5f, Mathf.Sin(a) * 6.2f);
                leg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                leg.transform.localScale = new Vector3(5.0f, 1.4f, 1.6f);
                leg.GetComponent<MeshRenderer>().sharedMaterial = mats.GoldCap;
            }
            clamps.SetActive(false);

            GameObject bumpTrigger = new GameObject("TreeBumpTrigger");
            bumpTrigger.layer = 2;
            bumpTrigger.transform.SetParent(treeRoot.transform, false);
            SphereCollider bumpCol = bumpTrigger.AddComponent<SphereCollider>();
            bumpCol.isTrigger = true;
            bumpCol.center = new Vector3(0f, 5.0f, 0f);
            bumpCol.radius = 8.5f;

            GameObject puffObj = new GameObject("StandUpSnowPuff");
            puffObj.transform.SetParent(treeRoot.transform, false);
            puffObj.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            ParticleSystem puffFx = puffObj.AddComponent<ParticleSystem>();
            var pMain = puffFx.main;
            pMain.playOnAwake = false;
            pMain.loop = false;
            pMain.duration = 1.2f;
            pMain.startLifetime = 1.4f;
            pMain.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 14.0f);
            pMain.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            pMain.gravityModifier = 0.4f;
            var pEm = puffFx.emission;
            pEm.rateOverTime = 0f;
            pEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });
            var pSh = puffFx.shape;
            pSh.shapeType = ParticleSystemShapeType.Circle;
            pSh.radius = 6.5f;
            puffFx.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.SnowParticle;

            GameObject trunkPivot = new GameObject("TrunkPivot");
            trunkPivot.transform.SetParent(treeRoot.transform, false);
            trunkPivot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            GameObject trunkMeshObj = CreateMeshObject("TrunkMeshObj", trunkMesh, mats.Bark, trunkPivot.transform);
            CapsuleCollider trunkCol = trunkMeshObj.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 27.0f, 0f);
            trunkCol.radius = 3.2f;
            trunkCol.height = 54.0f;

            CreateBranchTier(trunkPivot.transform, mats, 0, 10.5f, 3.3f, 6, 0f, SocketType.BranchLarge);
            CreateBranchTier(trunkPivot.transform, mats, 1, 19.5f, 2.7f, 6, 30f, SocketType.BranchLarge);
            CreateBranchTier(trunkPivot.transform, mats, 2, 28.5f, 2.2f, 5, 0f, SocketType.BranchMedium);
            CreateBranchTier(trunkPivot.transform, mats, 3, 37.0f, 1.7f, 5, 36f, SocketType.BranchMedium);
            CreateBranchTier(trunkPivot.transform, mats, 4, 45.0f, 1.3f, 4, 15f, SocketType.BranchSmall);

            CreateFairyTier(trunkPivot.transform, mats, 0, 11.5f, 15.5f, 4, 0f, 11.5f);
            CreateFairyTier(trunkPivot.transform, mats, 1, 21.5f, 12.5f, 4, 45f, 9.5f);
            CreateFairyTier(trunkPivot.transform, mats, 2, 32.5f, 8.5f, 3, 20f, 7.2f);

            GameObject starSockObj = new GameObject("Socket_StarTopper");
            starSockObj.transform.SetParent(trunkPivot.transform, false);
            starSockObj.transform.localPosition = new Vector3(0f, 54.5f, 0f);
            AttachSocket starSock = starSockObj.AddComponent<AttachSocket>();
            MeshRenderer starInd = CreateSocketIndicator(starSockObj.transform, mats.SocketOrb, 1.8f);
            starSock.Configure(SocketType.StarTopper, "star_topper", true, false, starSockObj.transform, starInd);

            float[] lightHeights = { 14f, 28f, 42f };
            Light[] treeLights = new Light[lightHeights.Length];
            for (int i = 0; i < lightHeights.Length; i++)
            {
                GameObject lo = new GameObject($"TreeLight_{i}");
                lo.transform.SetParent(trunkPivot.transform, false);
                lo.transform.localPosition = new Vector3(0f, lightHeights[i], 0f);
                Light l = lo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.82f, 0.42f);
                l.range = 65f;
                l.intensity = 0f;
                l.enabled = false;
                treeLights[i] = l;
            }

            trunkCtrl.Configure(trunkPivot.transform, clamps, puffFx, tracker);
            return (tracker, treeLights);
        }

        private static void CreateBranchTier(
            Transform parent,
            MaterialSet mats,
            int tier,
            float height,
            float radius,
            int count,
            float angleOffsetDeg,
            SocketType type)
        {
            for (int i = 0; i < count; i++)
            {
                float deg = angleOffsetDeg + (360f / count) * i;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                GameObject sockObj = new GameObject($"Socket_Branch_T{tier}_{i}");
                sockObj.transform.SetParent(parent, false);
                sockObj.transform.localPosition = dir * radius + Vector3.up * height;
                sockObj.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);

                AttachSocket sock = sockObj.AddComponent<AttachSocket>();
                MeshRenderer ind = CreateSocketIndicator(sockObj.transform, mats.SocketOrb, 1.5f);
                sock.Configure(type, $"branch_t{tier}_{i}", true, false, sockObj.transform, ind);
            }
        }

        private static void CreateFairyTier(
            Transform parent,
            MaterialSet mats,
            int tier,
            float height,
            float radius,
            int count,
            float angleOffsetDeg,
            float widthScale)
        {
            for (int i = 0; i < count; i++)
            {
                float deg = angleOffsetDeg + (360f / count) * i;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                GameObject sockObj = new GameObject($"Socket_Fairy_T{tier}_{i}");
                sockObj.transform.SetParent(parent, false);
                sockObj.transform.localPosition = dir * radius + Vector3.up * height;
                sockObj.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);

                GameObject attachPt = new GameObject("AttachPoint");
                attachPt.transform.SetParent(sockObj.transform, false);
                attachPt.transform.localScale = new Vector3(widthScale, widthScale * 0.85f, widthScale * 0.85f);

                AttachSocket sock = sockObj.AddComponent<AttachSocket>();
                MeshRenderer ind = CreateSocketIndicator(sockObj.transform, mats.SocketOrb, 1.4f);
                sock.Configure(SocketType.FairyLights, $"fairy_t{tier}_{i}", true, false, attachPt.transform, ind);
            }
        }

        private static void BuildElfLadder(MaterialSet mats)
        {
            GameObject ladder = new GameObject("ElfLadder");
            ladder.transform.position = new Vector3(-14.5f, 0f, -2.0f);
            ladder.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = side < 0 ? "RailLeft" : "RailRight";
                rail.transform.SetParent(ladder.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.65f, 24.0f, 4.5f);
                rail.transform.localRotation = Quaternion.Euler(11f, 0f, 0f);
                rail.transform.localScale = new Vector3(0.18f, 50.0f, 0.18f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodCrate;
            }

            const int rungs = 36;
            for (int i = 0; i < rungs; i++)
            {
                float y = 0.8f + i * 1.32f;
                float z = -0.25f + i * 0.256f;
                GameObject rung = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rung.name = $"Rung_{i}";
                rung.transform.SetParent(ladder.transform, false);
                rung.transform.localPosition = new Vector3(0f, y, z);
                rung.transform.localScale = new Vector3(1.30f, 0.10f, 0.14f);
                rung.GetComponent<MeshRenderer>().sharedMaterial = mats.StandRed;
            }

            GameObject perch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            perch.name = "TopPerch";
            perch.transform.SetParent(ladder.transform, false);
            perch.transform.localPosition = new Vector3(0f, 48.0f, 9.2f);
            perch.transform.localScale = new Vector3(1.8f, 0.16f, 1.4f);
            perch.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodCrate;

            GameObject exitPoint = new GameObject("TopExitPoint");
            exitPoint.transform.SetParent(ladder.transform, false);
            exitPoint.transform.localPosition = new Vector3(0f, 48.2f, 9.2f);

            GameObject zoneObj = new GameObject("LadderTriggerZone");
            zoneObj.layer = 2;
            zoneObj.transform.SetParent(ladder.transform, false);
            zoneObj.transform.localPosition = new Vector3(0f, 24.0f, 4.4f);
            BoxCollider zoneCol = zoneObj.AddComponent<BoxCollider>();
            zoneCol.isTrigger = true;
            zoneCol.size = new Vector3(2.2f, 50.0f, 10.5f);
            LadderZone lz = zoneObj.AddComponent<LadderZone>();
            lz.Configure(exitPoint.transform, 12.0f);
        }

        private static void BuildBoostPad(MaterialSet mats)
        {
            GameObject pad = new GameObject("SpringBoostPad");
            pad.transform.position = new Vector3(10.0f, 0.02f, -10.0f);

            Rigidbody rb = pad.AddComponent<Rigidbody>();
            rb.mass = 2.4f;
            rb.linearDamping = 1.2f;
            rb.angularDamping = 1.2f;

            BoxCollider baseCol = pad.AddComponent<BoxCollider>();
            baseCol.center = new Vector3(0f, 0.14f, 0f);
            baseCol.size = new Vector3(1.05f, 0.28f, 1.05f);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(pad.transform, false);

            GameObject baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCyl.name = "PadBase";
            UnityEngine.Object.DestroyImmediate(baseCyl.GetComponent<Collider>());
            baseCyl.transform.SetParent(visual.transform, false);
            baseCyl.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            baseCyl.transform.localScale = new Vector3(1.05f, 0.07f, 1.05f);
            baseCyl.GetComponent<MeshRenderer>().sharedMaterial = mats.BoostWhite;

            GameObject topCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            topCyl.name = "SpringTop";
            UnityEngine.Object.DestroyImmediate(topCyl.GetComponent<Collider>());
            topCyl.transform.SetParent(visual.transform, false);
            topCyl.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            topCyl.transform.localScale = new Vector3(0.95f, 0.06f, 0.95f);
            topCyl.GetComponent<MeshRenderer>().sharedMaterial = mats.BoostRed;

            GameObject triggerObj = new GameObject("LaunchTrigger");
            triggerObj.layer = 2;
            triggerObj.transform.SetParent(pad.transform, false);
            triggerObj.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            BoxCollider trig = triggerObj.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(0.90f, 0.22f, 0.90f);

            GrabbableItem item = pad.AddComponent<GrabbableItem>();
            item.Configure(
                "Elf Spring Pad",
                ItemCategory.Equipment,
                SocketType.None,
                new Vector3(0f, -0.35f, 1.15f),
                Vector3.zero,
                6.0f,
                false,
                visual.transform,
                Array.Empty<AttachSocket>(),
                Array.Empty<GlowableVisual>());

            BoostPad boost = triggerObj.AddComponent<BoostPad>();
            boost.Configure(topCyl.transform, item, 42.0f);
        }

        private static void BuildSupplyCrates(PrefabSet prefabs, MaterialSet mats)
        {
            GameObject cratesRoot = new GameObject("SupplyCrates");

            var defs = new (string name, string label, Vector3 pos, float yaw, GrabbableItem[] items, bool withNote)[]
            {
                ("Crate_LargeBranches", "Large Branches", new Vector3(-13.5f, 0f, -15.0f), 32f, new[] { prefabs.BranchLarge }, true),
                ("Crate_MediumBranches", "Medium Branches", new Vector3(-16.5f, 0f, -9.0f), 62f, new[] { prefabs.BranchMedium }, false),
                ("Crate_SmallBranches", "Small Branches", new Vector3(-17.5f, 0f, -2.5f), 90f, new[] { prefabs.BranchSmall }, false),
                ("Crate_Baubles", "Baubles", new Vector3(13.5f, 0f, -15.0f), -32f, prefabs.Baubles, false),
                ("Crate_FairyLights", "Fairy Lights", new Vector3(16.5f, 0f, -9.0f), -62f, new[] { prefabs.FairyLights }, false),
                ("Crate_Presents", "Presents", new Vector3(17.5f, 0f, -2.5f), -90f, prefabs.Presents, false),
                ("Crate_StarTopper", "Star Topper", new Vector3(0.0f, 0f, -19.5f), 0f, new[] { prefabs.StarTopper }, false),
            };

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            foreach (var d in defs)
            {
                GameObject crateObj = new GameObject(d.name);
                crateObj.transform.SetParent(cratesRoot.transform, false);
                crateObj.transform.position = d.pos;
                crateObj.transform.rotation = Quaternion.Euler(0f, d.yaw, 0f);

                GameObject visual = new GameObject("CrateVisual");
                visual.transform.SetParent(crateObj.transform, false);

                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "CrateBox";
                box.transform.SetParent(visual.transform, false);
                box.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                box.transform.localScale = new Vector3(1.15f, 0.9f, 1.15f);
                box.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodCrate;

                GameObject snowCap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                snowCap.name = "SnowCap";
                UnityEngine.Object.DestroyImmediate(snowCap.GetComponent<Collider>());
                snowCap.transform.SetParent(visual.transform, false);
                snowCap.transform.localPosition = new Vector3(0f, 0.92f, 0f);
                snowCap.transform.localScale = new Vector3(1.22f, 0.08f, 1.22f);
                snowCap.GetComponent<MeshRenderer>().sharedMaterial = mats.SnowCap;

                GameObject spawnPt = new GameObject("SpawnPoint");
                spawnPt.transform.SetParent(crateObj.transform, false);
                spawnPt.transform.localPosition = new Vector3(0f, 1.35f, 0f);

                if (d.items != null && d.items.Length > 0 && d.items[0] != null)
                {
                    Transform srcVis = d.items[0].VisualRoot;
                    if (srcVis != null)
                    {
                        GameObject preview = UnityEngine.Object.Instantiate(srcVis.gameObject, crateObj.transform);
                        preview.name = "CratePreviewProp";
                        preview.transform.localPosition = new Vector3(0f, 1.28f, 0f);
                        preview.transform.localRotation = Quaternion.Euler(12f, 25f, 0f);
                        float pScale = d.items[0].Category == ItemCategory.Branch ? 0.046f
                                     : (d.items[0].Category == ItemCategory.Star ? 0.08f
                                     : (d.items[0].Category == ItemCategory.Bauble ? 0.18f
                                     : (d.items[0].Category == ItemCategory.Present ? 0.35f : 0.45f)));
                        preview.transform.localScale = Vector3.one * pScale;
                        foreach (var c in preview.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                        foreach (var s in preview.GetComponentsInChildren<AttachSocket>(true)) UnityEngine.Object.DestroyImmediate(s.gameObject);
                        foreach (var g in preview.GetComponentsInChildren<GlowableVisual>(true)) UnityEngine.Object.DestroyImmediate(g);
                        foreach (var l in preview.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l);
                    }
                }

                CreateWorldLabel(crateObj.transform, new Vector3(0f, 1.92f, 0f), d.label, builtinFont, new Vector2(1.6f, 0.42f), 48, null, null, 180f);

                if (d.withNote)
                {
                    GameObject noteBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    noteBoard.name = "ElfTutorialNote";
                    UnityEngine.Object.DestroyImmediate(noteBoard.GetComponent<Collider>());
                    noteBoard.transform.SetParent(crateObj.transform, false);
                    noteBoard.transform.localPosition = new Vector3(0f, 0.48f, 0.60f);
                    noteBoard.transform.localScale = new Vector3(1.06f, 0.68f, 0.04f);
                    noteBoard.GetComponent<MeshRenderer>().sharedMaterial = mats.SnowCap;

                    CreateWorldLabel(
                        crateObj.transform,
                        new Vector3(0f, 0.48f, 0.64f),
                        "ELF WORK NOTE:\n1) Hold LMB on log to lift!\n2) Snap items to glowing sockets.\n3) Use Ladder / Spring Pad.\n4) Star on top -> Pull Switch!",
                        builtinFont,
                        new Vector2(1.02f, 0.64f),
                        19,
                        Color.black,
                        new Color(1f, 0.96f, 0.82f, 0.96f),
                        180f);
                }

                SupplyCrate crateComp = crateObj.AddComponent<SupplyCrate>();
                crateComp.Configure(d.label, d.items, spawnPt.transform, visual.transform);
            }
        }

        private static (GameObject model, Avatar avatar, RuntimeAnimatorController controller) EnsureHumanoidAssetsAndBuildController()
        {
            const string modelPath = "Assets/Models/elf@T-Pose.fbx";
            var modelImp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (modelImp != null && modelImp.animationType != ModelImporterAnimationType.Human)
            {
                modelImp.animationType = ModelImporterAnimationType.Human;
                modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImp.SaveAndReimport();
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            Avatar elfAvatar = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (obj is Avatar av)
                {
                    elfAvatar = av;
                    break;
                }
            }

            AnimationClip ConfigureAndLoadClip(string path, bool loop)
            {
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp != null)
                {
                    bool dirty = false;
                    if (imp.animationType != ModelImporterAnimationType.Human)
                    {
                        imp.animationType = ModelImporterAnimationType.Human;
                        dirty = true;
                    }
                    if (elfAvatar != null && imp.sourceAvatar != elfAvatar)
                    {
                        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        imp.sourceAvatar = elfAvatar;
                        dirty = true;
                    }
                    var clips = imp.clipAnimations;
                    if (clips == null || clips.Length == 0)
                        clips = imp.defaultClipAnimations;
                    if (clips != null && clips.Length > 0 && clips[0].loopTime != loop)
                    {
                        clips[0].loopTime = loop;
                        imp.clipAnimations = clips;
                        dirty = true;
                    }
                    if (dirty)
                        imp.SaveAndReimport();
                }

                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                        return clip;
                }
                return null;
            }

            AnimationClip idleClip = ConfigureAndLoadClip("Assets/Animations/Player/elf@Idle.fbx", true);
            AnimationClip walkClip = ConfigureAndLoadClip("Assets/Animations/Player/elf@Walking.fbx", true);
            AnimationClip runClip = ConfigureAndLoadClip("Assets/Animations/Player/elf@Running.fbx", true);
            AnimationClip jumpClip = ConfigureAndLoadClip("Assets/Animations/Player/elf@Jumping Up.fbx", false);

            string ctrlPath = $"{AnimFolder}/ElfAnimator.controller";
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsCarrying", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine baseSm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = baseSm.AddState("Idle");
            idleState.motion = idleClip;
            baseSm.defaultState = idleState;

            AnimatorState walkState = baseSm.AddState("Walking");
            walkState.motion = walkClip;

            AnimatorState runState = baseSm.AddState("Running");
            runState.motion = runClip;

            AnimatorState jumpState = baseSm.AddState("Jumping");
            jumpState.motion = jumpClip;

            var tIdleToWalk = idleState.AddTransition(walkState);
            tIdleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            tIdleToWalk.hasExitTime = false;
            tIdleToWalk.duration = 0.12f;

            var tWalkToIdle = walkState.AddTransition(idleState);
            tWalkToIdle.AddCondition(AnimatorConditionMode.Less, 0.08f, "Speed");
            tWalkToIdle.hasExitTime = false;
            tWalkToIdle.duration = 0.15f;

            var tWalkToRun = walkState.AddTransition(runState);
            tWalkToRun.AddCondition(AnimatorConditionMode.Greater, 0.65f, "Speed");
            tWalkToRun.hasExitTime = false;
            tWalkToRun.duration = 0.14f;

            var tRunToWalk = runState.AddTransition(walkState);
            tRunToWalk.AddCondition(AnimatorConditionMode.Less, 0.60f, "Speed");
            tRunToWalk.hasExitTime = false;
            tRunToWalk.duration = 0.14f;

            var tAnyToJump = baseSm.AddAnyStateTransition(jumpState);
            tAnyToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            tAnyToJump.hasExitTime = false;
            tAnyToJump.duration = 0.08f;

            var tJumpToIdle = jumpState.AddTransition(idleState);
            tJumpToIdle.hasExitTime = true;
            tJumpToIdle.exitTime = 0.85f;
            tJumpToIdle.duration = 0.15f;

            ctrl.AddLayer("AdditiveCarryLayer");
            var layers = ctrl.layers;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Additive;
            layers[1].defaultWeight = 0.35f;
            ctrl.layers = layers;

            AnimatorStateMachine addSm = ctrl.layers[1].stateMachine;
            AnimatorState addNone = addSm.AddState("None");
            addSm.defaultState = addNone;
            AnimatorState addCarry = addSm.AddState("AdditiveCarryWalk");
            addCarry.motion = walkClip;

            var tAddOn = addNone.AddTransition(addCarry);
            tAddOn.AddCondition(AnimatorConditionMode.If, 0f, "IsCarrying");
            tAddOn.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            tAddOn.hasExitTime = false;
            tAddOn.duration = 0.15f;

            var tAddOff = addCarry.AddTransition(addNone);
            tAddOff.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCarrying");
            tAddOff.hasExitTime = false;
            tAddOff.duration = 0.15f;

            EditorUtility.SetDirty(ctrl);
            return (model, elfAvatar, ctrl);
        }

        private static (ElfPlayerController controller, PlayerGrabber grabber, Camera camera, Transform holdPoint, ParticleSystem sparkleFx) BuildElfPlayer(
            MaterialSet mats,
            GameObject elfModel,
            Avatar elfAvatar,
            RuntimeAnimatorController elfController)
        {
            GameObject player = new GameObject("ElfPlayer");
            player.transform.position = new Vector3(0f, 0.1f, -24.0f);
            Vector3 lookAtTree = new Vector3(0f, 1.5f, 0f) - player.transform.position;
            lookAtTree.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(lookAtTree, Vector3.up);

            GameObject camPivot = new GameObject("CameraPivot");
            camPivot.transform.SetParent(player.transform, false);
            camPivot.transform.localPosition = new Vector3(0f, 1.35f, 0f);

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(camPivot.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.08f, 0.24f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.06f;
            cam.farClipPlane = 450f;
            camObj.AddComponent<AudioListener>();
            var urpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            GameObject holdPoint = new GameObject("HoldPoint");
            holdPoint.transform.SetParent(camObj.transform, false);

            GameObject leftHand = new GameObject("LeftHandAnchor");
            leftHand.transform.SetParent(camObj.transform, false);
            GameObject rightHand = new GameObject("RightHandAnchor");
            rightHand.transform.SetParent(camObj.transform, false);

            ActiveRagdollController ragdollCtrl = null;
            if (elfModel != null)
            {
                GameObject cloneObj = UnityEngine.Object.Instantiate(elfModel, player.transform);
                cloneObj.name = "AnimationCloneRig";
                cloneObj.transform.localPosition = Vector3.zero;
                cloneObj.transform.localRotation = Quaternion.identity;

                foreach (var r in cloneObj.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;

                Animator cloneAnim = cloneObj.GetComponent<Animator>();
                if (cloneAnim == null)
                    cloneAnim = cloneObj.AddComponent<Animator>();
                cloneAnim.runtimeAnimatorController = elfController;
                cloneAnim.avatar = elfAvatar;
                cloneAnim.applyRootMotion = false;
                cloneAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                RigBuilder rigBuilder = cloneObj.AddComponent<RigBuilder>();
                GameObject ikRigObj = new GameObject("HandIKRig");
                ikRigObj.transform.SetParent(cloneObj.transform, false);
                Rig ikRig = ikRigObj.AddComponent<Rig>();
                rigBuilder.layers.Add(new RigLayer(ikRig, true));

                GameObject leftTarget = new GameObject("LeftHandIKTarget");
                leftTarget.transform.SetParent(cloneObj.transform, false);
                leftTarget.transform.localPosition = new Vector3(-0.25f, 1.0f, 0.45f);

                GameObject rightTarget = new GameObject("RightHandIKTarget");
                rightTarget.transform.SetParent(cloneObj.transform, false);
                rightTarget.transform.localPosition = new Vector3(0.25f, 1.0f, 0.45f);

                GameObject headTarget = new GameObject("HeadAimTarget");
                headTarget.transform.SetParent(cloneObj.transform, false);
                headTarget.transform.localPosition = new Vector3(0f, 1.45f, 4.0f);

                SetupTwoBoneIk(ikRigObj.transform, "LeftArmIK",
                    cloneAnim.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                    cloneAnim.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                    cloneAnim.GetBoneTransform(HumanBodyBones.LeftHand),
                    leftTarget.transform);

                SetupTwoBoneIk(ikRigObj.transform, "RightArmIK",
                    cloneAnim.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    cloneAnim.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    cloneAnim.GetBoneTransform(HumanBodyBones.RightHand),
                    rightTarget.transform);

                Transform headCloneBone = cloneAnim.GetBoneTransform(HumanBodyBones.Head);
                if (headCloneBone != null)
                {
                    GameObject headIkObj = new GameObject("HeadAimIK");
                    headIkObj.transform.SetParent(ikRigObj.transform, false);
                    MultiAimConstraint aim = headIkObj.AddComponent<MultiAimConstraint>();
                    aim.data.constrainedObject = headCloneBone;
                    aim.data.aimAxis = MultiAimConstraintData.Axis.Z;
                    aim.data.upAxis = MultiAimConstraintData.Axis.Y;
                    aim.data.limits = new Vector2(-55f, 55f);
                    var sources = new WeightedTransformArray();
                    sources.Add(new WeightedTransform(headTarget.transform, 1f));
                    aim.data.sourceObjects = sources;
                    aim.weight = 0.6f;
                }

                GameObject ragdollObj = UnityEngine.Object.Instantiate(elfModel, player.transform);
                ragdollObj.name = "ActiveRagdollRig";
                ragdollObj.transform.localPosition = Vector3.zero;
                ragdollObj.transform.localRotation = Quaternion.identity;

                Animator extraAnim = ragdollObj.GetComponent<Animator>();
                if (extraAnim != null)
                    UnityEngine.Object.DestroyImmediate(extraAnim);

                var ragdollRenderers = ragdollObj.GetComponentsInChildren<Renderer>(true);
                foreach (var r in ragdollRenderers)
                {
                    if (r is SkinnedMeshRenderer smr)
                        smr.updateWhenOffscreen = true;
                }

                var ragdollLookup = new Dictionary<string, Transform>();
                foreach (var t in ragdollObj.GetComponentsInChildren<Transform>(true))
                {
                    if (!ragdollLookup.ContainsKey(t.name))
                        ragdollLookup.Add(t.name, t);
                }

                var boneRbs = new Dictionary<HumanBodyBones, Rigidbody>();
                Transform cloneHips = cloneAnim.GetBoneTransform(HumanBodyBones.Hips);
                Rigidbody hipsRb = null;
                Transform ragHead = null;
                if (cloneHips != null && ragdollLookup.TryGetValue(cloneHips.name, out Transform ragHips))
                {
                    hipsRb = ragHips.gameObject.AddComponent<Rigidbody>();
                    hipsRb.mass = 16f;
                    hipsRb.useGravity = true;
                    hipsRb.linearDamping = 0.5f;
                    hipsRb.angularDamping = 4f;
                    hipsRb.interpolation = RigidbodyInterpolation.Interpolate;
                    hipsRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    CapsuleCollider hc = ragHips.gameObject.AddComponent<CapsuleCollider>();
                    hc.radius = 0.24f;
                    hc.height = 0.55f;
                    boneRbs[HumanBodyBones.Hips] = hipsRb;
                }

                var jointPairs = new (HumanBodyBones bone, HumanBodyBones parent, float spring, float radius, float height)[]
                {
                    (HumanBodyBones.Spine, HumanBodyBones.Hips, 1200f, 0.15f, 0.30f),
                    (HumanBodyBones.Chest, HumanBodyBones.Spine, 1200f, 0.15f, 0.30f),
                    (HumanBodyBones.Head, HumanBodyBones.Chest, 950f, 0.13f, 0.25f),
                    (HumanBodyBones.LeftUpperArm, HumanBodyBones.Chest, 750f, 0.06f, 0.24f),
                    (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, 650f, 0.05f, 0.22f),
                    (HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, 750f, 0.06f, 0.24f),
                    (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, 650f, 0.05f, 0.22f),
                    (HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, 950f, 0.08f, 0.32f),
                    (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, 850f, 0.06f, 0.30f),
                    (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, 950f, 0.08f, 0.32f),
                    (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, 850f, 0.06f, 0.30f),
                };

                foreach (var jp in jointPairs)
                {
                    Transform cBone = cloneAnim.GetBoneTransform(jp.bone);
                    if (cBone == null || !ragdollLookup.TryGetValue(cBone.name, out Transform rBone))
                        continue;

                    Rigidbody parentRb = boneRbs.TryGetValue(jp.parent, out Rigidbody prb) ? prb : hipsRb;
                    if (parentRb == null)
                        continue;

                    Rigidbody rb = rBone.gameObject.AddComponent<Rigidbody>();
                    rb.mass = 2.5f;
                    rb.useGravity = true;
                    rb.linearDamping = 1f;
                    rb.angularDamping = 1.5f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    if (jp.bone == HumanBodyBones.Head)
                        ragHead = rBone;

                    CapsuleCollider col = rBone.gameObject.AddComponent<CapsuleCollider>();
                    col.radius = jp.radius;
                    col.height = jp.height;

                    ConfigurableJoint cj = rBone.gameObject.AddComponent<ConfigurableJoint>();
                    cj.connectedBody = parentRb;
                    cj.xMotion = ConfigurableJointMotion.Locked;
                    cj.yMotion = ConfigurableJointMotion.Locked;
                    cj.zMotion = ConfigurableJointMotion.Locked;
                    cj.rotationDriveMode = RotationDriveMode.Slerp;
                    cj.slerpDrive = new JointDrive
                    {
                        positionSpring = jp.spring,
                        positionDamper = 45f,
                        maximumForce = float.MaxValue
                    };

                    ActiveRagdollJoint arj = rBone.gameObject.AddComponent<ActiveRagdollJoint>();
                    arj.Configure(cj, cBone);

                    boneRbs[jp.bone] = rb;
                }

                ragdollCtrl = player.AddComponent<ActiveRagdollController>();
                ragdollCtrl.Configure(
                    cloneAnim,
                    cloneObj.transform,
                    cloneHips,
                    hipsRb,
                    ragHead,
                    ikRig,
                    leftTarget.transform,
                    rightTarget.transform,
                    headTarget.transform,
                    ragdollRenderers);
            }

            GameObject sparkleObj = new GameObject("AttachSparkleFX");
            sparkleObj.transform.SetParent(player.transform, false);
            ParticleSystem sparkleFx = sparkleObj.AddComponent<ParticleSystem>();
            var sm = sparkleFx.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.duration = 0.5f;
            sm.startLifetime = 0.6f;
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.0f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            sm.startColor = new Color(1f, 0.90f, 0.38f, 1f);
            var sem = sparkleFx.emission;
            sem.rateOverTime = 0f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
            var ssh = sparkleFx.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 0.6f;
            sparkleFx.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.SnowParticle;

            ElfPlayerController controller = player.AddComponent<ElfPlayerController>();
            PlayerGrabber grabber = player.AddComponent<PlayerGrabber>();
            controller.Configure(camPivot.transform, leftHand.transform, rightHand.transform, ragdollCtrl, camObj.transform, grabber);

            return (controller, grabber, cam, holdPoint.transform, sparkleFx);
        }

        private static void SetupTwoBoneIk(Transform parent, string name, Transform root, Transform mid, Transform tip, Transform target)
        {
            if (root == null || mid == null || tip == null || target == null)
                return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TwoBoneIKConstraint ik = go.AddComponent<TwoBoneIKConstraint>();
            ik.data.root = root;
            ik.data.mid = mid;
            ik.data.tip = tip;
            ik.data.target = target;
            ik.data.targetPositionWeight = 1f;
            ik.data.targetRotationWeight = 0.5f;
        }

        private static (FinaleSwitch finaleSwitch, FinaleController finaleController, MeshRenderer indicatorRenderer, Transform leverPivot) BuildFinaleSwitchPost(MaterialSet mats)
        {
            GameObject post = new GameObject("FinaleSwitchPost");
            post.transform.position = new Vector3(9.0f, 0f, -18.0f);
            Vector3 awayFromPlayer = post.transform.position - new Vector3(0f, 0f, -24.0f);
            awayFromPlayer.y = 0f;
            post.transform.rotation = Quaternion.LookRotation(awayFromPlayer, Vector3.up);

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedestal.name = "Pedestal";
            pedestal.transform.SetParent(post.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            pedestal.transform.localScale = new Vector3(0.55f, 1.3f, 0.55f);
            pedestal.GetComponent<MeshRenderer>().sharedMaterial = mats.SwitchMetal;

            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "StatusBulb";
            bulb.transform.SetParent(post.transform, false);
            bulb.transform.localPosition = new Vector3(0f, 1.44f, 0f);
            bulb.transform.localScale = Vector3.one * 0.24f;
            MeshRenderer bulbMr = bulb.GetComponent<MeshRenderer>();
            bulbMr.sharedMaterial = mats.SwitchRed;

            GameObject leverPivot = new GameObject("LeverPivot");
            leverPivot.transform.SetParent(post.transform, false);
            leverPivot.transform.localPosition = new Vector3(0f, 1.05f, -0.26f);
            leverPivot.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);

            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            arm.transform.SetParent(leverPivot.transform, false);
            arm.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            arm.transform.localScale = new Vector3(0.06f, 0.26f, 0.06f);
            arm.GetComponent<MeshRenderer>().sharedMaterial = mats.GoldCap;

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            handle.transform.SetParent(leverPivot.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            handle.transform.localScale = Vector3.one * 0.16f;
            handle.GetComponent<MeshRenderer>().sharedMaterial = mats.StandRed;

            GameObject cable = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cable.name = "PowerCable";
            UnityEngine.Object.DestroyImmediate(cable.GetComponent<Collider>());
            Vector3 start = post.transform.position + new Vector3(0f, 0.04f, 0f);
            Vector3 end = new Vector3(0f, 0.04f, 0f);
            cable.transform.position = (start + end) * 0.5f;
            cable.transform.rotation = Quaternion.LookRotation(end - start, Vector3.up);
            cable.transform.localScale = new Vector3(0.08f, 0.05f, Vector3.Distance(start, end));
            cable.GetComponent<MeshRenderer>().sharedMaterial = mats.SwitchMetal;
            cable.transform.SetParent(post.transform, true);

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateWorldLabel(post.transform, new Vector3(0f, 1.82f, 0f), "LIGHTS ON SWITCH", builtinFont, new Vector2(1.6f, 0.42f), 40);

            FinaleSwitch fs = post.AddComponent<FinaleSwitch>();
            FinaleController fc = post.AddComponent<FinaleController>();
            return (fs, fc, bulbMr, leverPivot.transform);
        }

        private static (PrototypeHUD hud, ChristmasAudio audio) BuildHUDAndSystems(
            TreeStateTracker tracker,
            ElfPlayerController controller,
            PlayerGrabber grabber)
        {
            GameObject sysObj = new GameObject("GameSystems");
            ChristmasAudio audio = sysObj.AddComponent<ChristmasAudio>();

            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            GameObject canvasObj = new GameObject("HUDCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObj.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Image crosshair = CreateUIImage("CrosshairDot", canvasObj.transform, new Color(1f, 1f, 1f, 0.75f), new Vector2(10f, 10f));

            GameObject promptBox = CreateUIPanel("PromptBox", canvasObj.transform, new Color(0.06f, 0.09f, 0.14f, 0.78f),
                new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.36f), new Vector2(540f, 44f));
            Text promptLabel = CreateUIText("PromptText", promptBox.transform, font, string.Empty, 20, TextAnchor.MiddleCenter, Color.white);
            StretchFill(promptLabel.rectTransform);
            promptBox.SetActive(false);

            GameObject holdRoot = CreateUIPanel("HoldBarRoot", canvasObj.transform, new Color(0.05f, 0.05f, 0.08f, 0.85f),
                new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.31f), new Vector2(260f, 16f));
            Image holdFill = CreateUIImage("HoldBarFill", holdRoot.transform, new Color(0.95f, 0.80f, 0.25f, 1f), Vector2.zero);
            StretchFill(holdFill.rectTransform, 3f);
            holdFill.type = Image.Type.Filled;
            holdFill.fillMethod = Image.FillMethod.Horizontal;
            holdFill.fillAmount = 0f;
            holdRoot.SetActive(false);

            GameObject checklistPanel = CreateUIPanel("ChecklistPanel", canvasObj.transform, new Color(0.05f, 0.08f, 0.14f, 0.72f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 185f));
            checklistPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(204f, -116f);
            Text checklistText = CreateUIText("ChecklistText", checklistPanel.transform, font, string.Empty, 17, TextAnchor.UpperLeft, Color.white);
            checklistText.supportRichText = true;
            StretchFill(checklistText.rectTransform, 14f);

            GameObject controlsHint = CreateUIPanel("ControlsHint", canvasObj.transform, new Color(0.05f, 0.08f, 0.14f, 0.65f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(400f, 40f));
            controlsHint.GetComponent<RectTransform>().anchoredPosition = new Vector2(-220f, 36f);
            Text hintTxt = CreateUIText("HintText", controlsHint.transform, font, "WASD Move | V 1st/3rd Person | LMB/E Grab | RMB Throw | F12 Photo", 14, TextAnchor.MiddleCenter, new Color(0.9f, 0.94f, 1f));
            StretchFill(hintTxt.rectTransform, 6f);

            GameObject toastObj = CreateUIPanel("ToastBanner", canvasObj.transform, new Color(0.12f, 0.22f, 0.14f, 0.92f),
                new Vector2(0.5f, 0.85f), new Vector2(0.5f, 0.85f), new Vector2(520f, 46f));
            Text toastLabel = CreateUIText("ToastText", toastObj.transform, font, string.Empty, 20, TextAnchor.MiddleCenter, Color.white);
            StretchFill(toastLabel.rectTransform, 8f);
            toastObj.SetActive(false);

            GameObject finaleObj = CreateUIPanel("FinaleBanner", canvasObj.transform, new Color(0.10f, 0.06f, 0.08f, 0.68f),
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(680f, 110f));
            CanvasGroup finaleGroup = finaleObj.AddComponent<CanvasGroup>();
            finaleGroup.alpha = 0f;
            Text finaleText = CreateUIText("FinaleText", finaleObj.transform, font,
                "MERRY CHRISTMAS!\nThe Village Tree is Lit!", 34, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.45f));
            StretchFill(finaleText.rectTransform, 10f);

            GameObject introPanel = CreateUIPanel("IntroCard", canvasObj.transform, new Color(0.06f, 0.09f, 0.15f, 0.94f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(720f, 430f));
            Text introTitle = CreateUIText("IntroTitle", introPanel.transform, font,
                "NORTH POLE TREE CREW", 34, TextAnchor.UpperCenter, new Color(1f, 0.86f, 0.34f));
            introTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            introTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            introTitle.rectTransform.anchoredPosition = new Vector2(0f, -44f);
            introTitle.rectTransform.sizeDelta = new Vector2(660f, 52f);

            Text introBody = CreateUIText("IntroBody", introPanel.transform, font,
                "Disaster at the North Pole! The village tree didn't show up —\n" +
                "but we found an enormous fallen evergreen right here in the clearing.\n\n" +
                "1. Hold [LMB / E] on the fallen log to stand it upright.\n" +
                "2. Grab branches, baubles, fairy lights & presents from the crates.\n" +
                "3. Use the Elf Ladder or carry the Spring Pad to reach high sockets.\n" +
                "4. Place the Star on top, then pull the Lights-On Switch!\n\n" +
                "(Controls: WASD Move | Space Jump | LMB/E Grab | RMB Throw | F12 Photo)",
                19, TextAnchor.MiddleCenter, Color.white);
            introBody.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            introBody.rectTransform.sizeDelta = new Vector2(660f, 250f);

            Button startBtn = CreateUIButton("StartButton", introPanel.transform, font, "GET TO WORK! [Space / Click]",
                new Color(0.16f, 0.56f, 0.24f, 1f), new Vector2(0f, -162f), new Vector2(360f, 52f));

            GameObject pausePanel = CreateUIPanel("PauseMenu", canvasObj.transform, new Color(0.05f, 0.08f, 0.14f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440f, 380f));
            Text pauseTitle = CreateUIText("PauseTitle", pausePanel.transform, font, "PAUSED", 30, TextAnchor.UpperCenter, Color.white);
            pauseTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            pauseTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            pauseTitle.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            pauseTitle.rectTransform.sizeDelta = new Vector2(380f, 44f);

            Slider sensSlider = CreateUISlider("SensitivitySlider", pausePanel.transform, font, "Mouse Sensitivity", 0.04f, 0.5f, 0.16f, new Vector2(0f, 75f));
            Slider volSlider = CreateUISlider("VolumeSlider", pausePanel.transform, font, "Master Volume", 0f, 1f, 0.85f, new Vector2(0f, 15f));

            Button resumeBtn = CreateUIButton("ResumeButton", pausePanel.transform, font, "Resume", new Color(0.18f, 0.55f, 0.26f, 1f), new Vector2(0f, -55f), new Vector2(260f, 42f));
            Button resetBtn = CreateUIButton("ResetButton", pausePanel.transform, font, "Reset Tree", new Color(0.25f, 0.42f, 0.65f, 1f), new Vector2(0f, -108f), new Vector2(260f, 42f));
            Button quitBtn = CreateUIButton("QuitButton", pausePanel.transform, font, "Quit", new Color(0.68f, 0.20f, 0.20f, 1f), new Vector2(0f, -161f), new Vector2(260f, 42f));
            pausePanel.SetActive(false);

            PrototypeHUD hud = canvasObj.AddComponent<PrototypeHUD>();
            hud.Configure(
                tracker, controller, grabber,
                introPanel, startBtn,
                pausePanel, resumeBtn, resetBtn, quitBtn,
                sensSlider, volSlider,
                crosshair, promptBox, promptLabel,
                holdRoot, holdFill,
                checklistText, finaleGroup,
                toastObj, toastLabel);

            return (hud, audio);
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

        private static MeshRenderer CreateSocketIndicator(Transform parent, Material mat, float diameter)
        {
            GameObject ind = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ind.name = "SocketIndicator";
            UnityEngine.Object.DestroyImmediate(ind.GetComponent<Collider>());
            ind.transform.SetParent(parent, false);
            ind.transform.localScale = Vector3.one * diameter;
            MeshRenderer mr = ind.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.enabled = false;
            return mr;
        }

        private static void CreateWorldLabel(
            Transform parent,
            Vector3 localPos,
            string content,
            Font font,
            Vector2 worldSize,
            int fontSize,
            Color? textColor = null,
            Color? bgColor = null,
            float localYaw = 0f)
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
            bg.color = bgColor ?? new Color(0.06f, 0.10f, 0.16f, 0.82f);

            Text txt = CreateUIText("Label", canvasObj.transform, font, content, fontSize, TextAnchor.MiddleCenter, textColor ?? Color.white);
            StretchFill(txt.rectTransform, 6f);
        }

        private static Image CreateUIImage(string name, Transform parent, Color color, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        private static GameObject CreateUIPanel(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.sizeDelta = size;
            return go;
        }

        private static Text CreateUIText(string name, Transform parent, Font font, string content, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private static Button CreateUIButton(string name, Transform parent, Font font, string label, Color bgColor, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Button btn = go.AddComponent<Button>();

            Text txt = CreateUIText("Label", go.transform, font, label, 20, TextAnchor.MiddleCenter, Color.white);
            StretchFill(txt.rectTransform);
            return btn;
        }

        private static Slider CreateUISlider(string name, Transform parent, Font font, string label, float min, float max, float val, Vector2 anchoredPos)
        {
            GameObject row = new GameObject(name);
            row.transform.SetParent(parent, false);
            RectTransform rt = row.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(340f, 44f);

            Text lbl = CreateUIText("Label", row.transform, font, label, 16, TextAnchor.UpperLeft, Color.white);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            lbl.rectTransform.sizeDelta = new Vector2(340f, 24f);

            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            RectTransform srt = sliderObj.AddComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, -10f);
            srt.sizeDelta = new Vector2(320f, 20f);

            Image bg = CreateUIImage("Background", sliderObj.transform, new Color(0.2f, 0.24f, 0.30f, 1f), Vector2.zero);
            StretchFill(bg.rectTransform);

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform fart = fillArea.AddComponent<RectTransform>();
            StretchFill(fart);
            Image fill = CreateUIImage("Fill", fillArea.transform, new Color(0.25f, 0.75f, 0.38f, 1f), Vector2.zero);
            StretchFill(fill.rectTransform);

            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform hart = handleArea.AddComponent<RectTransform>();
            StretchFill(hart);
            Image handle = CreateUIImage("Handle", handleArea.transform, Color.white, new Vector2(18f, 24f));

            Slider slider = sliderObj.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = val;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            return slider;
        }

        private static void StretchFill(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var existing = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < existing.Count; i++)
            {
                if (existing[i].path == scenePath)
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing.ToArray();
                    return;
                }
            }
            existing.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = existing.ToArray();
        }
    }
}
