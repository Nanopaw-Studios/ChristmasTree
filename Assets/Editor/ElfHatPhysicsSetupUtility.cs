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
        private const int HatSubmeshIndex = 6;
        private const int PomSubmeshIndex = 7;

        private static readonly string[] HatBoneNames =
        {
            "ElfHat_Base",
            "ElfHat_Mid",
            "ElfHat_Tip"
        };

        private static readonly Vector3 BrimAnchorHeadLocal = new Vector3(-0.0505f, 0.4716f, -0.0292f);

        private static readonly Vector3[] HatBoneHeadLocalPositions =
        {
            new Vector3(-0.0505f, 0.4850f, -0.0292f),
            new Vector3(-0.1400f, 0.7200f, -0.0650f),
            new Vector3(-0.3531f, 0.7113f, -0.1171f)
        };

        private static readonly Vector3[] ColliderCenters =
        {
            new Vector3(-0.0200f, 0.1200f, -0.0150f),
            new Vector3(-0.0700f, 0.0200f, -0.0200f),
            new Vector3(-0.0601f, -0.0525f, 0.0058f)
        };

        private static readonly float[] ColliderRadii = { 0.120f, 0.095f, 0.105f };
        private static readonly float[] SegmentMasses = { 0.050f, 0.045f, 0.060f };
        private static readonly float[] SegmentLimits = { 45f, 60f, 75f };
        private static readonly float[] SegmentSprings = { 0.35f, 0.18f, 0.09f };
        private static readonly float[] SegmentDampers = { 0.025f, 0.015f, 0.008f };
        private static readonly float[] SegmentLimpMults = { 0.20f, 0.15f, 0.10f };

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

                Transform[] cloneHatBones = EnsureHatBoneChain(cloneHead, false, null);
                Transform[] ragdollHatBones = EnsureHatBoneChain(ragdollHead, true, ragdollHead.GetComponent<Rigidbody>());

                UpdateSkinnedMeshBones(cloneSmr, cloneHatBones);
                UpdateSkinnedMeshBones(ragdollSmr, ragdollHatBones);

                WireHatPhysicsComponent(root, ragdollRig, ragdollHead.GetComponent<Rigidbody>(), ragdollHatBones);
                ReskinHatMesh(mesh, ragdollSmr, ragdollHatBones);

                EditorUtility.SetDirty(mesh);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ElfHatPhysics] Configured 3-segment physics bone chain and reskinned hat on NetworkElfPlayer.prefab.");
        }

        private static Transform[] EnsureHatBoneChain(Transform headBone, bool withPhysics, Rigidbody headBody)
        {
            var bones = new Transform[HatBoneNames.Length];
            Transform parent = headBone;
            Vector3 parentHeadLocal = Vector3.zero;
            Rigidbody parentBody = headBody;

            for (int i = 0; i < HatBoneNames.Length; i++)
            {
                Transform bone = parent.Find(HatBoneNames[i]);
                if (bone == null)
                {
                    var go = new GameObject(HatBoneNames[i]);
                    bone = go.transform;
                    bone.SetParent(parent, false);
                }

                bone.gameObject.layer = headBone.gameObject.layer;
                bone.localPosition = HatBoneHeadLocalPositions[i] - parentHeadLocal;
                bone.localRotation = Quaternion.identity;
                bone.localScale = Vector3.one;

                if (withPhysics)
                {
                    Rigidbody rb = bone.GetComponent<Rigidbody>();
                    if (rb == null)
                        rb = bone.gameObject.AddComponent<Rigidbody>();
                    rb.mass = SegmentMasses[i];
                    rb.useGravity = true;
                    rb.isKinematic = false;
                    rb.linearDamping = 0.15f;
                    rb.angularDamping = 0.15f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                    SphereCollider col = bone.GetComponent<SphereCollider>();
                    if (col == null)
                        col = bone.gameObject.AddComponent<SphereCollider>();
                    col.center = ColliderCenters[i];
                    col.radius = ColliderRadii[i];
                    col.isTrigger = false;

                    ConfigurableJoint joint = bone.GetComponent<ConfigurableJoint>();
                    if (joint == null)
                        joint = bone.gameObject.AddComponent<ConfigurableJoint>();
                    joint.connectedBody = parentBody;
                    joint.autoConfigureConnectedAnchor = true;
                    joint.anchor = Vector3.zero;
                    joint.xMotion = ConfigurableJointMotion.Locked;
                    joint.yMotion = ConfigurableJointMotion.Locked;
                    joint.zMotion = ConfigurableJointMotion.Locked;
                    joint.angularXMotion = ConfigurableJointMotion.Limited;
                    joint.angularYMotion = ConfigurableJointMotion.Limited;
                    joint.angularZMotion = ConfigurableJointMotion.Limited;

                    float lim = SegmentLimits[i];
                    joint.lowAngularXLimit = new SoftJointLimit { limit = -lim, bounciness = 0.12f, contactDistance = 1f };
                    joint.highAngularXLimit = new SoftJointLimit { limit = lim, bounciness = 0.12f, contactDistance = 1f };
                    joint.angularYLimit = new SoftJointLimit { limit = lim, bounciness = 0.12f, contactDistance = 1f };
                    joint.angularZLimit = new SoftJointLimit { limit = lim, bounciness = 0.12f, contactDistance = 1f };
                    joint.angularXLimitSpring = new SoftJointLimitSpring { spring = 1.5f, damper = 0.2f };
                    joint.angularYZLimitSpring = new SoftJointLimitSpring { spring = 1.5f, damper = 0.2f };
                    joint.rotationDriveMode = RotationDriveMode.Slerp;
                    joint.targetRotation = Quaternion.identity;
                    joint.slerpDrive = new JointDrive
                    {
                        positionSpring = SegmentSprings[i],
                        positionDamper = SegmentDampers[i],
                        maximumForce = 12f
                    };
                    joint.connectedMassScale = i == 0 ? 0.02f : 1f;
                    joint.massScale = 1f;
                    joint.projectionMode = JointProjectionMode.PositionAndRotation;
                    joint.projectionDistance = 0.02f;
                    joint.projectionAngle = 180f;
                    joint.enableCollision = false;

                    parentBody = rb;
                }

                bones[i] = bone;
                parent = bone;
                parentHeadLocal = HatBoneHeadLocalPositions[i];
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
            Rigidbody headBody,
            Transform[] ragdollHatBones)
        {
            ActiveRagdollController ragdoll = prefabRoot.GetComponent<ActiveRagdollController>();
            ElfHatPhysics hatPhysics = ragdollRig.GetComponent<ElfHatPhysics>();
            if (hatPhysics == null)
                hatPhysics = ragdollRig.gameObject.AddComponent<ElfHatPhysics>();

            var segments = new ElfHatPhysics.HatSegment[ragdollHatBones.Length];
            for (int i = 0; i < ragdollHatBones.Length; i++)
            {
                Transform bone = ragdollHatBones[i];
                segments[i] = new ElfHatPhysics.HatSegment
                {
                    body = bone.GetComponent<Rigidbody>(),
                    joint = bone.GetComponent<ConfigurableJoint>(),
                    collider = bone.GetComponent<Collider>(),
                    mass = SegmentMasses[i],
                    angularLimit = SegmentLimits[i],
                    spring = SegmentSprings[i],
                    damper = SegmentDampers[i],
                    limpSpringMultiplier = SegmentLimpMults[i]
                };
            }

            hatPhysics.Configure(ragdoll, headBody, segments);
        }

        private static void ReskinHatMesh(Mesh mesh, SkinnedMeshRenderer ragdollSmr, Transform[] ragdollHatBones)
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

            Vector3[] spine =
            {
                BrimAnchorHeadLocal,
                HatBoneHeadLocalPositions[0],
                HatBoneHeadLocalPositions[1],
                HatBoneHeadLocalPositions[2]
            };

            int[] boneIds =
            {
                HeadBoneIndex,
                BaseBoneCount,
                BaseBoneCount + 1,
                BaseBoneCount + 2
            };

            var hatVerts = new HashSet<int>(mesh.GetTriangles(HatSubmeshIndex));
            foreach (int vIdx in hatVerts)
            {
                Vector3 p = headBindpose.MultiplyPoint3x4(vertices[vIdx]);
                if (p.y <= 0.480f)
                {
                    weights[vIdx] = new BoneWeight { boneIndex0 = HeadBoneIndex, weight0 = 1f };
                    continue;
                }

                float u = ProjectOntoSpine(p, spine);
                int segIndex = Mathf.Clamp(Mathf.FloorToInt(u), 0, spine.Length - 2);
                float t = Mathf.Clamp01(u - segIndex);
                float smoothT = t * t * (3f - 2f * t);

                float wA = 1f - smoothT;
                float wB = smoothT;

                if (wB <= 0.001f)
                {
                    weights[vIdx] = new BoneWeight { boneIndex0 = boneIds[segIndex], weight0 = 1f };
                }
                else if (wA <= 0.001f)
                {
                    weights[vIdx] = new BoneWeight { boneIndex0 = boneIds[segIndex + 1], weight0 = 1f };
                }
                else
                {
                    weights[vIdx] = new BoneWeight
                    {
                        boneIndex0 = boneIds[segIndex],
                        weight0 = wA,
                        boneIndex1 = boneIds[segIndex + 1],
                        weight1 = wB
                    };
                }
            }

            var pomVerts = new HashSet<int>(mesh.GetTriangles(PomSubmeshIndex));
            int tipBoneIndex = BaseBoneCount + 2;
            foreach (int vIdx in pomVerts)
            {
                weights[vIdx] = new BoneWeight { boneIndex0 = tipBoneIndex, weight0 = 1f };
            }

            mesh.bindposes = bindposes;
            mesh.boneWeights = weights;
            mesh.RecalculateBounds();
        }

        private static float ProjectOntoSpine(Vector3 point, Vector3[] spine)
        {
            float bestDistSq = float.MaxValue;
            float bestParam = 0f;

            for (int i = 0; i < spine.Length - 1; i++)
            {
                Vector3 a = spine[i];
                Vector3 b = spine[i + 1];
                Vector3 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / lenSq) : 0f;
                Vector3 proj = a + ab * t;
                float distSq = (point - proj).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestParam = i + t;
                }
            }

            return bestParam;
        }
    }
}
