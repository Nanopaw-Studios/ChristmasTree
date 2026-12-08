using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Builds the standalone unwrapped elf mesh from the TextureCraft unwrap. The unwrapped OBJ
    /// keeps the per-vertex UVs the ten texture sets were baked against; the skin data (bone weights
    /// and bind poses) and normals come from the copied rig FBX, so the prefab's armature and bone
    /// order are untouched.
    /// </summary>
    internal static class ElfUnwrap
    {
        public const string ModelAssetPath = "Assets/Models/Elf/Elf_Unwrapped.fbx";
        public const string ObjAssetPath = "Models/Elf_Unwrapped.obj";

        private const float SearchRadius = 0.25f;

        private sealed class ObjFace
        {
            public int MaterialIndex;
            public int[] Corners;
        }

        private sealed class ObjMesh
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<string> Materials = new List<string>();
            public readonly List<ObjFace> Faces = new List<ObjFace>();
        }

        public static bool IsElfModel(string path)
        {
            return path.Replace('\\', '/').Equals(ModelAssetPath, StringComparison.OrdinalIgnoreCase);
        }

        public static Mesh BuildMesh(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null)
                throw new InvalidOperationException($"[ElfUnwrap] {ModelAssetPath} has no skinned mesh.");

            Mesh sourceMesh = renderer.sharedMesh;
            int sourceVertexCount = sourceMesh.vertexCount;
            Vector3[] sourceVertices = sourceMesh.vertices;
            Vector3[] sourceNormals = sourceMesh.normals;
            BoneWeight[] sourceWeights = sourceMesh.boneWeights;
            Matrix4x4[] sourceBindposes = sourceMesh.bindposes;

            ObjMesh obj = ReadObj();
            if (obj.Positions.Count == 0 || obj.Uvs.Count != obj.Positions.Count)
                throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath} has no per-vertex UVs.");

            float scale = CalculateScale(sourceVertices, obj.Positions);
            int[] sourceIndex = MapVertices(obj, sourceVertices, sourceNormals, scale);

            Vector3[] vertices = new Vector3[obj.Positions.Count];
            Vector2[] uvs = new Vector2[obj.Positions.Count];
            Vector3[] normals = new Vector3[obj.Positions.Count];
            BoneWeight[] weights = new BoneWeight[obj.Positions.Count];

            for (int i = 0; i < obj.Positions.Count; i++)
            {
                int s = sourceIndex[i];
                vertices[i] = TransformPosition(obj.Positions[i], scale);
                uvs[i] = obj.Uvs[i];
                normals[i] = sourceNormals[s];
                weights[i] = sourceWeights[s];
            }

            bool reverseWinding = NeedsWindingFlip(obj, scale);
            var submeshes = new List<int>[obj.Materials.Count];
            for (int i = 0; i < submeshes.Length; i++)
                submeshes[i] = new List<int>(obj.Faces.Count * 3 / obj.Materials.Count);

            for (int i = 0; i < obj.Faces.Count; i++)
            {
                ObjFace face = obj.Faces[i];
                int a = face.Corners[0];
                int b = face.Corners[1];
                int c = face.Corners[2];
                if (reverseWinding)
                {
                    int swap = b;
                    b = c;
                    c = swap;
                }

                List<int> list = submeshes[face.MaterialIndex];
                list.Add(a);
                list.Add(b);
                list.Add(c);
            }

            Mesh mesh = new Mesh { name = "Elf_Unwrapped" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights;
            mesh.bindposes = sourceBindposes;
            mesh.subMeshCount = obj.Materials.Count;
            for (int i = 0; i < submeshes.Length; i++)
                mesh.SetTriangles(submeshes[i], i, false);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            Debug.Log($"[ElfUnwrap] {ModelAssetPath}: {sourceVertexCount} source verts -> {vertices.Length} unwrapped verts, "
                + $"{obj.Faces.Count} triangles across {obj.Materials.Count} material slots ({string.Join(", ", obj.Materials)}). "
                + $"Scale {scale:F4}, winding flipped: {reverseWinding}.");

            return mesh;
        }

        private static ObjMesh ReadObj()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ObjAssetPath));
            if (!File.Exists(path))
                throw new FileNotFoundException($"[ElfUnwrap] Missing unwrap source {path}", path);

            var obj = new ObjMesh();
            var materialLookup = new Dictionary<string, int>(StringComparer.Ordinal);
            int currentMaterial = -1;

            string[] lines = File.ReadAllLines(path);
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex].Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0])
                {
                    case "v":
                        obj.Positions.Add(new Vector3(Parse(parts[1]), Parse(parts[2]), Parse(parts[3])));
                        break;
                    case "vn":
                        obj.Normals.Add(new Vector3(Parse(parts[1]), Parse(parts[2]), Parse(parts[3])));
                        break;
                    case "vt":
                        obj.Uvs.Add(new Vector2(Parse(parts[1]), Parse(parts[2])));
                        break;
                    case "usemtl":
                        string material = parts.Length > 1 ? parts[1] : string.Empty;
                        if (!materialLookup.TryGetValue(material, out currentMaterial))
                        {
                            currentMaterial = obj.Materials.Count;
                            materialLookup.Add(material, currentMaterial);
                            obj.Materials.Add(material);
                        }
                        break;
                    case "f":
                        if (currentMaterial < 0)
                            throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath}:{lineIndex + 1} has a face before usemtl.");
                        AddFace(obj, parts, currentMaterial);
                        break;
                }
            }

            return obj;
        }

        private static void AddFace(ObjMesh obj, string[] parts, int material)
        {
            var corners = new List<int>(parts.Length - 1);
            for (int i = 1; i < parts.Length; i++)
            {
                string[] indices = parts[i].Split('/');
                if (indices.Length < 2 || indices[0].Length == 0 || indices[1].Length == 0)
                    throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath} face corner '{parts[i]}' has no UV.");

                int vertex = int.Parse(indices[0], CultureInfo.InvariantCulture) - 1;
                int uv = int.Parse(indices[1], CultureInfo.InvariantCulture) - 1;
                if (vertex < 0 || vertex >= obj.Positions.Count || uv < 0 || uv >= obj.Uvs.Count)
                    throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath} face corner '{parts[i]}' is out of range.");
                if (uv != vertex)
                    throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath} expects one UV per vertex, but '{parts[i]}' uses vt {uv + 1} for v {vertex + 1}.");

                corners.Add(vertex);
            }

            if (corners.Count < 3)
                return;

            // The export is triangulated; fan-triangulate just in case.
            for (int i = 1; i + 1 < corners.Count; i++)
            {
                obj.Faces.Add(new ObjFace
                {
                    MaterialIndex = material,
                    Corners = new[] { corners[0], corners[i], corners[i + 1] }
                });
            }
        }

        private static float Parse(string value)
        {
            return float.Parse(value, CultureInfo.InvariantCulture);
        }

        private static float CalculateScale(Vector3[] sourceVertices, List<Vector3> objPositions)
        {
            GetBounds(sourceVertices, out Vector3 sourceMin, out Vector3 sourceMax);
            GetBounds(objPositions, out Vector3 objMin, out Vector3 objMax);

            Vector3 sourceSize = sourceMax - sourceMin;
            Vector3 objSize = objMax - objMin;
            if (Mathf.Approximately(objSize.x, 0f) || Mathf.Approximately(objSize.y, 0f) || Mathf.Approximately(objSize.z, 0f))
                throw new InvalidOperationException($"[ElfUnwrap] {ObjAssetPath} has a flat bounding box.");

            return (sourceSize.x / objSize.x + sourceSize.y / objSize.y + sourceSize.z / objSize.z) / 3f;
        }

        private static void GetBounds(IReadOnlyList<Vector3> points, out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < points.Count; i++)
            {
                min = Vector3.Min(min, points[i]);
                max = Vector3.Max(max, points[i]);
            }
        }

        // TextureCraft exports the mesh in metres and with the opposite X handedness: the imported
        // FBX's local unit is 1/0.011610462 (the prefab's Elf transform scale), and X is mirrored.
        private static Vector3 TransformPosition(Vector3 p, float scale)
        {
            return new Vector3(-p.x * scale, p.y * scale, p.z * scale);
        }

        private static Vector3 TransformNormal(Vector3 n)
        {
            return new Vector3(-n.x, n.y, n.z);
        }

        private static int[] MapVertices(ObjMesh obj, Vector3[] sourceVertices, Vector3[] sourceNormals, float scale)
        {
            var grid = new Dictionary<Vector3Int, List<int>>(sourceVertices.Length);
            for (int i = 0; i < sourceVertices.Length; i++)
            {
                Vector3Int cell = Cell(sourceVertices[i]);
                if (!grid.TryGetValue(cell, out List<int> list))
                {
                    list = new List<int>(2);
                    grid.Add(cell, list);
                }
                list.Add(i);
            }

            var result = new int[obj.Positions.Count];
            for (int i = 0; i < obj.Positions.Count; i++)
            {
                Vector3 point = TransformPosition(obj.Positions[i], scale);
                Vector3 normal = i < obj.Normals.Count ? TransformNormal(obj.Normals[i]) : Vector3.zero;
                Vector3Int cell = Cell(point);

                int best = -1;
                float bestDistance = SearchRadius * SearchRadius;
                float bestDot = -2f;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!grid.TryGetValue(new Vector3Int(cell.x + x, cell.y + y, cell.z + z), out List<int> candidates))
                        continue;

                    for (int c = 0; c < candidates.Count; c++)
                    {
                        int source = candidates[c];
                        float distance = (sourceVertices[source] - point).sqrMagnitude;
                        if (distance > bestDistance)
                            continue;

                        float dot = normal.sqrMagnitude > 0f ? Vector3.Dot(sourceNormals[source], normal) : 0f;
                        bool closer = distance < bestDistance - 1e-6f;
                        bool sameDistance = Mathf.Abs(distance - bestDistance) <= 1e-6f;
                        if (best < 0 || closer || (sameDistance && dot > bestDot))
                        {
                            best = source;
                            bestDistance = distance;
                            bestDot = dot;
                        }
                    }
                }

                if (best < 0)
                    throw new InvalidOperationException($"[ElfUnwrap] No source vertex near unwrap vertex {i} at {point}. "
                        + "The OBJ and the rigged FBX no longer describe the same geometry.");
                result[i] = best;
            }

            return result;
        }

        private static bool NeedsWindingFlip(ObjMesh obj, float scale)
        {
            int positive = 0;
            int negative = 0;
            for (int i = 0; i < obj.Faces.Count; i++)
            {
                ObjFace face = obj.Faces[i];
                Vector3 a = TransformPosition(obj.Positions[face.Corners[0]], scale);
                Vector3 b = TransformPosition(obj.Positions[face.Corners[1]], scale);
                Vector3 c = TransformPosition(obj.Positions[face.Corners[2]], scale);
                Vector3 geometric = Vector3.Cross(b - a, c - a);
                Vector3 normal = GetSourceNormal(obj, face);
                if (Vector3.Dot(geometric, normal) >= 0f)
                    positive++;
                else
                    negative++;
            }

            return negative > positive;
        }

        private static Vector3 GetSourceNormal(ObjMesh obj, ObjFace face)
        {
            // The OBJ normals match the imported normals to well under a degree; their sum gives
            // a stable outward direction for the winding test.
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < 3; i++)
                sum += obj.Normals[face.Corners[i]];
            return TransformNormal(sum);
        }

        private static Vector3Int Cell(Vector3 point)
        {
            return new Vector3Int(
                Mathf.FloorToInt(point.x),
                Mathf.FloorToInt(point.y),
                Mathf.FloorToInt(point.z));
        }
    }
}
