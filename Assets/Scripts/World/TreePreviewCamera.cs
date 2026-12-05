using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class TreePreviewCamera : MonoBehaviour
    {
        private struct CachedMeshEntry
        {
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Color WireColor;
        }

        [SerializeField] private TreeProgressTracker progressTracker;
        [SerializeField] private Transform treeRoot;
        [SerializeField] private int textureSize = 512;
        [SerializeField] private float fieldOfView = 35f;
        [SerializeField] private float elevationDegrees = 22f;
        [SerializeField] private float orbitSpeedDegrees = 12f;
        [SerializeField] private float paddingFactor = 1.25f;
        [SerializeField] private float renderInterval = 0.066f;
        [SerializeField] private Color backgroundColor = new Color(0.05f, 0.08f, 0.11f, 1f);
        [SerializeField] private Color trunkBranchWireColor = new Color(0.35f, 0.95f, 0.72f, 1f);
        [SerializeField] private Color decorationWireColor = new Color(1.00f, 0.78f, 0.30f, 1f);
        [SerializeField] private Color starWireColor = new Color(1.00f, 0.92f, 0.35f, 1f);
        [SerializeField] private Color fillColor = new Color(0.04f, 0.10f, 0.12f, 0.75f);
        [SerializeField] private float wireThickness = 1.35f;

        private static readonly int WireColorId = Shader.PropertyToID("_WireColor");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int WireThicknessId = Shader.PropertyToID("_WireThickness");

        private readonly List<CachedMeshEntry> _cachedMeshes = new List<CachedMeshEntry>();
        private readonly HashSet<MeshRenderer> _seenRenderers = new HashSet<MeshRenderer>();

        private RenderTexture _renderTexture;
        private Material _wireframeMaterial;
        private MaterialPropertyBlock _mpb;
        private CommandBuffer _cmd;
        private float _orbitAngle;
        private float _renderTimer;
        private bool _dirty;

        public RenderTexture PreviewTexture => _renderTexture;

        private void Awake()
        {
            if (progressTracker == null)
                progressTracker = GetComponent<TreeProgressTracker>();
            if (progressTracker == null)
                progressTracker = FindAnyObjectByType<TreeProgressTracker>();

            TryResolveTreeRoot();
            EnsureResources();
        }

        private void TryResolveTreeRoot()
        {
            if (treeRoot != null)
                return;

            if (progressTracker != null && progressTracker.TreeState != null)
                treeRoot = progressTracker.TreeState.transform;
            else
            {
                var tracker = FindAnyObjectByType<TreeStateTracker>();
                if (tracker != null)
                    treeRoot = tracker.transform;
            }
        }

        private void OnEnable()
        {
            if (progressTracker != null)
                progressTracker.OnProgressChanged += HandleProgressChanged;
        }

        private void OnDisable()
        {
            if (progressTracker != null)
                progressTracker.OnProgressChanged -= HandleProgressChanged;
        }

        private void Start()
        {
            RebuildMeshCache();
            RenderNow();
        }

        private void Update()
        {
            if (treeRoot == null)
            {
                TryResolveTreeRoot();
                if (treeRoot != null)
                    _dirty = true;
            }

            _orbitAngle = (_orbitAngle + orbitSpeedDegrees * Time.deltaTime) % 360f;
            _renderTimer += Time.deltaTime;

            if (_dirty)
            {
                RebuildMeshCache();
                RenderNow();
                _renderTimer = 0f;
                _dirty = false;
                return;
            }

            if (_renderTimer >= renderInterval)
            {
                _renderTimer = 0f;
                RenderNow();
            }
        }

        private void OnDestroy()
        {
            if (_cmd != null)
            {
                _cmd.Release();
                _cmd = null;
            }

            if (_wireframeMaterial != null)
            {
                Destroy(_wireframeMaterial);
                _wireframeMaterial = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }

        public void MarkDirtyAndRender()
        {
            RebuildMeshCache();
            RenderNow();
            _dirty = false;
            _renderTimer = 0f;
        }

        private void HandleProgressChanged(TreeProgressData _)
        {
            _dirty = true;
        }

        private void EnsureResources()
        {
            if (_renderTexture == null)
            {
                int size = Mathf.Clamp(textureSize, 128, 1024);
                _renderTexture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32)
                {
                    name = "TreePreviewRT",
                    filterMode = FilterMode.Bilinear,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _renderTexture.Create();
            }

            if (_wireframeMaterial == null)
            {
                Shader shader = Shader.Find("ChristmasTree/TreePreviewWireframe");
                if (shader != null)
                {
                    _wireframeMaterial = new Material(shader)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
            }

            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            if (_cmd == null)
                _cmd = new CommandBuffer { name = "TreePreviewRender" };
        }

        private void RebuildMeshCache()
        {
            TryResolveTreeRoot();
            _cachedMeshes.Clear();
            _seenRenderers.Clear();

            if (treeRoot != null)
                CollectMeshesFromHierarchy(treeRoot);

            var allAttached = FindObjectsByType<GrabbableItem>(FindObjectsSortMode.None);
            for (int i = 0; i < allAttached.Length; i++)
            {
                GrabbableItem item = allAttached[i];
                if (item == null || item.State != GrabbableItem.ItemState.Attached)
                    continue;
                if (treeRoot != null && item.transform.IsChildOf(treeRoot))
                    continue;

                CollectMeshesFromHierarchy(item.transform);
            }
        }

        private void CollectMeshesFromHierarchy(Transform root)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null)
                    continue;

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || _seenRenderers.Contains(mr))
                    continue;

                if (IsSocketIndicator(mr))
                    continue;

                _seenRenderers.Add(mr);
                _cachedMeshes.Add(new CachedMeshEntry
                {
                    Filter = mf,
                    Renderer = mr,
                    WireColor = ResolveWireColor(mf.transform)
                });
            }
        }

        private static bool IsSocketIndicator(MeshRenderer mr)
        {
            if (mr.gameObject.name.IndexOf("Indicator", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            AttachSocket socket = mr.GetComponentInParent<AttachSocket>();
            if (socket != null && socket.Occupant == null && mr.transform.IsChildOf(socket.transform))
            {
                var item = mr.GetComponentInParent<GrabbableItem>();
                if (item == null)
                    return true;
            }

            return false;
        }

        private Color ResolveWireColor(Transform t)
        {
            var item = t.GetComponentInParent<GrabbableItem>();
            if (item == null)
                return trunkBranchWireColor;

            switch (item.Category)
            {
                case ItemCategory.Star:
                    return starWireColor;
                case ItemCategory.Bauble:
                case ItemCategory.FairyLights:
                    return decorationWireColor;
                default:
                    return trunkBranchWireColor;
            }
        }

        private void RenderNow()
        {
            EnsureResources();
            if (_renderTexture == null || _wireframeMaterial == null || _cmd == null)
                return;

            Bounds bounds = ComputeTreeBounds();
            float radius = Mathf.Max(bounds.extents.magnitude, 1.5f);
            float halfFovRad = Mathf.Max(5f, fieldOfView * 0.5f) * Mathf.Deg2Rad;
            float distance = (radius * paddingFactor) / Mathf.Sin(halfFovRad);

            Quaternion camRot = Quaternion.Euler(elevationDegrees, _orbitAngle, 0f);
            Vector3 camPos = bounds.center - (camRot * Vector3.forward) * distance;

            Matrix4x4 viewMatrix = Matrix4x4.TRS(camPos, camRot, Vector3.one).inverse;
            viewMatrix.m20 = -viewMatrix.m20;
            viewMatrix.m21 = -viewMatrix.m21;
            viewMatrix.m22 = -viewMatrix.m22;
            viewMatrix.m23 = -viewMatrix.m23;

            float near = Mathf.Max(0.1f, distance - radius * 2.5f);
            float far = distance + radius * 3.0f;
            Matrix4x4 projMatrix = GL.GetGPUProjectionMatrix(Matrix4x4.Perspective(fieldOfView, 1f, near, far), false);

            _cmd.Clear();
            _cmd.SetRenderTarget(_renderTexture);
            _cmd.ClearRenderTarget(true, true, backgroundColor);
            _cmd.SetViewProjectionMatrices(viewMatrix, projMatrix);

            for (int i = 0; i < _cachedMeshes.Count; i++)
            {
                CachedMeshEntry entry = _cachedMeshes[i];
                if (entry.Filter == null || entry.Renderer == null || !entry.Renderer.enabled || !entry.Renderer.gameObject.activeInHierarchy)
                    continue;

                Mesh mesh = entry.Filter.sharedMesh;
                if (mesh == null)
                    continue;

                _mpb.Clear();
                _mpb.SetColor(WireColorId, entry.WireColor);
                _mpb.SetColor(FillColorId, fillColor);
                _mpb.SetFloat(WireThicknessId, wireThickness);

                Matrix4x4 modelMatrix = entry.Filter.transform.localToWorldMatrix;
                int subMeshCount = Mathf.Max(1, mesh.subMeshCount);
                for (int s = 0; s < subMeshCount; s++)
                    _cmd.DrawMesh(mesh, modelMatrix, _wireframeMaterial, s, 0, _mpb);
            }

            Graphics.ExecuteCommandBuffer(_cmd);
        }

        private Bounds ComputeTreeBounds()
        {
            bool hasBounds = false;
            Bounds bounds = default;

            for (int i = 0; i < _cachedMeshes.Count; i++)
            {
                MeshRenderer mr = _cachedMeshes[i].Renderer;
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy)
                    continue;

                if (!hasBounds)
                {
                    bounds = mr.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(mr.bounds);
                }
            }

            if (!hasBounds)
            {
                Vector3 center = treeRoot != null ? treeRoot.position + Vector3.up * 2f : Vector3.zero;
                bounds = new Bounds(center, new Vector3(4f, 4f, 4f));
            }

            return bounds;
        }
    }
}
