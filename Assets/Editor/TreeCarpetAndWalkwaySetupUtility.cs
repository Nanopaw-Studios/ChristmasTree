using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree.Editor
{
    public static class TreeCarpetAndWalkwaySetupUtility
    {
        private const string RootName = "TreeCarpetAndWalkway";
        private const string ParentName = "Environment & Props";
        private const string TextureFolder = "Assets/Textures/Carpet";
        private const string MaterialFolder = "Assets/Materials/Carpet";
        private const string MeshFolder = "Assets/Meshes";

        private const string RedAlbedoPath = TextureFolder + "/Carpet_Red_Albedo.png";
        private const string RedNormalPath = TextureFolder + "/Carpet_Red_Normal.png";
        private const string GoldAlbedoPath = TextureFolder + "/Carpet_Gold_Albedo.png";

        private const string RedMatPath = MaterialFolder + "/Mat_TreeCarpet_Red.mat";
        private const string GoldMatPath = MaterialFolder + "/Mat_TreeCarpet_Gold.mat";

        private const string RedMeshPath = MeshFolder + "/TreeCarpet_Red.asset";
        private const string GoldMeshPath = MeshFolder + "/TreeCarpet_Gold.asset";

        private const float CircleRadius = 12.5f;
        private const float RunnerCenterZ = 8.0f;
        private const float RunnerHalfWidth = 3.5f;
        private const float RunnerEndX = 42.35f;
        private const float CarpetTopY = 0.016f;
        private const float TrimTopY = 0.019f;
        private const float BevelWidth = 0.14f;
        private const float OuterTrimOuterOffset = 0.25f;
        private const float OuterTrimWidth = 0.44f;
        private const float InnerStripeOuterOffset = 0.88f;
        private const float InnerStripeWidth = 0.14f;
        private const float PedestalRingInner = 5.45f;
        private const float PedestalRingOuter = 5.82f;
        private const int CircleSegments = 96;
        private const int RunnerLengthSegments = 24;
        private const int RunnerWidthSegments = 16;

        [MenuItem("Tools/Christmas Tree/Build Tree Carpet & Door Walkway")]
        public static void BuildAll()
        {
            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(MeshFolder);

            EnsureTextures();
            Material redMat = EnsureRedMaterial();
            Material goldMat = EnsureGoldMaterial();

            Mesh redMesh = BuildAndSaveRedMesh();
            Mesh goldMesh = BuildAndSaveGoldMesh();

            GameObject parent = GameObject.Find(ParentName);
            Transform existing = parent != null ? parent.transform.Find(RootName) : GameObject.Find(RootName)?.transform;
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject(RootName);
            if (parent != null)
                root.transform.SetParent(parent.transform, false);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.isStatic = true;

            CreateMeshChild(root.transform, "Carpet_RedVelvet", redMesh, redMat);
            CreateMeshChild(root.transform, "Carpet_GoldTrim", goldMesh, goldMat);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[TreeCarpet] Built circular tree red carpet (R=12.5m) and warehouse door walkway to x=42.35, z=8.0.");
        }

        private static void CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static Mesh BuildAndSaveRedMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float rInner = CircleRadius - BevelWidth;
            float rHoleEdge = PedestalRingInner;
            float rHoleTop = PedestalRingInner + BevelWidth;

            var holeEdgeRing = new int[CircleSegments];
            var holeTopRing = new int[CircleSegments];
            var topRing = new int[CircleSegments];
            var outerRing = new int[CircleSegments];
            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = (i / (float)CircleSegments) * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);

                Vector3 innerEdgeNormal = new Vector3(-c * 0.45f, 0.89f, -s * 0.45f).normalized;
                holeEdgeRing[i] = AddVertex(verts, normals, uvs, new Vector3(c * rHoleEdge, 0f, s * rHoleEdge), innerEdgeNormal);
                holeTopRing[i] = AddVertex(verts, normals, uvs, new Vector3(c * rHoleTop, CarpetTopY, s * rHoleTop), Vector3.up);

                topRing[i] = AddVertex(verts, normals, uvs, new Vector3(c * rInner, CarpetTopY, s * rInner), Vector3.up);

                Vector3 edgeNormal = new Vector3(c * 0.45f, 0.89f, s * 0.45f).normalized;
                outerRing[i] = AddVertex(verts, normals, uvs, new Vector3(c * CircleRadius, 0f, s * CircleRadius), edgeNormal);
            }

            for (int i = 0; i < CircleSegments; i++)
            {
                int next = (i + 1) % CircleSegments;
                AddQuad(tris, holeEdgeRing[i], holeEdgeRing[next], holeTopRing[next], holeTopRing[i]);
                AddQuad(tris, holeTopRing[i], holeTopRing[next], topRing[next], topRing[i]);

                float midAngle = ((i + 0.5f) / CircleSegments) * Mathf.PI * 2f;
                float mx = Mathf.Cos(midAngle) * CircleRadius;
                float mz = Mathf.Sin(midAngle) * CircleRadius;
                bool insideMouth = mx > 0f && mz > RunnerCenterZ - RunnerHalfWidth + BevelWidth && mz < RunnerCenterZ + RunnerHalfWidth - BevelWidth;
                if (!insideMouth)
                {
                    AddQuad(tris, topRing[i], topRing[next], outerRing[next], outerRing[i]);
                }
            }

            float zMin = RunnerCenterZ - RunnerHalfWidth;
            float zMax = RunnerCenterZ + RunnerHalfWidth;
            float zInnerMin = zMin + BevelWidth;
            float zInnerMax = zMax - BevelWidth;
            float xEndInner = RunnerEndX - BevelWidth;

            var grid = new int[RunnerLengthSegments + 1, RunnerWidthSegments + 1];
            for (int iz = 0; iz <= RunnerWidthSegments; iz++)
            {
                float vz = iz / (float)RunnerWidthSegments;
                float z = Mathf.Lerp(zInnerMin, zInnerMax, vz);
                float xStart = CircleArcX(z, rInner);

                for (int ix = 0; ix <= RunnerLengthSegments; ix++)
                {
                    float vx = ix / (float)RunnerLengthSegments;
                    float x = Mathf.Lerp(xStart, xEndInner, vx);
                    grid[ix, iz] = AddVertex(verts, normals, uvs, new Vector3(x, CarpetTopY, z), Vector3.up);
                }
            }

            for (int ix = 0; ix < RunnerLengthSegments; ix++)
            {
                for (int iz = 0; iz < RunnerWidthSegments; iz++)
                {
                    AddQuad(tris, grid[ix, iz], grid[ix, iz + 1], grid[ix + 1, iz + 1], grid[ix + 1, iz]);
                }
            }

            AddRunnerBevelStrip(verts, normals, uvs, tris, zInnerMin, zMin, new Vector3(0f, 0.89f, -0.45f).normalized, false, rInner, xEndInner);
            AddRunnerBevelStrip(verts, normals, uvs, tris, zInnerMax, zMax, new Vector3(0f, 0.89f, 0.45f).normalized, true, rInner, xEndInner);

            int endInnerMin = AddVertex(verts, normals, uvs, new Vector3(xEndInner, CarpetTopY, zInnerMin), Vector3.up);
            int endInnerMax = AddVertex(verts, normals, uvs, new Vector3(xEndInner, CarpetTopY, zInnerMax), Vector3.up);
            Vector3 endNormal = new Vector3(0.45f, 0.89f, 0f).normalized;
            int endOuterMin = AddVertex(verts, normals, uvs, new Vector3(RunnerEndX, 0f, zMin), endNormal);
            int endOuterMax = AddVertex(verts, normals, uvs, new Vector3(RunnerEndX, 0f, zMax), endNormal);
            AddQuad(tris, endInnerMin, endInnerMax, endOuterMax, endOuterMin);

            Mesh mesh = new Mesh { name = "TreeCarpet_Red" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return SaveMeshAsset(mesh, RedMeshPath);
        }

        private static void AddRunnerBevelStrip(
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> tris,
            float zInner,
            float zOuter,
            Vector3 outerNormal,
            bool flipWinding,
            float rInner,
            float xEndInner)
        {
            float xStartInner = CircleArcX(zInner, rInner);
            float xStartOuter = CircleArcX(zOuter, CircleRadius);

            var innerIds = new int[RunnerLengthSegments + 1];
            var outerIds = new int[RunnerLengthSegments + 1];
            for (int ix = 0; ix <= RunnerLengthSegments; ix++)
            {
                float t = ix / (float)RunnerLengthSegments;
                float xi = Mathf.Lerp(xStartInner, xEndInner, t);
                float xo = Mathf.Lerp(xStartOuter, RunnerEndX, t);
                innerIds[ix] = AddVertex(verts, normals, uvs, new Vector3(xi, CarpetTopY, zInner), Vector3.up);
                outerIds[ix] = AddVertex(verts, normals, uvs, new Vector3(xo, 0f, zOuter), outerNormal);
            }

            for (int ix = 0; ix < RunnerLengthSegments; ix++)
            {
                if (flipWinding)
                    AddQuad(tris, innerIds[ix], outerIds[ix], outerIds[ix + 1], innerIds[ix + 1]);
                else
                    AddQuad(tris, innerIds[ix], innerIds[ix + 1], outerIds[ix + 1], outerIds[ix]);
            }
        }

        private static Mesh BuildAndSaveGoldMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float outerRMax = CircleRadius - OuterTrimOuterOffset;
            float outerRMin = outerRMax - OuterTrimWidth;
            float innerRMax = CircleRadius - InnerStripeOuterOffset;
            float innerRMin = innerRMax - InnerStripeWidth;

            AddTrimRingWithMouth(verts, normals, uvs, tris, outerRMin, outerRMax, TrimTopY, RunnerHalfWidth - OuterTrimOuterOffset - OuterTrimWidth);
            AddTrimRingWithMouth(verts, normals, uvs, tris, innerRMin, innerRMax, TrimTopY, RunnerHalfWidth - InnerStripeOuterOffset - InnerStripeWidth);
            AddFullRing(verts, normals, uvs, tris, PedestalRingInner, PedestalRingOuter, TrimTopY, 64);

            float zSouthOuter = RunnerCenterZ - RunnerHalfWidth + OuterTrimOuterOffset;
            float zSouthInner = zSouthOuter + OuterTrimWidth;
            float zNorthOuter = RunnerCenterZ + RunnerHalfWidth - OuterTrimOuterOffset;
            float zNorthInner = zNorthOuter - OuterTrimWidth;

            float xEndOuter = RunnerEndX - OuterTrimOuterOffset;
            float xEndInner = xEndOuter - OuterTrimWidth;

            AddRunnerTrimBar(verts, normals, uvs, tris, zSouthOuter, zSouthInner, outerRMin, xEndOuter, TrimTopY);
            AddRunnerTrimBar(verts, normals, uvs, tris, zNorthInner, zNorthOuter, outerRMin, xEndOuter, TrimTopY);
            AddRect(verts, normals, uvs, tris, xEndInner, xEndOuter, zSouthInner, zNorthInner, TrimTopY);

            float zSouthStripeOuter = RunnerCenterZ - RunnerHalfWidth + InnerStripeOuterOffset;
            float zSouthStripeInner = zSouthStripeOuter + InnerStripeWidth;
            float zNorthStripeOuter = RunnerCenterZ + RunnerHalfWidth - InnerStripeOuterOffset;
            float zNorthStripeInner = zNorthStripeOuter - InnerStripeWidth;

            float xEndStripeOuter = RunnerEndX - InnerStripeOuterOffset;
            float xEndStripeInner = xEndStripeOuter - InnerStripeWidth;

            AddRunnerTrimBar(verts, normals, uvs, tris, zSouthStripeOuter, zSouthStripeInner, innerRMin, xEndStripeOuter, TrimTopY);
            AddRunnerTrimBar(verts, normals, uvs, tris, zNorthStripeInner, zNorthStripeOuter, innerRMin, xEndStripeOuter, TrimTopY);
            AddRect(verts, normals, uvs, tris, xEndStripeInner, xEndStripeOuter, zSouthStripeInner, zNorthStripeInner, TrimTopY);

            Mesh mesh = new Mesh { name = "TreeCarpet_Gold" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return SaveMeshAsset(mesh, GoldMeshPath);
        }

        private static void AddTrimRingWithMouth(
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> tris,
            float rMin,
            float rMax,
            float y,
            float mouthHalfWidth)
        {
            float zLow = RunnerCenterZ - mouthHalfWidth;
            float zHigh = RunnerCenterZ + mouthHalfWidth;
            float rMid = 0.5f * (rMin + rMax);

            var innerIds = new int[CircleSegments];
            var outerIds = new int[CircleSegments];
            for (int i = 0; i < CircleSegments; i++)
            {
                float a = (i / (float)CircleSegments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                innerIds[i] = AddVertex(verts, normals, uvs, new Vector3(c * rMin, y, s * rMin), Vector3.up);
                outerIds[i] = AddVertex(verts, normals, uvs, new Vector3(c * rMax, y, s * rMax), Vector3.up);
            }

            for (int i = 0; i < CircleSegments; i++)
            {
                int next = (i + 1) % CircleSegments;
                float midA = ((i + 0.5f) / CircleSegments) * Mathf.PI * 2f;
                float mx = Mathf.Cos(midA) * rMid;
                float mz = Mathf.Sin(midA) * rMid;
                if (mx > 0f && mz > zLow && mz < zHigh)
                    continue;

                AddQuad(tris, innerIds[i], innerIds[next], outerIds[next], outerIds[i]);
            }
        }

        private static void AddFullRing(
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> tris,
            float rMin,
            float rMax,
            float y,
            int segments)
        {
            var innerIds = new int[segments];
            var outerIds = new int[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                innerIds[i] = AddVertex(verts, normals, uvs, new Vector3(c * rMin, y, s * rMin), Vector3.up);
                outerIds[i] = AddVertex(verts, normals, uvs, new Vector3(c * rMax, y, s * rMax), Vector3.up);
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                AddQuad(tris, innerIds[i], innerIds[next], outerIds[next], outerIds[i]);
            }
        }

        private static void AddRunnerTrimBar(
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> tris,
            float zMin,
            float zMax,
            float circleRadius,
            float xEnd,
            float y)
        {
            float xStartMin = CircleArcX(zMin, circleRadius);
            float xStartMax = CircleArcX(zMax, circleRadius);

            int a = AddVertex(verts, normals, uvs, new Vector3(xStartMin, y, zMin), Vector3.up);
            int b = AddVertex(verts, normals, uvs, new Vector3(xStartMax, y, zMax), Vector3.up);
            int c = AddVertex(verts, normals, uvs, new Vector3(xEnd, y, zMax), Vector3.up);
            int d = AddVertex(verts, normals, uvs, new Vector3(xEnd, y, zMin), Vector3.up);
            AddQuad(tris, a, b, c, d);
        }

        private static void AddRect(
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> tris,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            float y)
        {
            int a = AddVertex(verts, normals, uvs, new Vector3(xMin, y, zMin), Vector3.up);
            int b = AddVertex(verts, normals, uvs, new Vector3(xMin, y, zMax), Vector3.up);
            int c = AddVertex(verts, normals, uvs, new Vector3(xMax, y, zMax), Vector3.up);
            int d = AddVertex(verts, normals, uvs, new Vector3(xMax, y, zMin), Vector3.up);
            AddQuad(tris, a, b, c, d);
        }

        private static float CircleArcX(float z, float radius)
        {
            float under = radius * radius - z * z;
            return under > 0f ? Mathf.Sqrt(under) : 0f;
        }

        private static int AddVertex(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, Vector3 pos, Vector3 normal)
        {
            int idx = verts.Count;
            verts.Add(pos);
            normals.Add(normal);
            uvs.Add(new Vector2(pos.x * 0.5f, pos.z * 0.5f));
            return idx;
        }

        private static void AddTri(List<int> tris, int a, int b, int c)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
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
                existing.uv2 = built.uv2;
                existing.triangles = built.triangles;
                existing.RecalculateBounds();
                UnityEngine.Object.DestroyImmediate(built);
            }

            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static void EnsureTextures()
        {
            const int size = 256;
            GenerateRedCarpetTextures(size);
            GenerateGoldTrimTexture(size);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextureImport(RedAlbedoPath, true, false);
            ConfigureTextureImport(RedNormalPath, false, true);
            ConfigureTextureImport(GoldAlbedoPath, true, false);
        }

        private static void GenerateRedCarpetTextures(int size)
        {
            var albedo = new Texture2D(size, size, TextureFormat.RGB24, false);
            var normal = new Texture2D(size, size, TextureFormat.RGB24, false);
            var height = new float[size, size];

            var baseCol = new Color(0.54f, 0.075f, 0.105f);
            var darkCol = new Color(0.41f, 0.045f, 0.070f);
            var lightCol = new Color(0.64f, 0.115f, 0.145f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;

                    float weaveX = Mathf.Sin(u * Mathf.PI * 64f);
                    float weaveY = Mathf.Sin(v * Mathf.PI * 64f);
                    float weave = (weaveX * weaveY) * 0.5f + 0.5f;

                    float n1 = Hash01(x, y);
                    float n2 = Mathf.PerlinNoise(u * 12f + 3.1f, v * 12f + 7.4f);
                    float h = weave * 0.45f + n1 * 0.25f + n2 * 0.30f;
                    height[x, y] = h;

                    Color c = Color.Lerp(darkCol, baseCol, Mathf.Clamp01(n2 * 0.7f + weave * 0.3f));
                    c = Color.Lerp(c, lightCol, Mathf.Clamp01((h - 0.55f) * 1.4f));
                    albedo.SetPixel(x, y, c);
                }
            }

            const float strength = 2.2f;
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (height[xp, y] - height[xm, y]) * strength;
                    float dy = (height[x, yp] - height[x, ym]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normal.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));
                }
            }

            albedo.Apply();
            normal.Apply();
            WriteTexturePng(albedo, RedAlbedoPath);
            WriteTexturePng(normal, RedNormalPath);
            UnityEngine.Object.DestroyImmediate(albedo);
            UnityEngine.Object.DestroyImmediate(normal);
        }

        private static void GenerateGoldTrimTexture(int size)
        {
            var albedo = new Texture2D(size, size, TextureFormat.RGB24, false);
            var darkGold = new Color(0.68f, 0.49f, 0.14f);
            var brightGold = new Color(0.92f, 0.74f, 0.28f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float braid = 0.5f + 0.5f * Mathf.Sin((u + v) * Mathf.PI * 48f) * Mathf.Cos((u - v) * Mathf.PI * 48f);
                    float grain = Hash01(x, y) * 0.15f;
                    Color c = Color.Lerp(darkGold, brightGold, Mathf.Clamp01(braid * 0.85f + grain));
                    albedo.SetPixel(x, y, c);
                }
            }

            albedo.Apply();
            WriteTexturePng(albedo, GoldAlbedoPath);
            UnityEngine.Object.DestroyImmediate(albedo);
        }

        private static float Hash01(int x, int y)
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
        }

        private static void WriteTexturePng(Texture2D tex, string assetPath)
        {
            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        }

        private static void ConfigureTextureImport(string assetPath, bool srgb, bool isNormal)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        private static Material EnsureRedMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(RedMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_TreeCarpet_Red" };
                AssetDatabase.CreateAsset(mat, RedMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(RedAlbedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(RedNormalPath);

            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_MainTex", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.7f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.16f);
            mat.SetFloat("_ReceiveShadows", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureGoldMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(GoldMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_TreeCarpet_Gold" };
                AssetDatabase.CreateAsset(mat, GoldMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(GoldAlbedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(RedNormalPath);

            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_MainTex", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.4f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", 0.55f);
            mat.SetFloat("_Smoothness", 0.45f);
            mat.SetFloat("_ReceiveShadows", 1f);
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
