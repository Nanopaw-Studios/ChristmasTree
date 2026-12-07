using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    public class TreePlacementZoneController : MonoBehaviour
    {
        [Serializable]
        public enum PlacementSurfaceTarget
        {
            None = 0,
            Trunk = 1,
            AttachedBranches = 2,
            TrunkAndAttachedBranches = 3
        }

        [Serializable]
        public struct PlacementZoneRule
        {
            public SocketType socketType;
            public PlacementSurfaceTarget surfaceTarget;
            public float trunkMinLocalY;
            public float trunkMaxLocalY;
            public float bandFeather;
            public Color highlightColor;
            public float highlightIntensity;
            public float aimGlowRadius;
            public float surfaceOffset;
            public bool alignUpright;
        }

        public static TreePlacementZoneController Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private Transform trunkPivot;
        [SerializeField] private MeshRenderer trunkRenderer;
        [SerializeField] private Collider trunkCollider;

        [Header("Placement Rules")]
        [SerializeField] private List<PlacementZoneRule> zoneRules = new List<PlacementZoneRule>
        {
            new PlacementZoneRule
            {
                socketType = SocketType.BranchLarge,
                surfaceTarget = PlacementSurfaceTarget.Trunk,
                trunkMinLocalY = 3.5f,
                trunkMaxLocalY = 26.0f,
                bandFeather = 2.2f,
                highlightColor = new Color(0.36f, 0.90f, 0.63f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 2.2f,
                surfaceOffset = 0f,
                alignUpright = false
            },
            new PlacementZoneRule
            {
                socketType = SocketType.BranchMedium,
                surfaceTarget = PlacementSurfaceTarget.Trunk,
                trunkMinLocalY = 18.0f,
                trunkMaxLocalY = 42.0f,
                bandFeather = 2.2f,
                highlightColor = new Color(0.36f, 0.90f, 0.63f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 2.0f,
                surfaceOffset = 0f,
                alignUpright = false
            },
            new PlacementZoneRule
            {
                socketType = SocketType.BranchSmall,
                surfaceTarget = PlacementSurfaceTarget.Trunk,
                trunkMinLocalY = 36.0f,
                trunkMaxLocalY = 52.5f,
                bandFeather = 2.0f,
                highlightColor = new Color(0.36f, 0.90f, 0.63f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 1.8f,
                surfaceOffset = 0f,
                alignUpright = false
            },
            new PlacementZoneRule
            {
                socketType = SocketType.Bauble,
                surfaceTarget = PlacementSurfaceTarget.AttachedBranches,
                trunkMinLocalY = 0f,
                trunkMaxLocalY = 100f,
                bandFeather = 0f,
                highlightColor = new Color(1.0f, 0.85f, 0.42f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 1.4f,
                surfaceOffset = 0.08f,
                alignUpright = true
            },
            new PlacementZoneRule
            {
                socketType = SocketType.FairyLights,
                surfaceTarget = PlacementSurfaceTarget.TrunkAndAttachedBranches,
                trunkMinLocalY = 3.5f,
                trunkMaxLocalY = 52.5f,
                bandFeather = 2.0f,
                highlightColor = new Color(1.0f, 0.90f, 0.54f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 1.8f,
                surfaceOffset = 0.10f,
                alignUpright = false
            },
            new PlacementZoneRule
            {
                socketType = SocketType.StarTopper,
                surfaceTarget = PlacementSurfaceTarget.Trunk,
                trunkMinLocalY = 48.0f,
                trunkMaxLocalY = 56.5f,
                bandFeather = 1.6f,
                highlightColor = new Color(1.0f, 0.88f, 0.40f, 1f),
                highlightIntensity = 1.0f,
                aimGlowRadius = 2.2f,
                surfaceOffset = 0.12f,
                alignUpright = true
            }
        };

        private static readonly int HighlightStrengthId = Shader.PropertyToID("_ZoneHighlightStrength");
        private static readonly int HighlightColorId = Shader.PropertyToID("_ZoneHighlightColor");
        private static readonly int BandMinMaxId = Shader.PropertyToID("_ZoneBandMinMax");
        private static readonly int AimPointId = Shader.PropertyToID("_ZoneAimPoint");

        private MaterialPropertyBlock _mpb;
        private readonly List<MeshRenderer> _activeHighlightedRenderers = new List<MeshRenderer>(64);
        private readonly List<MeshRenderer> _nextHighlightedRenderers = new List<MeshRenderer>(64);
        private readonly List<MeshRenderer> _scratchRenderers = new List<MeshRenderer>(8);
        private readonly List<MeshFilter> _scratchMeshFilters = new List<MeshFilter>(16);

        private sealed class CachedMeshData
        {
            public Vector3[] Vertices;
            public int[] Triangles;
            public Bounds LocalBounds;
        }

        private static readonly Dictionary<Mesh, CachedMeshData> MeshCache = new Dictionary<Mesh, CachedMeshData>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _mpb = new MaterialPropertyBlock();
            ResolveReferences();
        }

        private void OnDestroy()
        {
            ClearHighlight();
            if (Instance == this)
                Instance = null;
        }

        private void ResolveReferences()
        {
            if (treeState == null)
                treeState = GetComponent<TreeStateTracker>();
            if (treeState == null)
                treeState = FindAnyObjectByType<TreeStateTracker>();

            if (trunkPivot == null)
                trunkPivot = transform.Find("TrunkPivot");

            if (trunkPivot != null)
            {
                Transform meshObj = trunkPivot.Find("TrunkMeshObj");
                if (meshObj != null)
                {
                    if (trunkRenderer == null)
                        trunkRenderer = meshObj.GetComponent<MeshRenderer>();
                    if (trunkCollider == null)
                        trunkCollider = meshObj.GetComponent<Collider>();
                }
            }
        }

        public bool TryGetRule(GrabbableItem item, out PlacementZoneRule rule)
        {
            if (item == null || item.SocketType == SocketType.None)
            {
                rule = default;
                return false;
            }

            for (int i = 0; i < zoneRules.Count; i++)
            {
                if (zoneRules[i].socketType == item.SocketType)
                {
                    rule = zoneRules[i];
                    return true;
                }
            }

            rule = default;
            return false;
        }

        public bool IsTreeSurfaceCollider(Collider col)
        {
            if (col == null)
                return false;

            if (col.GetComponentInParent<AttachSocket>() != null)
                return false;

            if (col == trunkCollider)
                return true;

            if (trunkPivot != null && col.transform.IsChildOf(trunkPivot))
            {
                GrabbableItem item = col.GetComponentInParent<GrabbableItem>();
                if (item == null)
                    return !col.isTrigger;
            }

            GrabbableItem branch = col.GetComponentInParent<GrabbableItem>();
            return branch != null && branch.Category == ItemCategory.Branch && branch.State == GrabbableItem.ItemState.Attached;
        }

        public bool ValidateSurfaceHit(
            GrabbableItem item,
            RaycastHit hit,
            out Transform attachParent,
            out Vector3 attachPos,
            out Quaternion attachRot)
        {
            return EvaluateSurfaceHit(item, hit, out attachParent, out attachPos, out attachRot, out bool inZone) && inZone;
        }

        public bool EvaluateSurfaceHit(
            GrabbableItem item,
            RaycastHit hit,
            out Transform attachParent,
            out Vector3 attachPos,
            out Quaternion attachRot,
            out bool isInHighlightedZone)
        {
            attachParent = null;
            attachPos = Vector3.zero;
            attachRot = Quaternion.identity;
            isInHighlightedZone = false;

            if (item == null || hit.collider == null || treeState == null || !treeState.IsTrunkUpright)
                return false;

            if (!TryGetRule(item, out PlacementZoneRule rule) || rule.surfaceTarget == PlacementSurfaceTarget.None)
                return false;

            if (hit.collider.GetComponentInParent<AttachSocket>() != null)
                return false;

            GrabbableItem hitBranch = hit.collider.GetComponentInParent<GrabbableItem>();
            bool isAttachedBranchHit = hitBranch != null
                && hitBranch != item
                && hitBranch.Category == ItemCategory.Branch
                && hitBranch.State == GrabbableItem.ItemState.Attached;

            bool isTrunkHit = !isAttachedBranchHit
                && (hit.collider == trunkCollider || (trunkPivot != null && hit.collider.transform.IsChildOf(trunkPivot) && !hit.collider.isTrigger));

            if (isTrunkHit)
            {
                attachParent = trunkCollider != null ? trunkCollider.transform : trunkPivot;
                float localY = GetTrunkLocalHeight(hit.point);
                bool validTarget = rule.surfaceTarget == PlacementSurfaceTarget.Trunk || rule.surfaceTarget == PlacementSurfaceTarget.TrunkAndAttachedBranches;
                isInHighlightedZone = validTarget && localY >= rule.trunkMinLocalY && localY <= rule.trunkMaxLocalY;
            }
            else if (isAttachedBranchHit)
            {
                attachParent = hitBranch.transform;
                isInHighlightedZone = rule.surfaceTarget == PlacementSurfaceTarget.AttachedBranches
                    || rule.surfaceTarget == PlacementSurfaceTarget.TrunkAndAttachedBranches;
            }
            else
            {
                return false;
            }

            Vector3 normal = hit.normal.sqrMagnitude > 0.001f ? hit.normal.normalized : Vector3.up;
            attachPos = hit.point + normal * rule.surfaceOffset;

            if (item.Category == ItemCategory.Branch)
            {
                attachRot = Quaternion.LookRotation(normal, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
            }
            else if (rule.alignUpright)
            {
                Vector3 horiz = new Vector3(normal.x, 0f, normal.z);
                if (horiz.sqrMagnitude < 0.001f)
                    horiz = Vector3.forward;
                attachRot = Quaternion.LookRotation(horiz.normalized, Vector3.up);
            }
            else
            {
                attachRot = Quaternion.LookRotation(normal, Vector3.up);
            }

            return true;
        }

        public bool IsItemInHighlightedZone(GrabbableItem item)
        {
            if (item == null || item.State != GrabbableItem.ItemState.Attached)
                return true;

            if (!TryGetRule(item, out PlacementZoneRule rule) || rule.surfaceTarget == PlacementSurfaceTarget.None)
                return true;

            Transform parentTf = item.transform.parent;
            GrabbableItem parentBranch = parentTf != null ? parentTf.GetComponentInParent<GrabbableItem>() : null;
            bool onAttachedBranch = parentBranch != null && parentBranch != item && parentBranch.Category == ItemCategory.Branch;

            if (onAttachedBranch)
            {
                return rule.surfaceTarget == PlacementSurfaceTarget.AttachedBranches
                    || rule.surfaceTarget == PlacementSurfaceTarget.TrunkAndAttachedBranches;
            }

            if (rule.surfaceTarget != PlacementSurfaceTarget.Trunk && rule.surfaceTarget != PlacementSurfaceTarget.TrunkAndAttachedBranches)
                return false;

            float localY = GetTrunkLocalHeight(item.transform.position);
            return localY >= rule.trunkMinLocalY - 0.35f && localY <= rule.trunkMaxLocalY + 0.35f;
        }

        public bool TryRefineBranchRayHit(
            GrabbableItem branch,
            Ray worldRay,
            float maxDistance,
            out Vector3 exactWorldPoint,
            out Vector3 exactWorldNormal)
        {
            exactWorldPoint = Vector3.zero;
            exactWorldNormal = Vector3.up;

            if (branch == null)
                return false;

            _scratchMeshFilters.Clear();
            branch.GetComponentsInChildren(false, _scratchMeshFilters);

            float bestWorldDist = maxDistance;
            bool found = false;

            for (int i = 0; i < _scratchMeshFilters.Count; i++)
            {
                MeshFilter mf = _scratchMeshFilters[i];
                if (mf == null || mf.sharedMesh == null || mf.gameObject.name.Contains("Indicator"))
                    continue;

                Mesh mesh = mf.sharedMesh;
                if (!mesh.isReadable)
                    continue;

                if (!MeshCache.TryGetValue(mesh, out CachedMeshData data))
                {
                    data = new CachedMeshData
                    {
                        Vertices = mesh.vertices,
                        Triangles = mesh.triangles,
                        LocalBounds = mesh.bounds
                    };
                    MeshCache[mesh] = data;
                }

                Transform tf = mf.transform;
                Vector3 localOrigin = tf.InverseTransformPoint(worldRay.origin);
                Vector3 localDir = tf.InverseTransformDirection(worldRay.direction);
                float localDirLen = localDir.magnitude;
                if (localDirLen < 1e-6f)
                    continue;
                Vector3 localDirNorm = localDir / localDirLen;
                Ray localRay = new Ray(localOrigin, localDirNorm);

                if (!data.LocalBounds.IntersectRay(localRay, out float boundsDist))
                    continue;

                Vector3[] verts = data.Vertices;
                int[] tris = data.Triangles;

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 v0 = verts[tris[t]];
                    Vector3 v1 = verts[tris[t + 1]];
                    Vector3 v2 = verts[tris[t + 2]];

                    if (!RayIntersectsTriangle(localOrigin, localDirNorm, v0, v1, v2, out float localDist))
                        continue;

                    Vector3 localHit = localOrigin + localDirNorm * localDist;
                    Vector3 worldHit = tf.TransformPoint(localHit);
                    float worldDist = Vector3.Distance(worldRay.origin, worldHit);
                    if (worldDist > bestWorldDist)
                        continue;

                    Vector3 localNorm = Vector3.Cross(v1 - v0, v2 - v0);
                    Vector3 worldNorm = tf.TransformDirection(localNorm);
                    if (worldNorm.sqrMagnitude < 1e-8f)
                        worldNorm = -worldRay.direction;
                    else
                        worldNorm.Normalize();

                    if (Vector3.Dot(worldNorm, worldRay.direction) > 0f)
                        worldNorm = -worldNorm;

                    bestWorldDist = worldDist;
                    exactWorldPoint = worldHit;
                    exactWorldNormal = worldNorm;
                    found = true;
                }
            }

            return found;
        }

        private static bool RayIntersectsTriangle(
            Vector3 origin,
            Vector3 dir,
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            out float t)
        {
            t = 0f;
            const float eps = 1e-6f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (det > -eps && det < eps)
                return false;

            float invDet = 1f / det;
            Vector3 s = origin - v0;
            float u = Vector3.Dot(s, p) * invDet;
            if (u < 0f || u > 1f)
                return false;

            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(dir, q) * invDet;
            if (v < 0f || u + v > 1f)
                return false;

            float dist = Vector3.Dot(e2, q) * invDet;
            if (dist <= eps)
                return false;

            t = dist;
            return true;
        }

        public void UpdateHighlight(GrabbableItem heldItem, bool hasValidAim, Vector3 aimWorldPoint)
        {
            if (heldItem == null || treeState == null || !treeState.IsTrunkUpright || !TryGetRule(heldItem, out PlacementZoneRule rule) || rule.surfaceTarget == PlacementSurfaceTarget.None)
            {
                ClearHighlight();
                return;
            }

            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            _nextHighlightedRenderers.Clear();

            bool includeTrunk = rule.surfaceTarget == PlacementSurfaceTarget.Trunk || rule.surfaceTarget == PlacementSurfaceTarget.TrunkAndAttachedBranches;
            bool includeBranches = rule.surfaceTarget == PlacementSurfaceTarget.AttachedBranches || rule.surfaceTarget == PlacementSurfaceTarget.TrunkAndAttachedBranches;

            Vector4 aimVec = new Vector4(aimWorldPoint.x, aimWorldPoint.y, aimWorldPoint.z, hasValidAim ? rule.aimGlowRadius : 0f);

            if (includeTrunk && trunkRenderer != null)
            {
                float worldMinY = GetTrunkWorldY(rule.trunkMinLocalY);
                float worldMaxY = GetTrunkWorldY(rule.trunkMaxLocalY);
                if (worldMinY > worldMaxY)
                {
                    float tmp = worldMinY;
                    worldMinY = worldMaxY;
                    worldMaxY = tmp;
                }

                Vector4 bandVec = new Vector4(worldMinY, worldMaxY, Mathf.Max(0.1f, rule.bandFeather), 1f);
                ApplyHighlightToRenderer(trunkRenderer, rule.highlightIntensity, rule.highlightColor, bandVec, aimVec);
                _nextHighlightedRenderers.Add(trunkRenderer);
            }

            if (includeBranches && treeState != null)
            {
                Vector4 noBandVec = new Vector4(0f, 100f, 1f, 0f);
                foreach (GrabbableItem attached in treeState.AttachedItems)
                {
                    if (attached == null || attached.Category != ItemCategory.Branch || attached.State != GrabbableItem.ItemState.Attached)
                        continue;

                    _scratchRenderers.Clear();
                    attached.GetComponentsInChildren(true, _scratchRenderers);
                    for (int i = 0; i < _scratchRenderers.Count; i++)
                    {
                        MeshRenderer mr = _scratchRenderers[i];
                        if (mr == null || mr.gameObject.name.Contains("Indicator"))
                            continue;
                        ApplyHighlightToRenderer(mr, rule.highlightIntensity, rule.highlightColor, noBandVec, aimVec);
                        _nextHighlightedRenderers.Add(mr);
                    }
                }
            }

            for (int i = 0; i < _activeHighlightedRenderers.Count; i++)
            {
                MeshRenderer prev = _activeHighlightedRenderers[i];
                if (prev != null && !_nextHighlightedRenderers.Contains(prev))
                    ResetRendererHighlight(prev);
            }

            _activeHighlightedRenderers.Clear();
            for (int i = 0; i < _nextHighlightedRenderers.Count; i++)
                _activeHighlightedRenderers.Add(_nextHighlightedRenderers[i]);
        }

        public void ClearHighlight()
        {
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            for (int i = 0; i < _activeHighlightedRenderers.Count; i++)
            {
                if (_activeHighlightedRenderers[i] != null)
                    ResetRendererHighlight(_activeHighlightedRenderers[i]);
            }
            _activeHighlightedRenderers.Clear();
        }

        private float GetTrunkLocalHeight(Vector3 worldPos)
        {
            if (trunkPivot == null)
                return worldPos.y;
            Vector3 local = trunkPivot.InverseTransformPoint(worldPos);
            return Mathf.Abs(local.z) > Mathf.Abs(local.y) ? local.z : local.y;
        }

        private float GetTrunkWorldY(float trunkHeightCoord)
        {
            if (trunkPivot == null)
                return trunkHeightCoord;
            return trunkPivot.TransformPoint(new Vector3(0f, trunkHeightCoord, 0f)).y;
        }

        private void ApplyHighlightToRenderer(MeshRenderer mr, float strength, Color color, Vector4 bandVec, Vector4 aimVec)
        {
            mr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(HighlightStrengthId, strength);
            _mpb.SetColor(HighlightColorId, color);
            _mpb.SetVector(BandMinMaxId, bandVec);
            _mpb.SetVector(AimPointId, aimVec);
            mr.SetPropertyBlock(_mpb);
        }

        private void ResetRendererHighlight(MeshRenderer mr)
        {
            mr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(HighlightStrengthId, 0f);
            mr.SetPropertyBlock(_mpb);
        }
    }
}
