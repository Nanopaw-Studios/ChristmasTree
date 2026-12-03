using System.Collections.Generic;
using ChristmasTree.Shifts;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class SnowCoverageManager : MonoBehaviour
    {
        private const int MaxDynamicClearers = 32;
        private const int MaxTrailStamps = 16;
        private const int MaxExcludeBoxes = 8;

        [Header("Outdoor Snow Bounds (Warehouse-Friendly)")]
        [SerializeField] private Vector2 outdoorBoundsCenter = Vector2.zero;
        [SerializeField] private Vector2 outdoorBoundsSize = new Vector2(240f, 240f);
        [SerializeField] private bool snowOutsideBounds;
        [SerializeField] private float captureTopY = 120f;
        [SerializeField] private float captureBottomY = -20f;
        [SerializeField] private int occlusionResolution = 1024;
        [SerializeField] private int trailResolution = 512;

        [Header("Dynamic Clearing & Trails")]
        [SerializeField] private float playerClearRadius = 1.25f;
        [SerializeField] private float loosePropClearRadius = 0.75f;
        [SerializeField] private float trailRefillRate = 0.002f;
        [Range(0f, 1f)] [SerializeField] private float shiftSnowRestoreAmount = 0.45f;
        [SerializeField] private BoxCollider[] indoorExclusionZones;
        [SerializeField] private Transform[] ignoreRoots;

        private RenderTexture _occlusionRT;
        private RenderTexture _trailRT;
        private RenderTexture _trailTempRT;
        private Material _heightCaptureMat;
        private Material _trailStampMat;
        private TreeStateTracker _treeState;
        private ShiftManager _shiftManager;
        private Mesh _cutGroundMesh;
        private Mesh _cutSnowMesh;

        private readonly Vector4[] _clearerBuffer = new Vector4[MaxDynamicClearers];
        private readonly Vector4[] _stampBuffer = new Vector4[MaxTrailStamps];
        private readonly Vector4[] _excludeMinBuffer = new Vector4[MaxExcludeBoxes];
        private readonly Vector4[] _excludeMaxBuffer = new Vector4[MaxExcludeBoxes];
        private readonly List<MeshRenderer> _staticRenderers = new List<MeshRenderer>();
        private readonly HashSet<Transform> _ignoredSet = new HashSet<Transform>();
        private static readonly HashSet<Collider> ActiveExclusionColliders = new HashSet<Collider>();

        public static bool IsExclusionCollider(Collider col) => col != null && ActiveExclusionColliders.Contains(col);

        private static readonly int SnowOcclusionTexId = Shader.PropertyToID("_SnowOcclusionTex");
        private static readonly int SnowTrailTexId = Shader.PropertyToID("_SnowTrailTex");
        private static readonly int SnowBoundsMinMaxId = Shader.PropertyToID("_SnowBoundsMinMax");
        private static readonly int SnowOutsideBoundsId = Shader.PropertyToID("_SnowOutsideBounds");
        private static readonly int SnowOcclusionReadyId = Shader.PropertyToID("_SnowOcclusionReady");
        private static readonly int SnowDynamicClearerCountId = Shader.PropertyToID("_SnowDynamicClearerCount");
        private static readonly int SnowDynamicClearersId = Shader.PropertyToID("_SnowDynamicClearers");
        private static readonly int SnowExcludeBoxCountId = Shader.PropertyToID("_SnowExcludeBoxCount");
        private static readonly int SnowExcludeMinId = Shader.PropertyToID("_SnowExcludeMin");
        private static readonly int SnowExcludeMaxId = Shader.PropertyToID("_SnowExcludeMax");

        private static readonly int StampCountId = Shader.PropertyToID("_StampCount");
        private static readonly int StampPositionsId = Shader.PropertyToID("_StampPositions");
        private static readonly int RefillAmountId = Shader.PropertyToID("_RefillAmount");

        public bool IsOcclusionReady { get; private set; }
        public int ActiveDynamicClearerCount { get; private set; }

        private void Awake()
        {
            InitializeResources();
            SanitizeExclusionZones();
        }

        private void SanitizeExclusionZones()
        {
            if (indoorExclusionZones == null)
                return;

            for (int i = 0; i < indoorExclusionZones.Length; i++)
            {
                BoxCollider box = indoorExclusionZones[i];
                if (box == null)
                    continue;
                box.isTrigger = true;
                box.gameObject.layer = 2;
                ActiveExclusionColliders.Add(box);
            }
        }

        private void Start()
        {
            _treeState = FindAnyObjectByType<TreeStateTracker>();
            if (_treeState != null)
                _treeState.OnStateChanged += HandleTreeStateChanged;

            _shiftManager = ShiftManager.Instance != null ? ShiftManager.Instance : FindAnyObjectByType<ShiftManager>();
            if (_shiftManager != null)
                _shiftManager.OnWakeUpTriggered += HandleShiftWakeUp;

            ApplyExclusionMeshCutouts();
            BakeStaticOcclusion();
            PushGlobalBoundsAndExclusions();
        }

        private void OnDestroy()
        {
            if (_treeState != null)
                _treeState.OnStateChanged -= HandleTreeStateChanged;
            if (_shiftManager != null)
                _shiftManager.OnWakeUpTriggered -= HandleShiftWakeUp;

            Shader.SetGlobalFloat(SnowOcclusionReadyId, 0f);
            Shader.SetGlobalInt(SnowDynamicClearerCountId, 0);
            Shader.SetGlobalInt(SnowExcludeBoxCountId, 0);

            ReleaseRT(ref _occlusionRT);
            ReleaseRT(ref _trailRT);
            ReleaseRT(ref _trailTempRT);

            if (_heightCaptureMat != null) Destroy(_heightCaptureMat);
            if (_trailStampMat != null) Destroy(_trailStampMat);
            if (_cutGroundMesh != null) Destroy(_cutGroundMesh);
            if (_cutSnowMesh != null) Destroy(_cutSnowMesh);

            if (indoorExclusionZones != null)
            {
                for (int i = 0; i < indoorExclusionZones.Length; i++)
                {
                    if (indoorExclusionZones[i] != null)
                        ActiveExclusionColliders.Remove(indoorExclusionZones[i]);
                }
            }
        }

        private void HandleTreeStateChanged()
        {
            BakeStaticOcclusion();
        }

        private void HandleShiftWakeUp(int newShift)
        {
            RestoreSnowPartial(shiftSnowRestoreAmount);
            BakeStaticOcclusion();
        }

        public void RestoreSnowPartial(float amount)
        {
            if (_trailStampMat == null || _trailRT == null || _trailTempRT == null)
                return;

            _trailStampMat.SetInt(StampCountId, 0);
            _trailStampMat.SetFloat(RefillAmountId, Mathf.Clamp01(amount));
            Graphics.Blit(_trailRT, _trailTempRT, _trailStampMat);
            Graphics.Blit(_trailTempRT, _trailRT);
        }

        [ContextMenu("Apply Exclusion Mesh Cutouts")]
        public void ApplyExclusionMeshCutouts()
        {
            var activeBoxes = CollectActiveExclusionBounds();
            if (activeBoxes.Count == 0)
                return;

            GameObject snowGround = GameObject.Find("SnowGround");
            if (snowGround != null && snowGround.TryGetComponent<MeshFilter>(out MeshFilter groundMf) && groundMf.sharedMesh != null)
            {
                Mesh source = groundMf.sharedMesh;
                if (source.isReadable)
                {
                    if (_cutGroundMesh != null) Destroy(_cutGroundMesh);
                    _cutGroundMesh = CutMeshOutsideBounds(source, snowGround.transform, activeBoxes, "SnowGround_Cut");
                    groundMf.sharedMesh = _cutGroundMesh;
                    if (snowGround.TryGetComponent<MeshCollider>(out MeshCollider mc))
                        mc.sharedMesh = _cutGroundMesh;
                }
            }

            GameObject snowMesh = GameObject.Find("SnowMesh");
            if (snowMesh != null && snowMesh.TryGetComponent<MeshFilter>(out MeshFilter snowMf) && snowMf.sharedMesh != null)
            {
                Mesh source = snowMf.sharedMesh;
                if (source.isReadable)
                {
                    if (_cutSnowMesh != null) Destroy(_cutSnowMesh);
                    _cutSnowMesh = CutMeshOutsideBounds(source, snowMesh.transform, activeBoxes, "SnowMesh_Cut");
                    snowMf.sharedMesh = _cutSnowMesh;
                }
            }
        }

        private List<Bounds> CollectActiveExclusionBounds()
        {
            var result = new List<Bounds>();
            if (indoorExclusionZones == null)
                return result;

            for (int i = 0; i < indoorExclusionZones.Length; i++)
            {
                BoxCollider box = indoorExclusionZones[i];
                if (box != null && box.enabled && box.gameObject.activeInHierarchy)
                    result.Add(box.bounds);
            }
            return result;
        }

        private static Mesh CutMeshOutsideBounds(Mesh source, Transform meshTransform, List<Bounds> boxes, string cutName)
        {
            Vector3[] verts = source.vertices;
            int[] tris = source.triangles;
            var keptTris = new List<int>(tris.Length);

            for (int i = 0; i < tris.Length; i += 3)
            {
                int i0 = tris[i];
                int i1 = tris[i + 1];
                int i2 = tris[i + 2];

                Vector3 w0 = meshTransform.TransformPoint(verts[i0]);
                Vector3 w1 = meshTransform.TransformPoint(verts[i1]);
                Vector3 w2 = meshTransform.TransformPoint(verts[i2]);
                Vector3 center = (w0 + w1 + w2) / 3f;

                bool inside = IsPointInsideAnyBox(center, boxes)
                    || (IsPointInsideAnyBox(w0, boxes) && IsPointInsideAnyBox(w1, boxes) && IsPointInsideAnyBox(w2, boxes));

                if (!inside)
                {
                    keptTris.Add(i0);
                    keptTris.Add(i1);
                    keptTris.Add(i2);
                }
            }

            Mesh cut = Instantiate(source);
            cut.name = cutName;
            cut.triangles = keptTris.ToArray();
            cut.RecalculateBounds();
            return cut;
        }

        private static bool IsPointInsideAnyBox(Vector3 worldPos, List<Bounds> boxes)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                Bounds b = boxes[i];
                if (worldPos.x >= b.min.x && worldPos.x <= b.max.x &&
                    worldPos.y >= b.min.y - 1.0f && worldPos.y <= b.max.y + 1.0f &&
                    worldPos.z >= b.min.z && worldPos.z <= b.max.z)
                {
                    return true;
                }
            }
            return false;
        }

        private void InitializeResources()
        {
            _occlusionRT = new RenderTexture(occlusionResolution, occlusionResolution, 24, RenderTextureFormat.RFloat)
            {
                name = "SnowOcclusionHeightRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _occlusionRT.Create();

            _trailRT = new RenderTexture(trailResolution, trailResolution, 0, RenderTextureFormat.R8)
            {
                name = "SnowTrailRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _trailRT.Create();

            _trailTempRT = new RenderTexture(trailResolution, trailResolution, 0, RenderTextureFormat.R8)
            {
                name = "SnowTrailTempRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _trailTempRT.Create();

            ClearRenderTexture(_trailRT, Color.black);
            ClearRenderTexture(_trailTempRT, Color.black);

            Shader heightShader = Shader.Find("Hidden/ChristmasTree/SnowHeightCapture");
            if (heightShader != null)
                _heightCaptureMat = new Material(heightShader) { hideFlags = HideFlags.HideAndDontSave };

            Shader stampShader = Shader.Find("Hidden/ChristmasTree/SnowTrailStamp");
            if (stampShader != null)
                _trailStampMat = new Material(stampShader) { hideFlags = HideFlags.HideAndDontSave };
        }

        [ContextMenu("Rebake Static Snow Occlusion")]
        public void BakeStaticOcclusion()
        {
            if (_occlusionRT == null || _heightCaptureMat == null)
                return;

            CollectStaticOccluders();

            float halfW = outdoorBoundsSize.x * 0.5f;
            float halfH = outdoorBoundsSize.y * 0.5f;
            Vector3 eyePos = new Vector3(outdoorBoundsCenter.x, captureTopY, outdoorBoundsCenter.y);

            Matrix4x4 camToWorld = Matrix4x4.TRS(eyePos, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * camToWorld.inverse;
            Matrix4x4 ortho = Matrix4x4.Ortho(-halfW, halfW, -halfH, halfH, 0.1f, Mathf.Max(1f, captureTopY - captureBottomY));
            Matrix4x4 proj = GL.GetGPUProjectionMatrix(ortho, true);

            var cmd = new CommandBuffer { name = "BakeSnowOcclusion" };
            cmd.SetRenderTarget(_occlusionRT);
            cmd.ClearRenderTarget(true, true, new Color(-10000f, 0f, 0f, 1f), 1f);
            cmd.SetViewProjectionMatrices(view, proj);

            for (int i = 0; i < _staticRenderers.Count; i++)
            {
                MeshRenderer mr = _staticRenderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy)
                    continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;

                int submeshCount = mf.sharedMesh.subMeshCount;
                for (int s = 0; s < submeshCount; s++)
                    cmd.DrawRenderer(mr, _heightCaptureMat, s);
            }

            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();

            IsOcclusionReady = true;
            PushGlobalBoundsAndExclusions();
        }

        private void CollectStaticOccluders()
        {
            _staticRenderers.Clear();
            _ignoredSet.Clear();

            if (ignoreRoots != null)
            {
                for (int i = 0; i < ignoreRoots.Length; i++)
                {
                    if (ignoreRoots[i] != null)
                        _ignoredSet.Add(ignoreRoots[i]);
                }
            }

            GameObject snowGround = GameObject.Find("SnowGround");
            if (snowGround != null)
                _ignoredSet.Add(snowGround.transform);

            GameObject snowMesh = GameObject.Find("SnowMesh");
            if (snowMesh != null)
                _ignoredSet.Add(snowMesh.transform);

            var players = FindObjectsByType<ActiveRagdollController>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null)
                    _ignoredSet.Add(players[i].transform);
            }

            var allRenderers = FindObjectsByType<MeshRenderer>();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                MeshRenderer mr = allRenderers[i];
                if (mr == null || !mr.gameObject.activeInHierarchy)
                    continue;

                if (IsIgnoredRenderer(mr))
                    continue;

                _staticRenderers.Add(mr);
            }
        }

        private bool IsIgnoredRenderer(MeshRenderer mr)
        {
            Transform t = mr.transform;
            foreach (Transform ignored in _ignoredSet)
            {
                if (ignored != null && t.IsChildOf(ignored))
                    return true;
            }

            if (mr.GetComponentInParent<ActiveRagdollController>() != null)
                return true;

            if (mr.GetComponentInParent<AttachSocket>() != null && mr.gameObject.name.Contains("Indicator"))
                return true;

            var grabbable = mr.GetComponentInParent<GrabbableItem>();
            if (grabbable != null && grabbable.State != GrabbableItem.ItemState.Attached)
                return true;

            Material mat = mr.sharedMaterial;
            if (mat != null && mat.shader != null && mat.shader.name == "Universal Render Pipeline/Custom/SnowLit")
                return true;

            return false;
        }

        private void LateUpdate()
        {
            PushGlobalBoundsAndExclusions();
            UpdateDynamicClearersAndTrails();
        }

        private void PushGlobalBoundsAndExclusions()
        {
            Vector2 minXZ = outdoorBoundsCenter - outdoorBoundsSize * 0.5f;
            Vector2 invSize = new Vector2(
                outdoorBoundsSize.x > 0.001f ? 1f / outdoorBoundsSize.x : 0f,
                outdoorBoundsSize.y > 0.001f ? 1f / outdoorBoundsSize.y : 0f);

            Shader.SetGlobalTexture(SnowOcclusionTexId, _occlusionRT);
            Shader.SetGlobalTexture(SnowTrailTexId, _trailRT);
            Shader.SetGlobalVector(SnowBoundsMinMaxId, new Vector4(minXZ.x, minXZ.y, invSize.x, invSize.y));
            Shader.SetGlobalFloat(SnowOutsideBoundsId, snowOutsideBounds ? 1f : 0f);
            Shader.SetGlobalFloat(SnowOcclusionReadyId, IsOcclusionReady ? 1f : 0f);

            int boxCount = 0;
            if (indoorExclusionZones != null)
            {
                for (int i = 0; i < indoorExclusionZones.Length && boxCount < MaxExcludeBoxes; i++)
                {
                    BoxCollider box = indoorExclusionZones[i];
                    if (box == null || !box.enabled || !box.gameObject.activeInHierarchy)
                        continue;

                    Bounds b = box.bounds;
                    _excludeMinBuffer[boxCount] = new Vector4(b.min.x, b.min.y, b.min.z, 0f);
                    _excludeMaxBuffer[boxCount] = new Vector4(b.max.x, b.max.y, b.max.z, 0f);
                    boxCount++;
                }
            }

            Shader.SetGlobalInt(SnowExcludeBoxCountId, boxCount);
            if (boxCount > 0)
            {
                Shader.SetGlobalVectorArray(SnowExcludeMinId, _excludeMinBuffer);
                Shader.SetGlobalVectorArray(SnowExcludeMaxId, _excludeMaxBuffer);
            }
        }

        private void UpdateDynamicClearersAndTrails()
        {
            int count = 0;
            int stampCount = 0;

            Vector2 minXZ = outdoorBoundsCenter - outdoorBoundsSize * 0.5f;
            float invSizeX = outdoorBoundsSize.x > 0.001f ? 1f / outdoorBoundsSize.x : 0f;
            float invSizeZ = outdoorBoundsSize.y > 0.001f ? 1f / outdoorBoundsSize.y : 0f;

            var players = FindObjectsByType<ActiveRagdollController>();
            for (int i = 0; i < players.Length && count < MaxDynamicClearers; i++)
            {
                ActiveRagdollController ragdoll = players[i];
                if (ragdoll == null || ragdoll.RagdollHips == null)
                    continue;

                Vector3 pos = ragdoll.RagdollHips.position;
                pos.y -= ragdoll.HipGroundOffset;
                _clearerBuffer[count++] = new Vector4(pos.x, pos.y, pos.z, playerClearRadius);

                if (stampCount < MaxTrailStamps)
                {
                    float u = (pos.x - minXZ.x) * invSizeX;
                    float v = (pos.z - minXZ.y) * invSizeZ;
                    if (u >= 0f && u <= 1f && v >= 0f && v <= 1f)
                    {
                        float uvRadius = playerClearRadius * Mathf.Max(invSizeX, invSizeZ);
                        _stampBuffer[stampCount++] = new Vector4(u, v, uvRadius, 1f);
                    }
                }
            }

            var items = FindObjectsByType<GrabbableItem>();
            for (int i = 0; i < items.Length && count < MaxDynamicClearers; i++)
            {
                GrabbableItem item = items[i];
                if (item == null || item.State != GrabbableItem.ItemState.Loose)
                    continue;

                Vector3 pos = item.transform.position;
                _clearerBuffer[count++] = new Vector4(pos.x, pos.y, pos.z, loosePropClearRadius);
            }

            ActiveDynamicClearerCount = count;
            Shader.SetGlobalInt(SnowDynamicClearerCountId, count);
            if (count > 0)
                Shader.SetGlobalVectorArray(SnowDynamicClearersId, _clearerBuffer);

            if (_trailStampMat != null && _trailRT != null && _trailTempRT != null)
            {
                _trailStampMat.SetInt(StampCountId, stampCount);
                if (stampCount > 0)
                    _trailStampMat.SetVectorArray(StampPositionsId, _stampBuffer);
                _trailStampMat.SetFloat(RefillAmountId, trailRefillRate * Time.deltaTime);

                Graphics.Blit(_trailRT, _trailTempRT, _trailStampMat);
                Graphics.Blit(_trailTempRT, _trailRT);
            }
        }

        private static void ClearRenderTexture(RenderTexture rt, Color color)
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, color);
            RenderTexture.active = prev;
        }

        private static void ReleaseRT(ref RenderTexture rt)
        {
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
                rt = null;
            }
        }
    }
}
