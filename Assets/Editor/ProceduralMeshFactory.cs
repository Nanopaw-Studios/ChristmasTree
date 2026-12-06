using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ChristmasTree.Editor
{
    public static class ProceduralMeshFactory
    {
        public const string MeshFolder = "Assets/Meshes";
        public const string TextureFolder = "Assets/Textures";

        public static void EnsureFolder(string folderPath)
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

        public static Mesh SaveMeshAsset(Mesh mesh, string assetName)
        {
            EnsureFolder(MeshFolder);
            string path = $"{MeshFolder}/{assetName}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        public static Texture2D CreateSnowflakeTexture()
        {
            EnsureFolder(TextureFolder);
            string path = $"{TextureFolder}/SnowflakeTex.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null)
                AssetDatabase.DeleteAsset(path);

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "SnowflakeTex";
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            AssetDatabase.CreateAsset(tex, path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Mesh CreateTrunkMesh()
        {
            const int sides = 12;
            const int rings = 8;
            const float height = 54.0f;
            const float baseRadius = 3.8f;
            const float topRadius = 0.9f;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            for (int r = 0; r < rings; r++)
            {
                float t0 = (float)r / rings;
                float t1 = (float)(r + 1) / rings;
                float y0 = t0 * height;
                float y1 = t1 * height;
                float r0 = Mathf.Lerp(baseRadius, topRadius, t0);
                float r1 = Mathf.Lerp(baseRadius, topRadius, t1);

                for (int s = 0; s < sides; s++)
                {
                    float a0 = (float)s / sides * Mathf.PI * 2f;
                    float a1 = (float)(s + 1) / sides * Mathf.PI * 2f;

                    Vector3 p00 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                    Vector3 p01 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);

                    AddQuadFlat(verts, tris, uvs, p00, p01, p11, p10);
                }
            }

            Vector3 topCenter = new Vector3(0f, height, 0f);
            Vector3 botCenter = Vector3.zero;
            for (int s = 0; s < sides; s++)
            {
                float a0 = (float)s / sides * Mathf.PI * 2f;
                float a1 = (float)(s + 1) / sides * Mathf.PI * 2f;
                AddTriFlat(verts, tris, uvs,
                    topCenter,
                    new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius),
                    new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius));
                AddTriFlat(verts, tris, uvs,
                    botCenter,
                    new Vector3(Mathf.Cos(a0) * baseRadius, 0f, Mathf.Sin(a0) * baseRadius),
                    new Vector3(Mathf.Cos(a1) * baseRadius, 0f, Mathf.Sin(a1) * baseRadius));
            }

            return BuildMesh("TrunkMesh", verts, tris, uvs);
        }

        public static Mesh CreatePineBoughMesh()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            Vector3 tip = new Vector3(0f, -0.04f, 1.0f);
            Vector3 baseTop = new Vector3(0f, 0.22f, 0f);
            Vector3 baseBot = new Vector3(0f, -0.13f, 0f);
            Vector3 baseLeft = new Vector3(-0.42f, 0.04f, 0.14f);
            Vector3 baseRight = new Vector3(0.42f, 0.04f, 0.14f);

            AddTriFlat(verts, tris, uvs, baseTop, tip, baseLeft);
            AddTriFlat(verts, tris, uvs, baseTop, baseRight, tip);
            AddTriFlat(verts, tris, uvs, baseBot, baseLeft, tip);
            AddTriFlat(verts, tris, uvs, baseBot, tip, baseRight);
            AddTriFlat(verts, tris, uvs, baseTop, baseLeft, baseBot);
            AddTriFlat(verts, tris, uvs, baseTop, baseBot, baseRight);

            return BuildMesh("PineBoughMesh", verts, tris, uvs);
        }

        public static Mesh CreateStarMesh()
        {
            const float outerR = 0.45f;
            const float innerR = 0.20f;
            const float depth = 0.16f;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            Vector3 frontCenter = new Vector3(0f, 0f, depth);
            Vector3 backCenter = new Vector3(0f, 0f, -depth);

            Vector3[] ring = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0) ? outerR : innerR;
                ring[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
            }

            for (int i = 0; i < 10; i++)
            {
                Vector3 p0 = ring[i];
                Vector3 p1 = ring[(i + 1) % 10];
                AddTriFlat(verts, tris, uvs, frontCenter, p1, p0);
                AddTriFlat(verts, tris, uvs, backCenter, p0, p1);
            }

            return BuildMesh("StarMesh", verts, tris, uvs);
        }

        public static Mesh CreateFairyArcMesh()
        {
            const int segments = 8;
            const int sides = 5;
            const float radius = 0.016f;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            Vector3[] points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float x = Mathf.Lerp(-0.92f, 0.92f, t);
                float sag = -Mathf.Sin(t * Mathf.PI) * 0.22f;
                float bulgeZ = Mathf.Sin(t * Mathf.PI) * 0.26f;
                points[i] = new Vector3(x, sag, bulgeZ);
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[i + 1];
                Vector3 fwd = (b - a).normalized;
                Vector3 up = Vector3.Cross(fwd, Vector3.right).sqrMagnitude > 0.001f
                    ? Vector3.Cross(fwd, Vector3.right).normalized
                    : Vector3.up;
                Vector3 right = Vector3.Cross(up, fwd).normalized;

                for (int s = 0; s < sides; s++)
                {
                    float ang0 = (float)s / sides * Mathf.PI * 2f;
                    float ang1 = (float)(s + 1) / sides * Mathf.PI * 2f;
                    Vector3 off0 = (right * Mathf.Cos(ang0) + up * Mathf.Sin(ang0)) * radius;
                    Vector3 off1 = (right * Mathf.Cos(ang1) + up * Mathf.Sin(ang1)) * radius;
                    AddQuadFlat(verts, tris, uvs, a + off0, b + off0, b + off1, a + off1);
                }
            }

            return BuildMesh("FairyArcMesh", verts, tris, uvs);
        }

        public static Mesh CreatePineBackdropMesh()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            // Branch whorls instead of smooth cones: each tier's rim zig-zags between drooping
            // branch tips and pulled-in notches, so the silhouette has branch tips to read as a
            // fir rather than a stacked cone.
            AddBranchTier(verts, tris, uvs, 0.95f, 2.95f, 1.58f, 7, 0.30f);
            AddBranchTier(verts, tris, uvs, 2.10f, 4.35f, 1.26f, 7, 0.30f);
            AddBranchTier(verts, tris, uvs, 3.45f, 5.60f, 0.90f, 7, 0.30f);
            AddBranchTier(verts, tris, uvs, 0.30f, 1.20f, 0.46f, 6, 0.45f);

            return BuildMesh("PineBackdropMesh", verts, tris, uvs);
        }

        private static void AddBranchTier(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
            float yBot, float yTop, float radius, int branches, float droop)
        {
            float height = yTop - yBot;
            Vector3 apex = new Vector3(0f, yTop, 0f);
            float tipY = yBot - height * droop;
            float notchY = yBot + height * 0.22f;
            Vector3 capCenter = new Vector3(0f, (tipY + notchY) * 0.5f, 0f);

            for (int i = 0; i < branches; i++)
            {
                float aTip0 = (float)i / branches * Mathf.PI * 2f;
                float aTip1 = (float)(i + 1) / branches * Mathf.PI * 2f;
                float aNotch = ((float)i + 0.5f) / branches * Mathf.PI * 2f;

                float uTip0 = (float)i / branches;
                float uTip1 = (float)(i + 1) / branches;
                float uNotch = ((float)i + 0.5f) / branches;

                float tipR = radius * 1.06f;
                float notchR = radius * 0.55f;
                Vector3 tip0 = new Vector3(Mathf.Cos(aTip0) * tipR, tipY, Mathf.Sin(aTip0) * tipR);
                Vector3 tip1 = new Vector3(Mathf.Cos(aTip1) * tipR, tipY, Mathf.Sin(aTip1) * tipR);
                Vector3 notch = new Vector3(Mathf.Cos(aNotch) * notchR, notchY, Mathf.Sin(aNotch) * notchR);

                AddTriUv(verts, tris, uvs, apex, notch, tip0,
                    new Vector2((uTip0 + uNotch) * 0.5f, 1f), new Vector2(uNotch, 0.18f), new Vector2(uTip0, 0f));
                AddTriUv(verts, tris, uvs, apex, tip1, notch,
                    new Vector2((uNotch + uTip1) * 0.5f, 1f), new Vector2(uTip1, 0f), new Vector2(uNotch, 0.18f));

                // underside, closed so the tier reads solid from below as well
                AddTriUv(verts, tris, uvs, capCenter, tip0, notch,
                    new Vector2(0.02f, 0.02f), new Vector2(uTip0, 0.02f), new Vector2(uNotch, 0.02f));
                AddTriUv(verts, tris, uvs, capCenter, notch, tip1,
                    new Vector2(0.02f, 0.02f), new Vector2(uNotch, 0.02f), new Vector2(uTip1, 0.02f));
            }
        }

        private static void AddTriUv(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
            Vector3 a, Vector3 b, Vector3 c, Vector2 uva, Vector2 uvb, Vector2 uvc)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            uvs.Add(uva);
            uvs.Add(uvb);
            uvs.Add(uvc);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        public static Mesh CreateSnowGroundMesh()
        {
            const int res = 64;
            const float size = 220f;
            float half = size * 0.5f;

            Vector3[] vertices = new Vector3[(res + 1) * (res + 1)];
            Vector2[] uvs = new Vector2[(res + 1) * (res + 1)];
            int[] triangles = new int[res * res * 6];

            for (int z = 0; z <= res; z++)
            {
                for (int x = 0; x <= res; x++)
                {
                    float px = ((float)x / res) * size - half;
                    float pz = ((float)z / res) * size - half;
                    float dist = Mathf.Sqrt(px * px + pz * pz);
                    float hillFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(62f, 110f, dist));
                    float ripple = Mathf.Sin(px * 0.08f) * Mathf.Cos(pz * 0.08f) * 2.2f
                                 + Mathf.Sin((px + pz) * 0.05f) * 1.4f;
                    float py = hillFactor * (3.5f + ripple);

                    int idx = z * (res + 1) + x;
                    vertices[idx] = new Vector3(px, py, pz);
                    uvs[idx] = new Vector2((float)x / res, (float)z / res);
                }
            }

            int ti = 0;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i00 = z * (res + 1) + x;
                    int i10 = i00 + 1;
                    int i01 = i00 + (res + 1);
                    int i11 = i01 + 1;

                    triangles[ti++] = i00;
                    triangles[ti++] = i01;
                    triangles[ti++] = i11;

                    triangles[ti++] = i00;
                    triangles[ti++] = i11;
                    triangles[ti++] = i10;
                }
            }

            Mesh mesh = new Mesh { name = "SnowGroundMesh" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateDeformableSnowMesh(int resolution = 240, float size = 220f)
        {
            float half = size * 0.5f;
            int vertCount = (resolution + 1) * (resolution + 1);
            Vector3[] vertices = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] triangles = new int[resolution * resolution * 6];

            for (int z = 0; z <= resolution; z++)
            {
                float vz = (float)z / resolution;
                float tz = vz * 2f - 1f;
                float warpedZ = Mathf.Sign(tz) * Mathf.Lerp(Mathf.Abs(tz), tz * tz, 0.35f);
                float pz = warpedZ * half;

                for (int x = 0; x <= resolution; x++)
                {
                    float vx = (float)x / resolution;
                    float tx = vx * 2f - 1f;
                    float warpedX = Mathf.Sign(tx) * Mathf.Lerp(Mathf.Abs(tx), tx * tx, 0.35f);
                    float px = warpedX * half;

                    float dist = Mathf.Sqrt(px * px + pz * pz);
                    float hillFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(62f, 110f, dist));
                    float ripple = Mathf.Sin(px * 0.08f) * Mathf.Cos(pz * 0.08f) * 2.2f
                                 + Mathf.Sin((px + pz) * 0.05f) * 1.4f;
                    float py = hillFactor * (3.5f + ripple);

                    int idx = z * (resolution + 1) + x;
                    vertices[idx] = new Vector3(px, py, pz);
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int ti = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int i00 = z * (resolution + 1) + x;
                    int i10 = i00 + 1;
                    int i01 = i00 + (resolution + 1);
                    int i11 = i01 + 1;

                    triangles[ti++] = i00;
                    triangles[ti++] = i01;
                    triangles[ti++] = i11;

                    triangles[ti++] = i00;
                    triangles[ti++] = i11;
                    triangles[ti++] = i10;
                }
            }

            Mesh mesh = new Mesh
            {
                name = "DeformableSnowMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddConeTier(List<Vector3> verts, List<int> tris, List<Vector2> uvs, float yBot, float yTop, float radius, int sides)
        {
            Vector3 apex = new Vector3(0f, yTop, 0f);
            Vector3 botCenter = new Vector3(0f, yBot, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, yBot, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, yBot, Mathf.Sin(a1) * radius);
                AddTriFlat(verts, tris, uvs, apex, p1, p0);
                AddTriFlat(verts, tris, uvs, botCenter, p0, p1);
            }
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

        private static Mesh BuildMesh(string name, List<Vector3> verts, List<int> tris, List<Vector2> uvs)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
