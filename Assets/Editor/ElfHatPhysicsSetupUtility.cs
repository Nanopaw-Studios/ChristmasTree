using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChristmasTree.Editor
{
    public static class ElfHatPhysicsSetupUtility
    {
        private const string PrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";
        private const string MeshAssetPath = "Assets/Meshes/Elf_Unwrapped.asset";
        private const int BaseBoneCount = 28;
        private const int HeadBoneIndex = 13;
        private const int AccentSubmeshIndex = 2;
        private const int HatSubmeshIndex = 6;
        private const int PomSubmeshIndex = 7;
        private const int HarmonicIterations = 600;

        private static readonly string[] HatBoneNames =
        {
            "ElfHat_Base",
            "ElfHat_Mid",
            "ElfHat_Tail",
            "ElfHat_Tip"
        };

        private static readonly Vector3[] NodeHeadLocalPositions =
        {
            new Vector3(-0.0250f, 0.4720f, -0.0080f),
            new Vector3(-0.0550f, 0.6550f, -0.0200f),
            new Vector3(-0.1550f, 0.7750f, -0.0820f),
            new Vector3(-0.3531f, 0.7134f, -0.1120f),
            new Vector3(-0.4280f, 0.6440f, -0.1110f)
        };

        private static readonly float[] SegmentFrequencies = { 5.2f, 3.8f, 2.8f, 2.4f };
        private static readonly float[] SegmentDampingRatios = { 0.36f, 0.30f, 0.25f, 0.22f };
        private static readonly float[] SegmentAirDrags = { 0.65f, 1.15f, 1.65f, 1.85f };
        private static readonly float[] SegmentMaxBendAngles = { 16f, 30f, 48f, 38f };
        private static readonly float[] SegmentMasses = { 1.00f, 0.85f, 0.75f, 1.35f };
        private static readonly float[] SegmentCollisionRadii = { 0.095f, 0.085f, 0.075f, 0.105f };

        [MenuItem("Tools/Christmas Tree/Setup Elf Hat Physics")]
        public static void SetupElfHatPhysics()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath.Replace('\\', '/').Equals(PrefabPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"[ElfHatPhysics] Close the prefab stage for {PrefabPath} first.");

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (mesh == null)
                throw new InvalidOperationException($"[ElfHatPhysics] Missing mesh asset {MeshAssetPath}.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
                throw new InvalidOperationException($"[ElfHatPhysics] Failed to load {PrefabPath}.");

            try
            {
                Transform cloneRig = root.transform.Find("AnimationCloneRig");
                Transform ragdollRig = root.transform.Find("ActiveRagdollRig");
                if (cloneRig == null || ragdollRig == null)
                    throw new InvalidOperationException("[ElfHatPhysics] Missing AnimationCloneRig or ActiveRagdollRig.");

                SkinnedMeshRenderer cloneSmr = cloneRig.Find("Elf")?.GetComponent<SkinnedMeshRenderer>();
                SkinnedMeshRenderer ragdollSmr = ragdollRig.Find("Elf")?.GetComponent<SkinnedMeshRenderer>();
                if (cloneSmr == null || ragdollSmr == null)
                    throw new InvalidOperationException("[ElfHatPhysics] Missing Elf SkinnedMeshRenderer.");

                Transform cloneHead = cloneSmr.bones[HeadBoneIndex];
                Transform ragdollHead = ragdollSmr.bones[HeadBoneIndex];
                if (cloneHead == null || ragdollHead == null)
                    throw new InvalidOperationException("[ElfHatPhysics] Missing mixamorig:Head bone.");

                Transform[] cloneHatBones = RebuildHatBoneChain(cloneHead);
                Transform[] ragdollHatBones = RebuildHatBoneChain(ragdollHead);

                UpdateSkinnedMeshBones(cloneSmr, cloneHatBones);
                UpdateSkinnedMeshBones(ragdollSmr, ragdollHatBones);

                WireHatPhysicsComponent(root, ragdollRig, ragdollHead, ragdollHatBones);
                ReskinHatMeshHarmonic(mesh, ragdollSmr, ragdollHatBones);

                EditorUtility.SetDirty(mesh);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ElfHatPhysics] Configured 4-bone harmonic-skinned XPBD hat physics on NetworkElfPlayer.prefab.");
        }

        private static Transform[] RebuildHatBoneChain(Transform headBone)
        {
            var oldRoot = headBone.Find("ElfHat_Base");
            if (oldRoot != null)
                UnityEngine.Object.DestroyImmediate(oldRoot.gameObject);

            var bones = new Transform[HatBoneNames.Length];
            Transform parent = headBone;
            Vector3 parentHeadLocal = Vector3.zero;

            for (int i = 0; i < HatBoneNames.Length; i++)
            {
                var go = new GameObject(HatBoneNames[i]);
                go.layer = headBone.gameObject.layer;
                Transform bone = go.transform;
                bone.SetParent(parent, false);
                bone.localPosition = NodeHeadLocalPositions[i] - parentHeadLocal;
                bone.localRotation = Quaternion.identity;
                bone.localScale = Vector3.one;

                bones[i] = bone;
                parent = bone;
                parentHeadLocal = NodeHeadLocalPositions[i];
            }

            return bones;
        }

        private static void UpdateSkinnedMeshBones(SkinnedMeshRenderer smr, Transform[] hatBones)
        {
            Transform[] current = smr.bones;
            if (current == null || current.Length < BaseBoneCount)
                throw new InvalidOperationException($"[ElfHatPhysics] Expected at least {BaseBoneCount} bones on {smr.name}.");

            var updated = new Transform[BaseBoneCount + hatBones.Length];
            for (int i = 0; i < BaseBoneCount; i++)
                updated[i] = current[i];
            for (int i = 0; i < hatBones.Length; i++)
                updated[BaseBoneCount + i] = hatBones[i];

            smr.bones = updated;
        }

        private static void WireHatPhysicsComponent(
            GameObject prefabRoot,
            Transform ragdollRig,
            Transform ragdollHead,
            Transform[] ragdollHatBones)
        {
            ActiveRagdollController ragdoll = prefabRoot.GetComponent<ActiveRagdollController>();
            ElfHatPhysics hatPhysics = ragdollRig.GetComponent<ElfHatPhysics>();
            if (hatPhysics == null)
                hatPhysics = ragdollRig.gameObject.AddComponent<ElfHatPhysics>();

            var configs = new ElfHatPhysics.HatBoneConfig[ragdollHatBones.Length];
            for (int i = 0; i < ragdollHatBones.Length; i++)
            {
                configs[i] = new ElfHatPhysics.HatBoneConfig
                {
                    bone = ragdollHatBones[i],
                    restLocalEnd = NodeHeadLocalPositions[i + 1],
                    frequency = SegmentFrequencies[i],
                    dampingRatio = SegmentDampingRatios[i],
                    airDrag = SegmentAirDrags[i],
                    maxBendAngle = SegmentMaxBendAngles[i],
                    mass = SegmentMasses[i],
                    collisionRadius = SegmentCollisionRadii[i]
                };
            }

            hatPhysics.Configure(ragdoll, ragdollHead, NodeHeadLocalPositions[0], configs);
        }

        private static void ReskinHatMeshHarmonic(Mesh mesh, SkinnedMeshRenderer ragdollSmr, Transform[] ragdollHatBones)
        {
            Matrix4x4[] existingBindposes = mesh.bindposes;
            if (existingBindposes == null || existingBindposes.Length < BaseBoneCount)
                throw new InvalidOperationException($"[ElfHatPhysics] Mesh bindpose count is {existingBindposes?.Length ?? 0}, expected at least {BaseBoneCount}.");

            var bindposes = new Matrix4x4[BaseBoneCount + ragdollHatBones.Length];
            for (int i = 0; i < BaseBoneCount; i++)
                bindposes[i] = existingBindposes[i];

            Matrix4x4 headBindpose = bindposes[HeadBoneIndex];
            Transform ragdollHead = ragdollSmr.bones[HeadBoneIndex];
            Matrix4x4 headLocalToWorld = ragdollHead.localToWorldMatrix;
            for (int i = 0; i < ragdollHatBones.Length; i++)
                bindposes[BaseBoneCount + i] = ragdollHatBones[i].worldToLocalMatrix * headLocalToWorld * headBindpose;

            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;

            int[] hatTris = mesh.GetTriangles(HatSubmeshIndex);
            int[] accentTris = mesh.GetTriangles(AccentSubmeshIndex);
            int[] pomTris = mesh.GetTriangles(PomSubmeshIndex);

            var uniquePos = new List<Vector3>();
            var uniqueVertLists = new List<List<int>>();
            var vertToUnique = new Dictionary<int, int>();

            for (int i = 0; i < hatTris.Length; i++)
            {
                int vi = hatTris[i];
                if (vertToUnique.ContainsKey(vi))
                    continue;

                Vector3 p = headBindpose.MultiplyPoint3x4(vertices[vi]);
                int found = -1;
                for (int u = 0; u < uniquePos.Count; u++)
                {
                    if ((uniquePos[u] - p).sqrMagnitude < 1e-6f)
                    {
                        found = u;
                        break;
                    }
                }

                if (found < 0)
                {
                    found = uniquePos.Count;
                    uniquePos.Add(p);
                    uniqueVertLists.Add(new List<int> { vi });
                }
                else
                {
                    uniqueVertLists[found].Add(vi);
                }

                vertToUnique[vi] = found;
            }

            int uCount = uniquePos.Count;
            var adj = new HashSet<int>[uCount];
            for (int u = 0; u < uCount; u++)
                adj[u] = new HashSet<int>();

            for (int t = 0; t < hatTris.Length; t += 3)
            {
                int a = vertToUnique[hatTris[t]];
                int b = vertToUnique[hatTris[t + 1]];
                int c = vertToUnique[hatTris[t + 2]];
                adj[a].Add(b);
                adj[a].Add(c);
                adj[b].Add(a);
                adj[b].Add(c);
                adj[c].Add(a);
                adj[c].Add(b);
            }

            var accentPts = CollectUniqueHeadLocalPoints(accentTris, vertices, headBindpose);
            var pomPts = CollectUniqueHeadLocalPoints(pomTris, vertices, headBindpose);

            var isBrim = new bool[uCount];
            var isTip = new bool[uCount];
            var harmonic = new float[uCount];

            for (int u = 0; u < uCount; u++)
            {
                Vector3 p = uniquePos[u];
                if (IsNearAny(p, accentPts, 0.0004f) || p.y <= 0.480f)
                {
                    isBrim[u] = true;
                    harmonic[u] = 0f;
                }
                else if (IsNearAny(p, pomPts, 0.0025f))
                {
                    isTip[u] = true;
                    harmonic[u] = 1f;
                }
                else
                {
                    harmonic[u] = 0.5f;
                }
            }

            for (int iter = 0; iter < HarmonicIterations; iter++)
            {
                for (int u = 0; u < uCount; u++)
                {
                    if (isBrim[u] || isTip[u])
                        continue;

                    float wSum = 0f;
                    float valSum = 0f;
                    foreach (int nb in adj[u])
                    {
                        float d = Mathf.Max(1e-4f, Vector3.Distance(uniquePos[u], uniquePos[nb]));
                        float w = 1f / d;
                        wSum += w;
                        valSum += w * harmonic[nb];
                    }

                    if (wSum > 0f)
                        harmonic[u] = valSum / wSum;
                }
            }

            float[] knots = { 0.00f, 0.28f, 0.56f, 0.86f, 1.00f };
            int[] boneIds =
            {
                HeadBoneIndex,
                BaseBoneCount,
                BaseBoneCount + 1,
                BaseBoneCount + 2,
                BaseBoneCount + 3
            };

            for (int u = 0; u < uCount; u++)
            {
                BoneWeight bw = EvaluateSplineWeight(harmonic[u], knots, boneIds);
                List<int> splitVerts = uniqueVertLists[u];
                for (int k = 0; k < splitVerts.Count; k++)
                    weights[splitVerts[k]] = bw;
            }

            int tipBoneIndex = BaseBoneCount + 3;
            var pomVerts = new HashSet<int>(pomTris);
            foreach (int vIdx in pomVerts)
                weights[vIdx] = new BoneWeight { boneIndex0 = tipBoneIndex, weight0 = 1f };

            mesh.bindposes = bindposes;
            mesh.boneWeights = weights;
            mesh.RecalculateBounds();
        }

        private static BoneWeight EvaluateSplineWeight(float s, float[] knots, int[] boneIds)
        {
            s = Mathf.Clamp01(s);
            if (s <= knots[0] + 1e-4f)
                return new BoneWeight { boneIndex0 = boneIds[0], weight0 = 1f };
            if (s >= knots[knots.Length - 1] - 1e-4f)
                return new BoneWeight { boneIndex0 = boneIds[boneIds.Length - 1], weight0 = 1f };

            int seg = 0;
            for (int i = 0; i < knots.Length - 1; i++)
            {
                if (s >= knots[i] && s <= knots[i + 1])
                {
                    seg = i;
                    break;
                }
            }

            float span = Mathf.Max(1e-5f, knots[seg + 1] - knots[seg]);
            float t = Mathf.Clamp01((s - knots[seg]) / span);
            float smooth = t * t * (3f - 2f * t);
            float wA = 1f - smooth;
            float wB = smooth;

            if (wB <= 0.001f)
                return new BoneWeight { boneIndex0 = boneIds[seg], weight0 = 1f };
            if (wA <= 0.001f)
                return new BoneWeight { boneIndex0 = boneIds[seg + 1], weight0 = 1f };

            return new BoneWeight
            {
                boneIndex0 = boneIds[seg],
                weight0 = wA,
                boneIndex1 = boneIds[seg + 1],
                weight1 = wB
            };
        }

        private static List<Vector3> CollectUniqueHeadLocalPoints(int[] tris, Vector3[] vertices, Matrix4x4 headBindpose)
        {
            var seen = new HashSet<int>(tris);
            var pts = new List<Vector3>(seen.Count);
            foreach (int vi in seen)
                pts.Add(headBindpose.MultiplyPoint3x4(vertices[vi]));
            return pts;
        }

        private static bool IsNearAny(Vector3 point, List<Vector3> candidates, float maxDistSq)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                if ((candidates[i] - point).sqrMagnitude <= maxDistSq)
                    return true;
            }
            return false;
        }
    }
}
