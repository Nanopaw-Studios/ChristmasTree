using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree.Editor
{
    public static class TreeElevatorSetupUtility
    {
        private const float HoleRadius = 5.45f;
        private const float ShaftDepth = 65.0f;
        private const float PlatformOuterRadius = 5.42f;
        private const float PlatformTopRadius = 5.18f;
        private const float PlatformTopY = 0.31f;
        private const float PlatformBottomY = -0.55f;
        private const float PistonRadius = 1.90f;
        private const float PistonLength = 18.0f;
        private const int Segments = 64;

        private const string ShaftMeshPath = "Assets/Meshes/TreeElevatorShaft.asset";
        private const string RimMeshPath = "Assets/Meshes/TreePitRimCollar.asset";
        private const string PlatformMeshPath = "Assets/Meshes/TreeElevatorPlatform.asset";
        private const string PlatformTrimMeshPath = "Assets/Meshes/TreeElevatorPlatformTrim.asset";
        private const string HatchLeftMeshPath = "Assets/Meshes/TreePitHatchLeft.asset";
        private const string HatchRightMeshPath = "Assets/Meshes/TreePitHatchRight.asset";
        private const string HatchTrimLeftMeshPath = "Assets/Meshes/TreePitHatchTrimLeft.asset";
        private const string HatchTrimRightMeshPath = "Assets/Meshes/TreePitHatchTrimRight.asset";

        [MenuItem("Tools/Christmas Tree/Build Tree Hole & Rising Platform")]
        public static void BuildAll()
        {
            TreeCarpetAndWalkwaySetupUtility.BuildAll();

            Material ironMat = LoadMaterial("Assets/Materials/Lighting/Mat_Fixture_Iron.mat", "Assets/Materials/Mat_Metal.mat");
            Material metalMat = LoadMaterial("Assets/Materials/Mat_Metal.mat", "Assets/Materials/Lighting/Mat_Fixture_Iron.mat");
            Material goldMat = LoadMaterial("Assets/Materials/Carpet/Mat_TreeCarpet_Gold.mat", "Assets/Materials/Mat_Metal.mat");

            BuildCsgFloorHole(ironMat);

            GameObject treeRoot = GameObject.Find("/Tree & Gameplay/TreeRoot");
            if (treeRoot == null)
                treeRoot = GameObject.Find("TreeRoot");
            if (treeRoot == null)
            {
                Debug.LogError("[TreeElevatorSetup] TreeRoot not found in scene.");
                return;
            }

            TreeTrunkController trunkController = treeRoot.GetComponent<TreeTrunkController>();
            Light pitGlowLight = BuildShaft(ironMat, metalMat, trunkController);
            (Transform hatchLeft, Transform hatchRight) = BuildHatchDoors(ironMat, goldMat);
            Transform platformRoot = BuildPlatform(treeRoot.transform, metalMat, goldMat);

            Transform trunkPivot = treeRoot.transform.Find("TrunkPivot");
            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;

            Transform pedestal = treeRoot.transform.Find("Pedastal");
            Transform clamps = treeRoot.transform.Find("StandClamps");
            Transform snowPuff = treeRoot.transform.Find("StandUpSnowPuff");

            if (trunkController != null)
            {
                var so = new SerializedObject(trunkController);
                AssignObject(so, "trunkPivot", trunkPivot);
                AssignObject(so, "platformRoot", platformRoot);
                AssignObject(so, "pedestalTransform", pedestal);
                AssignObject(so, "hatchDoorLeft", hatchLeft);
                AssignObject(so, "hatchDoorRight", hatchRight);
                AssignObject(so, "standClamps", clamps != null ? clamps.gameObject : null);
                AssignObject(so, "snowPuffFx", snowPuff != null ? snowPuff.GetComponent<ParticleSystem>() : null);
                AssignObject(so, "pitGlowLight", pitGlowLight);
                AssignObject(so, "stateTracker", treeRoot.GetComponent<TreeStateTracker>());
                var fallenProp = so.FindProperty("fallenEuler");
                if (fallenProp != null)
                    fallenProp.vector3Value = Vector3.zero;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(trunkController);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[TreeElevatorSetup] Built circular floor hole, underground shaft, rising platform, and wired TreeTrunkController.");
        }

        private static void BuildCsgFloorHole(Material cutMat)
        {
            GameObject csgRoot = GameObject.Find("/Level_CSG");
            if (csgRoot == null)
            {
                Debug.LogWarning("[TreeElevatorSetup] Level_CSG not found; skipping CSG floor hole.");
                return;
            }

            Transform existing = csgRoot.transform.Find("TreePitHoleCut");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            Type brushType = FindType("CsgBrush.Brush");
            if (brushType == null)
            {
                Debug.LogWarning("[TreeElevatorSetup] CsgBrush.Brush type not found.");
                return;
            }

            var holeGo = new GameObject("TreePitHoleCut");
            holeGo.transform.SetParent(csgRoot.transform, false);
            holeGo.transform.position = new Vector3(0f, -2.0f, 0f);
            holeGo.transform.rotation = Quaternion.identity;
            holeGo.transform.localScale = Vector3.one;
            holeGo.isStatic = true;

            Material holeMat = cutMat;
            Transform boxTf = csgRoot.transform.Find("Box");
            if (boxTf != null)
            {
                Component boxBrush = boxTf.GetComponent(brushType);
                if (boxBrush != null)
                {
                    var boxSo = new SerializedObject(boxBrush);
                    var boxMatProp = boxSo.FindProperty("material");
                    if (boxMatProp != null && boxMatProp.objectReferenceValue is Material existingBoxMat)
                        holeMat = existingBoxMat;
                }
            }

            Component brush = holeGo.AddComponent(brushType);
            var so = new SerializedObject(brush);

            SetEnumByName(so.FindProperty("shape"), "Cylinder");
            SetEnumByName(so.FindProperty("operation"), "Subtract");
            SetEnumByName(so.FindProperty("collision"), "Solid");

            var sizeProp = so.FindProperty("size");
            if (sizeProp != null)
                sizeProp.vector3Value = new Vector3(HoleRadius * 2f, 6.0f, HoleRadius * 2f);

            var sidesProp = so.FindProperty("sides");
            if (sidesProp != null)
                sidesProp.intValue = 24;

            var hollowProp = so.FindProperty("hollow");
            if (hollowProp != null)
                hollowProp.boolValue = false;

            var matProp = so.FindProperty("material");
            if (matProp != null && holeMat != null)
                matProp.objectReferenceValue = holeMat;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(brush);

            Type brushCsgType = FindType("CsgBrush.Editor.BrushCsg");
            if (brushCsgType != null)
            {
                brushCsgType.GetMethod("ClearCaches", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                brushCsgType.GetMethod("InvalidateGrouping", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                brushCsgType.GetMethod("MarkAllDirty", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                brushCsgType.GetMethod("RebuildAllNow", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
            }
        }

        private static Light BuildShaft(Material ironMat, Material metalMat, TreeTrunkController trunkController)
        {
            GameObject envParent = GameObject.Find("/Environment & Props");
            Transform existing = envParent != null
                ? envParent.transform.Find("TreeElevatorShaft")
                : GameObject.Find("TreeElevatorShaft")?.transform;
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var shaftRoot = new GameObject("TreeElevatorShaft");
            if (envParent != null)
                shaftRoot.transform.SetParent(envParent.transform, false);
            shaftRoot.transform.position = Vector3.zero;
            shaftRoot.transform.rotation = Quaternion.identity;
            shaftRoot.transform.localScale = Vector3.one;
            shaftRoot.isStatic = true;

            Mesh shaftMesh = BuildAndSaveShaftMesh();
            var wallsGo = CreateMeshObject(shaftRoot.transform, "ShaftWalls", shaftMesh, ironMat, true);
            wallsGo.isStatic = true;

            Mesh rimMesh = BuildAndSaveRimCollarMesh();
            var rimGo = CreateMeshObject(shaftRoot.transform, "PitRimCollar", rimMesh, metalMat, false);
            rimGo.isStatic = true;

            var lightGo = new GameObject("TreePitGlowLight");
            lightGo.transform.SetParent(shaftRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -4.5f, 0f);
            var pitLight = lightGo.AddComponent<Light>();
            pitLight.type = LightType.Point;
            pitLight.color = new Color(1.0f, 0.72f, 0.35f, 1f);
            pitLight.range = 28f;
            pitLight.intensity = 6.0f;
            pitLight.shadows = LightShadows.None;

            var deepLightGo = new GameObject("TreePitDeepLight");
            deepLightGo.transform.SetParent(shaftRoot.transform, false);
            deepLightGo.transform.localPosition = new Vector3(0f, -18.0f, 0f);
            var deepLight = deepLightGo.AddComponent<Light>();
            deepLight.type = LightType.Point;
            deepLight.color = new Color(0.95f, 0.55f, 0.22f, 1f);
            deepLight.range = 32f;
            deepLight.intensity = 10.0f;
            deepLight.shadows = LightShadows.None;

            var safetyGo = new GameObject("TreePitSafetyTrigger");
            safetyGo.transform.SetParent(shaftRoot.transform, false);
            safetyGo.transform.localPosition = new Vector3(0f, -3.5f, 0f);
            var box = safetyGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(HoleRadius * 1.94f, 4.0f, HoleRadius * 1.94f);
            var trigger = safetyGo.AddComponent<TreePitSafetyTrigger>();
            var tso = new SerializedObject(trigger);
            AssignObject(tso, "trunkController", trunkController);
            tso.ApplyModifiedPropertiesWithoutUndo();

            return pitLight;
        }

        private static (Transform left, Transform right) BuildHatchDoors(Material ironMat, Material goldMat)
        {
            GameObject envParent = GameObject.Find("/Environment & Props");
            Transform existing = envParent != null
                ? envParent.transform.Find("TreePitHatchDoor")
                : GameObject.Find("TreePitHatchDoor")?.transform;
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var hatchRoot = new GameObject("TreePitHatchDoor");
            if (envParent != null)
                hatchRoot.transform.SetParent(envParent.transform, false);
            hatchRoot.transform.position = Vector3.zero;
            hatchRoot.transform.rotation = Quaternion.identity;
            hatchRoot.transform.localScale = Vector3.one;

            Mesh leftMesh = BuildAndSaveHatchLeafMesh(true, HatchLeftMeshPath, "TreePitHatchLeft");
            Mesh rightMesh = BuildAndSaveHatchLeafMesh(false, HatchRightMeshPath, "TreePitHatchRight");
            Mesh leftTrim = BuildAndSaveHatchTrimMesh(true, HatchTrimLeftMeshPath, "TreePitHatchTrimLeft");
            Mesh rightTrim = BuildAndSaveHatchTrimMesh(false, HatchTrimRightMeshPath, "TreePitHatchTrimRight");

            GameObject leftGo = CreateMeshObject(hatchRoot.transform, "HatchDoorLeft", leftMesh, ironMat, true);
            var leftCol = leftGo.AddComponent<MeshCollider>();
            leftCol.sharedMesh = leftMesh;
            CreateMeshObject(leftGo.transform, "SeamTrim", leftTrim, goldMat, false);

            GameObject rightGo = CreateMeshObject(hatchRoot.transform, "HatchDoorRight", rightMesh, ironMat, true);
            var rightCol = rightGo.AddComponent<MeshCollider>();
            rightCol.sharedMesh = rightMesh;
            CreateMeshObject(rightGo.transform, "SeamTrim", rightTrim, goldMat, false);

            return (leftGo.transform, rightGo.transform);
        }

        private static Mesh BuildAndSaveHatchLeafMesh(bool isLeft, string path, string meshName)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float r = HoleRadius - 0.02f;
            float yTop = 0.015f;
            float yBot = -0.18f;
            int halfSegs = Segments / 2;
            float startAngle = isLeft ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f;
            float endAngle = startAngle + Mathf.PI;
            float seamX = isLeft ? -0.012f : 0.012f;

            int topCenter = AddVert(verts, normals, uvs, new Vector3(seamX, yTop, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            var topArc = new int[halfSegs + 1];
            for (int i = 0; i <= halfSegs; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, i / (float)halfSegs);
                float x = Mathf.Cos(a) * r;
                if (isLeft && x > seamX) x = seamX;
                if (!isLeft && x < seamX) x = seamX;
                float z = Mathf.Sin(a) * r;
                topArc[i] = AddVert(verts, normals, uvs, new Vector3(x, yTop, z), Vector3.up, new Vector2(x * 0.25f + 0.5f, z * 0.25f + 0.5f));
            }
            for (int i = 0; i < halfSegs; i++)
            {
                tris.Add(topCenter);
                tris.Add(topArc[i + 1]);
                tris.Add(topArc[i]);
            }

            int botCenter = AddVert(verts, normals, uvs, new Vector3(seamX, yBot, 0f), Vector3.down, new Vector2(0.5f, 0.5f));
            var botArc = new int[halfSegs + 1];
            for (int i = 0; i <= halfSegs; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, i / (float)halfSegs);
                float x = Mathf.Cos(a) * r;
                if (isLeft && x > seamX) x = seamX;
                if (!isLeft && x < seamX) x = seamX;
                float z = Mathf.Sin(a) * r;
                botArc[i] = AddVert(verts, normals, uvs, new Vector3(x, yBot, z), Vector3.down, new Vector2(x * 0.25f + 0.5f, z * 0.25f + 0.5f));
            }
            for (int i = 0; i < halfSegs; i++)
            {
                tris.Add(botCenter);
                tris.Add(botArc[i]);
                tris.Add(botArc[i + 1]);
            }

            Vector3 seamNormal = isLeft ? Vector3.right : Vector3.left;
            int s0 = AddVert(verts, normals, uvs, new Vector3(seamX, yTop, -r), seamNormal, new Vector2(0f, 1f));
            int s1 = AddVert(verts, normals, uvs, new Vector3(seamX, yTop, r), seamNormal, new Vector2(1f, 1f));
            int s2 = AddVert(verts, normals, uvs, new Vector3(seamX, yBot, r), seamNormal, new Vector2(1f, 0f));
            int s3 = AddVert(verts, normals, uvs, new Vector3(seamX, yBot, -r), seamNormal, new Vector2(0f, 0f));
            if (isLeft)
                AddQuad(tris, s0, s1, s2, s3);
            else
                AddQuad(tris, s1, s0, s3, s2);

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, path);
        }

        private static Mesh BuildAndSaveHatchTrimMesh(bool isLeft, string path, string meshName)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float r = HoleRadius - 0.08f;
            float y = 0.022f;
            float x0 = isLeft ? -0.22f : 0.015f;
            float x1 = isLeft ? -0.015f : 0.22f;
            float zSpan = Mathf.Sqrt(Mathf.Max(0f, r * r - 0.22f * 0.22f));

            int a0 = AddVert(verts, normals, uvs, new Vector3(x0, y, -zSpan), Vector3.up, new Vector2(0f, 0f));
            int a1 = AddVert(verts, normals, uvs, new Vector3(x0, y, zSpan), Vector3.up, new Vector2(0f, 4f));
            int a2 = AddVert(verts, normals, uvs, new Vector3(x1, y, zSpan), Vector3.up, new Vector2(1f, 4f));
            int a3 = AddVert(verts, normals, uvs, new Vector3(x1, y, -zSpan), Vector3.up, new Vector2(1f, 0f));
            AddQuad(tris, a0, a1, a2, a3);

            int halfSegs = Segments / 2;
            float startAngle = isLeft ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f;
            float endAngle = startAngle + Mathf.PI;
            float rIn = r - 0.34f;
            float rOut = r - 0.14f;

            var inIds = new int[halfSegs + 1];
            var outIds = new int[halfSegs + 1];
            for (int i = 0; i <= halfSegs; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, i / (float)halfSegs);
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                inIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rIn, y, s * rIn), Vector3.up, new Vector2(c * 2f, s * 2f));
                outIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rOut, y, s * rOut), Vector3.up, new Vector2(c * 2f, s * 2f));
            }
            for (int i = 0; i < halfSegs; i++)
            {
                AddQuad(tris, inIds[i], inIds[i + 1], outIds[i + 1], outIds[i]);
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, path);
        }

        private static Transform BuildPlatform(Transform treeRoot, Material metalMat, Material goldMat)
        {
            Transform existing = treeRoot.Find("TreeElevatorPlatform");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var platformRoot = new GameObject("TreeElevatorPlatform");
            platformRoot.transform.SetParent(treeRoot, false);
            platformRoot.transform.localPosition = Vector3.zero;
            platformRoot.transform.localRotation = Quaternion.identity;
            platformRoot.transform.localScale = Vector3.one;

            Mesh platformMesh = BuildAndSavePlatformMesh();
            var deckGo = CreateMeshObject(platformRoot.transform, "PlatformDeck", platformMesh, metalMat, true);
            var col = deckGo.AddComponent<MeshCollider>();
            col.sharedMesh = platformMesh;

            Mesh trimMesh = BuildAndSavePlatformTrimMesh();
            CreateMeshObject(platformRoot.transform, "PlatformTrimRing", trimMesh, goldMat, false);

            return platformRoot.transform;
        }

        private static GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Material mat, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        private static Mesh BuildAndSaveShaftMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float r = HoleRadius;
            AddInwardCylinderBand(verts, normals, uvs, tris, r, r, 0f, -ShaftDepth, 0.25f);

            int centerBottom = AddVert(verts, normals, uvs, new Vector3(0f, -ShaftDepth, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            var bottomRing = new int[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                bottomRing[i] = AddVert(verts, normals, uvs, new Vector3(c * r, -ShaftDepth, s * r), Vector3.up, new Vector2(c * 0.5f + 0.5f, s * 0.5f + 0.5f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                tris.Add(centerBottom);
                tris.Add(bottomRing[next]);
                tris.Add(bottomRing[i]);
            }

            float[] ringHeights = { -2.0f, -8.0f, -16.0f, -24.0f, -32.0f, -40.0f, -48.0f, -56.0f };
            for (int k = 0; k < ringHeights.Length; k++)
            {
                float yTop = ringHeights[k];
                float yBot = yTop - 0.35f;
                float rIn = r - 0.14f;
                AddRingCapUp(verts, normals, uvs, tris, rIn, r, yTop);
                AddInwardCylinderBand(verts, normals, uvs, tris, rIn, rIn, yTop, yBot, 0.25f);
                AddRingCapDown(verts, normals, uvs, tris, rIn, r, yBot);
            }

            Mesh mesh = new Mesh { name = "TreeElevatorShaft" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, ShaftMeshPath);
        }

        private static Mesh BuildAndSaveRimCollarMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float rInner = HoleRadius - 0.06f;
            float rOuter = HoleRadius + 0.08f;
            float yTop = 0.032f;
            float yBot = -0.18f;

            AddRingCapUp(verts, normals, uvs, tris, rInner, rOuter, yTop);
            AddInwardCylinderBand(verts, normals, uvs, tris, rInner, rInner, yTop, yBot, 0.5f);
            AddOutwardCylinderBand(verts, normals, uvs, tris, rOuter, rOuter, yTop, 0f, 0.5f);

            Mesh mesh = new Mesh { name = "TreePitRimCollar" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, RimMeshPath);
        }

        private static Mesh BuildAndSavePlatformMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int topCenter = AddVert(verts, normals, uvs, new Vector3(0f, PlatformTopY, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            var topRing = new int[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                topRing[i] = AddVert(verts, normals, uvs, new Vector3(c * PlatformTopRadius, PlatformTopY, s * PlatformTopRadius), Vector3.up, new Vector2(c * 2f, s * 2f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                tris.Add(topCenter);
                tris.Add(topRing[next]);
                tris.Add(topRing[i]);
            }

            AddOutwardCylinderBand(verts, normals, uvs, tris, PlatformTopRadius, PlatformOuterRadius, PlatformTopY, 0.01f, 0.5f);
            AddOutwardCylinderBand(verts, normals, uvs, tris, PlatformOuterRadius, PlatformOuterRadius, 0.01f, PlatformBottomY, 0.5f);
            AddRingCapDown(verts, normals, uvs, tris, PistonRadius, PlatformOuterRadius, PlatformBottomY);
            AddOutwardCylinderBand(verts, normals, uvs, tris, PistonRadius, PistonRadius, PlatformBottomY, PlatformBottomY - PistonLength, 0.25f);

            Mesh mesh = new Mesh { name = "TreeElevatorPlatform" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, PlatformMeshPath);
        }

        private static Mesh BuildAndSavePlatformTrimMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            AddRingCapUp(verts, normals, uvs, tris, PlatformTopRadius - 0.18f, PlatformTopRadius, PlatformTopY + 0.006f);

            Mesh mesh = new Mesh { name = "TreeElevatorPlatformTrim" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return SaveMeshAsset(mesh, PlatformTrimMeshPath);
        }

        private static void AddInwardCylinderBand(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float rTop, float rBot, float yTop, float yBot, float uvScale)
        {
            var topIds = new int[Segments + 1];
            var botIds = new int[Segments + 1];
            float dy = yTop - yBot;
            float dr = rBot - rTop;

            for (int i = 0; i <= Segments; i++)
            {
                float u = (i / (float)Segments);
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                Vector3 n = new Vector3(-c * dy, -dr, -s * dy).normalized;

                topIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rTop, yTop, s * rTop), n, new Vector2(u * 8f, yTop * uvScale));
                botIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rBot, yBot, s * rBot), n, new Vector2(u * 8f, yBot * uvScale));
            }

            for (int i = 0; i < Segments; i++)
            {
                AddQuad(tris, topIds[i], botIds[i], botIds[i + 1], topIds[i + 1]);
            }
        }

        private static void AddOutwardCylinderBand(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float rTop, float rBot, float yTop, float yBot, float uvScale)
        {
            var topIds = new int[Segments + 1];
            var botIds = new int[Segments + 1];
            float dy = yTop - yBot;
            float dr = rBot - rTop;

            for (int i = 0; i <= Segments; i++)
            {
                float u = (i / (float)Segments);
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                Vector3 n = new Vector3(c * dy, dr, s * dy).normalized;

                topIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rTop, yTop, s * rTop), n, new Vector2(u * 8f, yTop * uvScale));
                botIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rBot, yBot, s * rBot), n, new Vector2(u * 8f, yBot * uvScale));
            }

            for (int i = 0; i < Segments; i++)
            {
                AddQuad(tris, topIds[i], topIds[i + 1], botIds[i + 1], botIds[i]);
            }
        }

        private static void AddRingCapUp(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float rIn, float rOut, float y)
        {
            var inIds = new int[Segments];
            var outIds = new int[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                inIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rIn, y, s * rIn), Vector3.up, new Vector2(c * rIn * 0.25f, s * rIn * 0.25f));
                outIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rOut, y, s * rOut), Vector3.up, new Vector2(c * rOut * 0.25f, s * rOut * 0.25f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                AddQuad(tris, inIds[i], inIds[next], outIds[next], outIds[i]);
            }
        }

        private static void AddRingCapDown(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float rIn, float rOut, float y)
        {
            var inIds = new int[Segments];
            var outIds = new int[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                inIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rIn, y, s * rIn), Vector3.down, new Vector2(c * rIn * 0.25f, s * rIn * 0.25f));
                outIds[i] = AddVert(verts, normals, uvs, new Vector3(c * rOut, y, s * rOut), Vector3.down, new Vector2(c * rOut * 0.25f, s * rOut * 0.25f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                AddQuad(tris, inIds[i], outIds[i], outIds[next], inIds[next]);
            }
        }

        private static int AddVert(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, Vector3 p, Vector3 n, Vector2 uv)
        {
            int idx = verts.Count;
            verts.Add(p);
            normals.Add(n);
            uvs.Add(uv);
            return idx;
        }

        private static void AddQuad(List<int> tris, int a, int b, int c, int d)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
            tris.Add(a);
            tris.Add(c);
            tris.Add(d);
        }

        private static Mesh SaveMeshAsset(Mesh built, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, path);
                existing = built;
            }
            else
            {
                existing.Clear();
                existing.vertices = built.vertices;
                existing.normals = built.normals;
                existing.tangents = built.tangents;
                existing.uv = built.uv;
                existing.triangles = built.triangles;
                existing.RecalculateBounds();
                UnityEngine.Object.DestroyImmediate(built);
            }
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Material LoadMaterial(string primaryPath, string fallbackPath)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(primaryPath);
            if (mat == null)
                mat = AssetDatabase.LoadAssetAtPath<Material>(fallbackPath);
            return mat;
        }

        private static void AssignObject(SerializedObject so, string propName, UnityEngine.Object obj)
        {
            var p = so.FindProperty(propName);
            if (p != null)
                p.objectReferenceValue = obj;
        }

        private static void SetEnumByName(SerializedProperty prop, string enumName)
        {
            if (prop == null)
                return;
            string[] names = prop.enumNames;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], enumName, StringComparison.OrdinalIgnoreCase))
                {
                    prop.enumValueIndex = i;
                    return;
                }
            }
        }

        private static Type FindType(string fullName)
        {
            Type t = Type.GetType(fullName + ", CsgBrush");
            if (t != null)
                return t;
            t = Type.GetType(fullName + ", CsgBrush.Editor");
            if (t != null)
                return t;
            return Type.GetType(fullName);
        }
    }
}
