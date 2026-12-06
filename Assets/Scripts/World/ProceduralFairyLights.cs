using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ChristmasTree
{
    /// <summary>
    /// Reusable procedural fairy light string that generates a sine-sagged cable via LineRenderer
    /// and distributes glowing bulbs along the curve in both Edit Mode and at runtime.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    public class ProceduralFairyLights : MonoBehaviour
    {
        private const string GeneratedContainerName = "GeneratedBulbs";
        private const string GeneratedGarlandName = "GeneratedGarland";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");

        [Header("Control Points")]
        [SerializeField] private bool useLocalSpace = true;
        [SerializeField] private List<Vector3> controlPoints = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(6f, 0f, 0f)
        };

        [Header("Cable")]
        [SerializeField] private Material cableMaterial;
        [SerializeField, Min(0.002f)] private float cableWidth = 0.03f;
        [SerializeField, Min(0f)] private float sagAmount = 0.75f;
        [SerializeField, Range(2, 64)] private int subdivisionsPerSegment = 16;
        [SerializeField] private Vector3 sagDirection = Vector3.down;

        [Header("Bulbs")]
        [SerializeField] private bool includeLights = true;
        [SerializeField] private GameObject bulbSource;
        [SerializeField] private Material bulbMaterial;
        [SerializeField, Min(0.01f)] private float baseModelScale = 64.4604645f;
        [SerializeField, Min(0.05f)] private float bulbScale = 1.0f;
        [SerializeField, Range(0.05f, 1f)] private float bulbSpacing = 0.25f;
        [SerializeField] private bool placeBulbAtEnd = true;
        [SerializeField] private Vector3 bulbRotationOffset = Vector3.zero;

        [Header("Garland")]
        [SerializeField] private bool enableGarland = false;
        [SerializeField] private bool hideCableWhenGarlandEnabled = true;
        [SerializeField] private Material garlandFoliageMaterial;
        [SerializeField, Min(0.05f)] private float garlandRadius = 0.24f;
        [SerializeField, Range(4, 32)] private int garlandBoughRingsPerSegment = 14;
        [SerializeField, Range(3, 8)] private int garlandBoughsPerRing = 5;
        [SerializeField, Range(0f, 0.4f)] private float garlandRoughness = 0.18f;
        [SerializeField, Range(0f, 0.6f)] private float garlandBulbRadialOffset = 0.22f;

        [Header("Colours & Emission")]
        [SerializeField] private bool useFestivePalette = true;
        [SerializeField] private Color[] festivePalette = new Color[]
        {
            new Color(1.00f, 0.08f, 0.10f, 1f), // Bright red
            new Color(0.05f, 0.92f, 0.28f, 1f), // Emerald green
            new Color(0.00f, 0.90f, 1.00f, 1f), // Cyan
            new Color(0.10f, 0.45f, 1.00f, 1f), // Electric blue
            new Color(1.00f, 0.10f, 0.78f, 1f), // Magenta
            new Color(0.62f, 0.15f, 1.00f, 1f), // Purple
            new Color(1.00f, 0.85f, 0.10f, 1f), // Warm yellow
            new Color(1.00f, 0.42f, 0.04f, 1f)  // Orange
        };
        [SerializeField, Range(0f, 1f)] private float hueMin = 0f;
        [SerializeField, Range(0f, 1f)] private float hueMax = 1f;
        [SerializeField, Range(0f, 1f)] private float saturationMin = 0.82f;
        [SerializeField, Range(0f, 1f)] private float saturationMax = 1.0f;
        [SerializeField, Range(0f, 1f)] private float valueMin = 0.88f;
        [SerializeField, Range(0f, 1f)] private float valueMax = 1.0f;
        [SerializeField] private int randomSeed = 12345;
        [SerializeField, Min(0f)] private float emissionIntensity = 12.0f;

        [Header("LOD & Performance")]
        [SerializeField] private bool enableLODs = true;
        [SerializeField, Range(0.05f, 0.9f)] private float lod0ScreenHeight = 0.14f;
        [SerializeField, Range(0.01f, 0.5f)] private float lod1ScreenHeight = 0.04f;
        [SerializeField, Range(0.001f, 0.2f)] private float lod2ScreenHeight = 0.002f;
        [SerializeField] private bool enableLodCrossFade = true;
        [SerializeField] private bool animateLodCrossFade = true;
        [SerializeField, Range(0.05f, 0.5f)] private float lodFadeTransitionWidth = 0.2f;
        [SerializeField] private bool bulbsCastShadows = false;
        [SerializeField] private bool garlandCastShadows = false;

        [Header("Baked GI")]
        [SerializeField] private bool contributeToBakedGI = true;
        [SerializeField] private Material[] bakedPaletteMaterials;

        private LineRenderer _lineRenderer;
        private readonly List<Vector3> _cablePoints = new List<Vector3>(128);
        private MaterialPropertyBlock _propBlock;
        private static Material _fallbackCableMaterial;
        private static Material _fallbackGarlandMaterial;
        private static Material _batchedBulbMaterial;
        private Mesh _garlandMeshLod0;
        private Mesh _garlandMeshLod1;
        private Mesh _garlandMeshLod2;
        private Mesh _bulbMeshLod1;
        private Mesh _bulbMeshLod2;
        private bool _isRegenerating;
#if UNITY_EDITOR
        private bool _editorRegenQueued;
#endif

        public bool UseLocalSpace
        {
            get => useLocalSpace;
            set => useLocalSpace = value;
        }

        public List<Vector3> ControlPoints => controlPoints;
        public int PointCount => controlPoints != null ? controlPoints.Count : 0;
        public float SagAmount
        {
            get => sagAmount;
            set => sagAmount = Mathf.Max(0f, value);
        }
        public float BulbScale
        {
            get => bulbScale;
            set => bulbScale = Mathf.Max(0.05f, value);
        }
        public int SubdivisionsPerSegment => subdivisionsPerSegment;
        public int RandomSeed
        {
            get => randomSeed;
            set => randomSeed = value;
        }
        public bool EnableGarland
        {
            get => enableGarland;
            set => enableGarland = value;
        }
        public bool IncludeLights
        {
            get => includeLights;
            set => includeLights = value;
        }

        public void ConfigureMode(bool garland, bool lights)
        {
            enableGarland = garland;
            includeLights = lights;
            Regenerate();
        }

        private Vector3 NormalizedSagDirection =>
            sagDirection.sqrMagnitude > 1e-6f ? sagDirection.normalized : Vector3.down;

        public Vector3 GetWorldPoint(int index)
        {
            Vector3 p = controlPoints[index];
            return useLocalSpace ? transform.TransformPoint(p) : p;
        }

        public void SetWorldPoint(int index, Vector3 worldPos)
        {
            if (controlPoints == null || index < 0 || index >= controlPoints.Count)
                return;
            controlPoints[index] = useLocalSpace ? transform.InverseTransformPoint(worldPos) : worldPos;
        }

        public Vector3 EvaluateSegmentPoint(int segmentIndex, float t)
        {
            Vector3 a = GetWorldPoint(segmentIndex);
            Vector3 b = GetWorldPoint(segmentIndex + 1);
            float sag = sagAmount * Mathf.Sin(Mathf.PI * t);
            return Vector3.Lerp(a, b, t) + NormalizedSagDirection * sag;
        }

        public Vector3 EvaluateSegmentTangent(int segmentIndex, float t)
        {
            Vector3 a = GetWorldPoint(segmentIndex);
            Vector3 b = GetWorldPoint(segmentIndex + 1);
            Vector3 tangent = (b - a) + NormalizedSagDirection * (sagAmount * Mathf.PI * Mathf.Cos(Mathf.PI * t));
            return tangent.sqrMagnitude > 1e-8f ? tangent.normalized : Vector3.forward;
        }

        public void SetPoints(IList<Vector3> points, bool localSpace = true)
        {
            useLocalSpace = localSpace;
            if (controlPoints == null)
                controlPoints = new List<Vector3>();
            controlPoints.Clear();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                    controlPoints.Add(points[i]);
            }
            Regenerate();
        }

        /// <summary>
        /// Updates only the LineRenderer cable curve without rebuilding bulb GameObjects (ideal for smooth per-frame previews).
        /// </summary>
        public void UpdateCableOnly(IList<Vector3> points, bool localSpace = true)
        {
            useLocalSpace = localSpace;
            if (controlPoints == null)
                controlPoints = new List<Vector3>();
            controlPoints.Clear();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                    controlPoints.Add(points[i]);
            }

            EnsureDefaultsIfMissing();
            if (controlPoints.Count < 2)
            {
                if (_lineRenderer != null)
                    _lineRenderer.positionCount = 0;
                return;
            }
            UpdateCableGeometry();
        }

        public void AddPoint(Vector3 point)
        {
            if (controlPoints == null)
                controlPoints = new List<Vector3>();
            controlPoints.Add(point);
            Regenerate();
        }

        public void ClearPoints()
        {
            if (controlPoints != null)
                controlPoints.Clear();
            ClearGenerated();
        }

        private bool IsPrefabAsset()
        {
#if UNITY_EDITOR
            return PrefabUtility.IsPartOfPrefabAsset(gameObject);
#else
            return false;
#endif
        }

        public void ClearGenerated()
        {
            if (IsPrefabAsset())
                return;

            if (_lineRenderer == null)
                _lineRenderer = GetComponent<LineRenderer>();
            if (_lineRenderer != null)
                _lineRenderer.positionCount = 0;

            Transform container = transform.Find(GeneratedContainerName);
            if (container != null)
            {
                if (Application.isPlaying)
                    Destroy(container.gameObject);
                else
                    DestroyImmediate(container.gameObject);
            }

            Transform garland = transform.Find(GeneratedGarlandName);
            if (garland != null)
            {
                if (Application.isPlaying)
                    Destroy(garland.gameObject);
                else
                    DestroyImmediate(garland.gameObject);
            }

            ReleaseGeneratedMeshes();
        }

        private void ReleaseGeneratedMeshes()
        {
            DestroyMeshSafe(ref _garlandMeshLod0);
            DestroyMeshSafe(ref _garlandMeshLod1);
            DestroyMeshSafe(ref _garlandMeshLod2);
            DestroyMeshSafe(ref _bulbMeshLod1);
            DestroyMeshSafe(ref _bulbMeshLod2);
        }

        private static void DestroyMeshSafe(ref Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
            mesh = null;
        }

        public void Regenerate()
        {
            if (IsPrefabAsset() || _isRegenerating)
                return;

            _isRegenerating = true;
            try
            {
                EnsureDefaultsIfMissing();

                if (controlPoints == null || controlPoints.Count < 2)
                {
                    ClearGenerated();
                    return;
                }

                UpdateCableGeometry();
                RebuildGarland();
                RebuildBulbs();
                transform.hasChanged = false;
            }
            finally
            {
                _isRegenerating = false;
            }
        }

        private void Awake()
        {
            if (IsPrefabAsset())
                return;

            _lineRenderer = GetComponent<LineRenderer>();
            ApplySavedOrRegenerateColors();
        }

        private void OnEnable()
        {
            if (IsPrefabAsset())
                return;

            _lineRenderer = GetComponent<LineRenderer>();
            ApplySavedOrRegenerateColors();
        }

        private void OnDestroy()
        {
            ReleaseGeneratedMeshes();
        }

        private void LateUpdate()
        {
            if (IsPrefabAsset() || _isRegenerating)
                return;

            if (transform.hasChanged)
            {
                transform.hasChanged = false;
                if (controlPoints != null && controlPoints.Count >= 2)
                {
                    if (useLocalSpace)
                    {
                        // World-space LineRenderer needs updated world positions when the string transform moves
                        UpdateCableGeometry();
                    }
                }
            }
        }

#if UNITY_EDITOR
        private void Reset()
        {
            if (IsPrefabAsset())
                return;

            EnsureDefaultsIfMissing();
            Regenerate();
        }

        private void OnValidate()
        {
            if (IsPrefabAsset() || _isRegenerating || _editorRegenQueued)
                return;

            _editorRegenQueued = true;
            EditorApplication.delayCall += () =>
            {
                _editorRegenQueued = false;
                if (this == null || gameObject == null || IsPrefabAsset())
                    return;
                if (Application.isPlaying)
                    return;
                Regenerate();
            };
        }
#endif

        private void EnsureDefaultsIfMissing()
        {
            if (_lineRenderer == null)
                _lineRenderer = GetComponent<LineRenderer>();

#if UNITY_EDITOR
            if (bulbSource == null)
                bulbSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Bulb.fbx");
            if (bulbMaterial == null)
                bulbMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Textures/Bulb/Materials/Bulb_BaseColor.mat");
            if (cableMaterial == null)
                cableMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_FairyLightCable.mat");
            if (cableMaterial == null)
                cableMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_FairyWire.mat");
            if (garlandFoliageMaterial == null)
                garlandFoliageMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_GarlandPine.mat");
            if (garlandFoliageMaterial == null)
                garlandFoliageMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_PineDark.mat");
            if (bakedPaletteMaterials == null || bakedPaletteMaterials.Length == 0)
            {
                bakedPaletteMaterials = new Material[8];
                for (int i = 0; i < 8; i++)
                    bakedPaletteMaterials[i] = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/FairyBulbs/Mat_FairyBulb_{i}.mat");
            }
#endif
            if (garlandFoliageMaterial == null)
            {
                if (_fallbackGarlandMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null)
                        shader = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (shader != null)
                    {
                        _fallbackGarlandMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                        _fallbackGarlandMaterial.SetColor(BaseColorId, new Color(0.09f, 0.28f, 0.13f, 1f));
                        _fallbackGarlandMaterial.SetFloat("_Smoothness", 0.22f);
                    }
                }
                garlandFoliageMaterial = _fallbackGarlandMaterial;
            }
            if (cableMaterial == null)
            {
                if (_fallbackCableMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null)
                        shader = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (shader != null)
                    {
                        _fallbackCableMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                        _fallbackCableMaterial.SetColor(BaseColorId, new Color(0.10f, 0.11f, 0.12f, 1f));
                    }
                }
                cableMaterial = _fallbackCableMaterial;
            }
        }

        private void UpdateCableGeometry()
        {
            if (_lineRenderer == null)
                _lineRenderer = GetComponent<LineRenderer>();
            if (_lineRenderer == null)
                return;

            if (enableGarland && hideCableWhenGarlandEnabled)
            {
                _lineRenderer.positionCount = 0;
                _lineRenderer.enabled = false;
                return;
            }

            _lineRenderer.enabled = true;
            int segCount = controlPoints.Count - 1;
            int subs = Mathf.Clamp(subdivisionsPerSegment, 2, 64);

            _cablePoints.Clear();
            for (int s = 0; s < segCount; s++)
            {
                int startStep = s == 0 ? 0 : 1;
                for (int step = startStep; step <= subs; step++)
                {
                    float t = (float)step / subs;
                    _cablePoints.Add(EvaluateSegmentPoint(s, t));
                }
            }

            _lineRenderer.useWorldSpace = true;
            _lineRenderer.positionCount = _cablePoints.Count;
            _lineRenderer.startWidth = cableWidth;
            _lineRenderer.endWidth = cableWidth;
            _lineRenderer.numCapVertices = 2;
            _lineRenderer.numCornerVertices = 2;
            if (cableMaterial != null)
                _lineRenderer.sharedMaterial = cableMaterial;

            for (int i = 0; i < _cablePoints.Count; i++)
                _lineRenderer.SetPosition(i, _cablePoints[i]);
        }

        private void RebuildGarland()
        {
            Transform existing = transform.Find(GeneratedGarlandName);
            if (existing != null)
            {
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            DestroyMeshSafe(ref _garlandMeshLod0);
            DestroyMeshSafe(ref _garlandMeshLod1);
            DestroyMeshSafe(ref _garlandMeshLod2);

            if (!enableGarland || controlPoints == null || controlPoints.Count < 2)
                return;

            var garlandGo = new GameObject(GeneratedGarlandName);
            garlandGo.transform.SetParent(transform, false);
            ShadowCastingMode shadowMode = garlandCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            int segCount = controlPoints.Count - 1;
            int ringsLod0 = Mathf.Clamp(garlandBoughRingsPerSegment, 4, 32);
            int boughsLod0 = Mathf.Clamp(garlandBoughsPerRing, 3, 8);
            int subsLod0 = Mathf.Clamp(subdivisionsPerSegment, 2, 64);

            _garlandMeshLod0 = BuildBoughGarlandMesh("ProceduralGarland_LOD0", segCount, ringsLod0, boughsLod0, subsLod0, 1f);
            MeshRenderer mr0 = CreateGarlandLodRenderer("Garland_LOD0", garlandGo.transform, _garlandMeshLod0, shadowMode);

            if (!enableLODs)
                return;

            int ringsLod1 = Mathf.Max(3, ringsLod0 / 2);
            int boughsLod1 = Mathf.Max(3, boughsLod0 - 2);
            int subsLod1 = Mathf.Max(2, subsLod0 / 2);
            _garlandMeshLod1 = BuildBoughGarlandMesh("ProceduralGarland_LOD1", segCount, ringsLod1, boughsLod1, subsLod1, 1.22f);
            MeshRenderer mr1 = CreateGarlandLodRenderer("Garland_LOD1", garlandGo.transform, _garlandMeshLod1, shadowMode);

            int subsLod2 = Mathf.Max(2, subsLod0 / 3);
            _garlandMeshLod2 = BuildTubeGarlandMesh("ProceduralGarland_LOD2", segCount, subsLod2, garlandRadius * 0.68f);
            MeshRenderer mr2 = CreateGarlandLodRenderer("Garland_LOD2", garlandGo.transform, _garlandMeshLod2, shadowMode);

            ApplyThreeTierLODGroup(garlandGo, new[] { mr0 }, new[] { mr1 }, new[] { mr2 });
        }

        private MeshRenderer CreateGarlandLodRenderer(string childName, Transform parent, Mesh mesh, ShadowCastingMode shadowMode)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (garlandFoliageMaterial != null)
                mr.sharedMaterial = garlandFoliageMaterial;
            mr.shadowCastingMode = shadowMode;
            return mr;
        }

        private Mesh BuildBoughGarlandMesh(string meshName, int segCount, int ringsPerSeg, int boughsPerRing, int subs, float boughSizeMult)
        {
            int boughCount = segCount * ringsPerSeg * boughsPerRing;
            int coreSampleCount = segCount * subs + 1;
            var verts = new List<Vector3>(boughCount * 18 + coreSampleCount * 20);
            var uvs = new List<Vector2>(boughCount * 18 + coreSampleCount * 20);
            var tris = new List<int>(boughCount * 18 + coreSampleCount * 30);

            const int coreSides = 5;
            float coreRadius = garlandRadius * 0.24f;
            Vector3 firstTan = transform.InverseTransformDirection(EvaluateSegmentTangent(0, 0f));
            if (firstTan.sqrMagnitude < 1e-8f) firstTan = Vector3.forward;
            firstTan.Normalize();
            ComputeOrthonormalFrame(firstTan, out Vector3 normal, out Vector3 binormal);

            var prevCoreRing = new Vector3[coreSides];
            var currCoreRing = new Vector3[coreSides];
            int coreIdx = 0;
            for (int s = 0; s < segCount; s++)
            {
                int startStep = s == 0 ? 0 : 1;
                for (int step = startStep; step <= subs; step++)
                {
                    float t = (float)step / subs;
                    Vector3 center = transform.InverseTransformPoint(EvaluateSegmentPoint(s, t));
                    Vector3 tan = transform.InverseTransformDirection(EvaluateSegmentTangent(s, t));
                    if (tan.sqrMagnitude < 1e-8f) tan = Vector3.forward;
                    tan.Normalize();

                    normal = Vector3.ProjectOnPlane(normal, tan);
                    if (normal.sqrMagnitude < 1e-6f)
                        ComputeOrthonormalFrame(tan, out normal, out binormal);
                    else
                    {
                        normal.Normalize();
                        binormal = Vector3.Cross(tan, normal).normalized;
                    }

                    for (int side = 0; side < coreSides; side++)
                    {
                        float a = (float)side / coreSides * Mathf.PI * 2f;
                        currCoreRing[side] = center + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * coreRadius;
                    }

                    if (coreIdx > 0)
                    {
                        for (int side = 0; side < coreSides; side++)
                        {
                            int next = (side + 1) % coreSides;
                            AddFlatQuad(verts, uvs, tris,
                                prevCoreRing[side], prevCoreRing[next], currCoreRing[next], currCoreRing[side],
                                Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f));
                        }
                    }

                    System.Array.Copy(currCoreRing, prevCoreRing, coreSides);
                    coreIdx++;
                }
            }

            var rng = new System.Random(randomSeed ^ 0x5F3759DF);
            ComputeOrthonormalFrame(firstTan, out Vector3 bNorm, out Vector3 bBinorm);

            int ringIndex = 0;
            for (int s = 0; s < segCount; s++)
            {
                Vector3 segA = transform.InverseTransformPoint(GetWorldPoint(s));
                Vector3 segB = transform.InverseTransformPoint(GetWorldPoint(s + 1));
                float approxSegLen = Vector3.Distance(segA, segB) + sagAmount * 1.1f;
                float stepLen = Mathf.Max(0.06f, approxSegLen / ringsPerSeg);

                for (int r = 0; r < ringsPerSeg; r++)
                {
                    float t = (r + 0.5f) / ringsPerSeg;
                    Vector3 center = transform.InverseTransformPoint(EvaluateSegmentPoint(s, t));
                    Vector3 tan = transform.InverseTransformDirection(EvaluateSegmentTangent(s, t));
                    if (tan.sqrMagnitude < 1e-8f) tan = Vector3.forward;
                    tan.Normalize();

                    bNorm = Vector3.ProjectOnPlane(bNorm, tan);
                    if (bNorm.sqrMagnitude < 1e-6f)
                        ComputeOrthonormalFrame(tan, out bNorm, out bBinorm);
                    else
                    {
                        bNorm.Normalize();
                        bBinorm = Vector3.Cross(tan, bNorm).normalized;
                    }

                    float ringRoll = (ringIndex * 0.5f) * (Mathf.PI * 2f / boughsPerRing)
                        + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;

                    for (int b = 0; b < boughsPerRing; b++)
                    {
                        float angle = ringRoll + (float)b / boughsPerRing * Mathf.PI * 2f
                            + (float)(rng.NextDouble() * 2.0 - 1.0) * (garlandRoughness * 0.6f);
                        Vector3 radial = (bNorm * Mathf.Cos(angle) + bBinorm * Mathf.Sin(angle)).normalized;

                        float splay = 0.68f + (float)(rng.NextDouble() * 2.0 - 1.0) * (garlandRoughness * 0.45f);
                        Vector3 fwd = (tan + radial * splay).normalized;
                        Vector3 right = Vector3.Cross(radial, fwd);
                        if (right.sqrMagnitude < 1e-6f)
                            right = Vector3.Cross(tan, radial);
                        right.Normalize();
                        Vector3 up = Vector3.Cross(fwd, right).normalized;

                        float scaleJit = (1f + (float)(rng.NextDouble() * 2.0 - 1.0) * garlandRoughness) * boughSizeMult;
                        float boughLen = Mathf.Max(stepLen * 1.45f, garlandRadius * 2.1f) * scaleJit;
                        float boughWidth = garlandRadius * 0.95f * scaleJit;
                        float boughThick = garlandRadius * 0.62f * scaleJit;

                        Vector3 origin = center + radial * (coreRadius * 0.55f);
                        Vector3 tip = origin + fwd * boughLen - up * (boughThick * 0.08f);
                        Vector3 baseTop = origin + up * (boughThick * 0.55f);
                        Vector3 baseBot = origin - up * (boughThick * 0.35f);
                        Vector3 baseLeft = origin - right * (boughWidth * 0.5f) + fwd * (boughLen * 0.14f) + up * (boughThick * 0.08f);
                        Vector3 baseRight = origin + right * (boughWidth * 0.5f) + fwd * (boughLen * 0.14f) + up * (boughThick * 0.08f);

                        AddFlatTri(verts, uvs, tris, baseTop, baseLeft, tip,   new Vector2(0.5f, 0f), new Vector2(0f, 0f),   new Vector2(0.5f, 1f));
                        AddFlatTri(verts, uvs, tris, baseTop, tip, baseRight,  new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(1f, 0f));
                        AddFlatTri(verts, uvs, tris, baseBot, tip, baseLeft,   new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0f));
                        AddFlatTri(verts, uvs, tris, baseBot, baseRight, tip,  new Vector2(0.5f, 0f), new Vector2(1f, 0f),   new Vector2(0.5f, 1f));
                        AddFlatTri(verts, uvs, tris, baseTop, baseBot, baseLeft,  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f));
                        AddFlatTri(verts, uvs, tris, baseTop, baseRight, baseBot, new Vector2(0.5f, 0f), new Vector2(1f, 0f),   new Vector2(0.5f, 0f));
                    }

                    ringIndex++;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh BuildTubeGarlandMesh(string meshName, int segCount, int subs, float radius)
        {
            const int sides = 5;
            int sampleCount = segCount * subs + 1;
            var verts = new List<Vector3>(sampleCount * sides * 4);
            var uvs = new List<Vector2>(sampleCount * sides * 4);
            var tris = new List<int>(sampleCount * sides * 6);

            Vector3 firstTan = transform.InverseTransformDirection(EvaluateSegmentTangent(0, 0f));
            if (firstTan.sqrMagnitude < 1e-8f) firstTan = Vector3.forward;
            firstTan.Normalize();
            ComputeOrthonormalFrame(firstTan, out Vector3 normal, out Vector3 binormal);

            var prevRing = new Vector3[sides];
            var currRing = new Vector3[sides];
            int idx = 0;

            for (int s = 0; s < segCount; s++)
            {
                int startStep = s == 0 ? 0 : 1;
                for (int step = startStep; step <= subs; step++)
                {
                    float t = (float)step / subs;
                    Vector3 center = transform.InverseTransformPoint(EvaluateSegmentPoint(s, t));
                    Vector3 tan = transform.InverseTransformDirection(EvaluateSegmentTangent(s, t));
                    if (tan.sqrMagnitude < 1e-8f) tan = Vector3.forward;
                    tan.Normalize();

                    normal = Vector3.ProjectOnPlane(normal, tan);
                    if (normal.sqrMagnitude < 1e-6f)
                        ComputeOrthonormalFrame(tan, out normal, out binormal);
                    else
                    {
                        normal.Normalize();
                        binormal = Vector3.Cross(tan, normal).normalized;
                    }

                    float scallop = (idx % 2 == 0) ? 1.12f : 0.85f;
                    for (int side = 0; side < sides; side++)
                    {
                        float a = (float)side / sides * Mathf.PI * 2f;
                        currRing[side] = center + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * (radius * scallop);
                    }

                    if (idx > 0)
                    {
                        for (int side = 0; side < sides; side++)
                        {
                            int next = (side + 1) % sides;
                            AddFlatQuad(verts, uvs, tris,
                                prevRing[side], prevRing[next], currRing[next], currRing[side],
                                Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f));
                        }
                    }

                    System.Array.Copy(currRing, prevRing, sides);
                    idx++;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ApplyThreeTierLODGroup(GameObject host, Renderer[] lod0, Renderer[] lod1, Renderer[] lod2)
        {
            float t0 = Mathf.Clamp(lod0ScreenHeight, 0.05f, 0.9f);
            float t1 = Mathf.Clamp(lod1ScreenHeight, 0.01f, t0 - 0.01f);
            float t2 = Mathf.Clamp(lod2ScreenHeight, 0.001f, t1 - 0.005f);

            var lodGroup = host.AddComponent<LODGroup>();
            lodGroup.fadeMode = enableLodCrossFade ? LODFadeMode.CrossFade : LODFadeMode.None;
            lodGroup.animateCrossFading = animateLodCrossFade;
            float fadeW = enableLodCrossFade ? Mathf.Clamp(lodFadeTransitionWidth, 0.05f, 0.5f) : 0f;
            var l0 = new LOD(t0, lod0) { fadeTransitionWidth = fadeW };
            var l1 = new LOD(t1, lod1) { fadeTransitionWidth = fadeW };
            var l2 = new LOD(t2, lod2) { fadeTransitionWidth = fadeW };
            lodGroup.SetLODs(new[] { l0, l1, l2 });
            lodGroup.RecalculateBounds();
        }

        private static void AddFlatQuad(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int idx = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static void AddFlatTri(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2,
            Vector2 uv0, Vector2 uv1, Vector2 uv2)
        {
            int idx = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static void ComputeOrthonormalFrame(Vector3 tangent, out Vector3 normal, out Vector3 binormal)
        {
            Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
            normal = Vector3.Cross(tangent, refUp).normalized;
            binormal = Vector3.Cross(tangent, normal).normalized;
        }

        private struct BulbPlacement
        {
            public Vector3 localPos;
            public Color color;
        }

        private void RebuildBulbs()
        {
            Transform existing = transform.Find(GeneratedContainerName);
            if (existing != null)
            {
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            DestroyMeshSafe(ref _bulbMeshLod1);
            DestroyMeshSafe(ref _bulbMeshLod2);

            if (!includeLights || bulbSource == null)
                return;

            var containerGo = new GameObject(GeneratedContainerName);
            Transform container = containerGo.transform;
            container.SetParent(transform, false);

            Transform lod0Parent = container;
            if (enableLODs)
            {
                var lod0Go = new GameObject("Bulbs_LOD0");
                lod0Go.transform.SetParent(container, false);
                lod0Parent = lod0Go.transform;
            }

            Mesh sourceMesh = null;
            Material fallbackMat = null;
            if (bulbSource.TryGetComponent<MeshFilter>(out var srcMf))
                sourceMesh = srcMf.sharedMesh;
            if (bulbSource.TryGetComponent<MeshRenderer>(out var srcMr))
                fallbackMat = srcMr.sharedMaterial;

            if (sourceMesh == null)
            {
                var childMf = bulbSource.GetComponentInChildren<MeshFilter>();
                if (childMf != null)
                    sourceMesh = childMf.sharedMesh;
                var childMr = bulbSource.GetComponentInChildren<MeshRenderer>();
                if (childMr != null)
                    fallbackMat = childMr.sharedMaterial;
            }

            Material matToUse = bulbMaterial != null ? bulbMaterial : fallbackMat;
            Vector3 sagDir = NormalizedSagDirection;
            Quaternion rotOffset = Quaternion.Euler(bulbRotationOffset);
            Vector3 localBulbScale = Vector3.one * (baseModelScale * bulbScale);
            ShadowCastingMode shadowMode = bulbsCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            var rng = new System.Random(randomSeed);
            int segCount = controlPoints.Count - 1;
            float stepSize = Mathf.Clamp(bulbSpacing, 0.05f, 1f);
            int bulbIndex = 0;

            var placements = enableLODs ? new List<BulbPlacement>(segCount * 5) : null;
            var lod0Renderers = enableLODs ? new List<Renderer>(segCount * 5) : null;

            for (int s = 0; s < segCount; s++)
            {
                for (float t = 0f; t < 1f - 1e-4f; t += stepSize)
                {
                    SpawnBulb(lod0Parent, sourceMesh, matToUse, s, t, sagDir, rotOffset, localBulbScale, shadowMode, rng, bulbIndex++, placements, lod0Renderers);
                }
            }

            if (placeBulbAtEnd && segCount > 0)
            {
                SpawnBulb(lod0Parent, sourceMesh, matToUse, segCount - 1, 1f, sagDir, rotOffset, localBulbScale, shadowMode, rng, bulbIndex, placements, lod0Renderers);
            }

            if (!enableLODs || placements.Count == 0)
                return;

            float approxRadius = Mathf.Max(0.035f, 0.055f * bulbScale);
            _bulbMeshLod1 = BuildBatchedBulbMesh("BatchedBulbs_LOD1", placements, 1, approxRadius);
            _bulbMeshLod2 = BuildTwoTriBulbMesh("BatchedBulbs_LOD2", placements, approxRadius * 1.25f);

            Material batchedMat = GetOrCreateBatchedBulbMaterial();
            if (batchedMat != null && batchedMat.HasProperty(EmissionIntensityId))
                batchedMat.SetFloat(EmissionIntensityId, emissionIntensity);
            MeshRenderer mr1 = CreateBatchedBulbRenderer("Bulbs_LOD1", container, _bulbMeshLod1, batchedMat, shadowMode);
            MeshRenderer mr2 = CreateBatchedBulbRenderer("Bulbs_LOD2", container, _bulbMeshLod2, batchedMat, shadowMode);

            ApplyThreeTierLODGroup(containerGo, lod0Renderers.ToArray(), new[] { mr1 }, new[] { mr2 });
        }

        private static Mesh BuildTwoTriBulbMesh(string meshName, List<BulbPlacement> placements, float radius)
        {
            int count = placements.Count;
            var verts = new List<Vector3>(count * 4);
            var colors = new List<Color>(count * 4);
            var tris = new List<int>(count * 6);

            for (int i = 0; i < count; i++)
            {
                Vector3 c = placements[i].localPos;
                Color col = placements[i].color;
                col.a = 1f;

                int baseIdx = verts.Count;
                // Two crossed triangles (XY + ZY) -> 2 triangles per bulb, visible from any angle with Cull Off
                verts.Add(c + new Vector3(0f, radius, 0f));
                verts.Add(c + new Vector3(-radius, -radius * 0.7f, 0f));
                verts.Add(c + new Vector3(radius, -radius * 0.7f, 0f));
                verts.Add(c + new Vector3(0f, -radius * 0.7f, radius));

                for (int k = 0; k < 4; k++)
                    colors.Add(col);

                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 1);
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetOrCreateBatchedBulbMaterial()
        {
            if (_batchedBulbMaterial != null)
                return _batchedBulbMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Custom/BatchedFairyBulb");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _batchedBulbMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                if (_batchedBulbMaterial.HasProperty(BaseColorId))
                    _batchedBulbMaterial.SetColor(BaseColorId, Color.white);
                if (_batchedBulbMaterial.HasProperty(ColorId))
                    _batchedBulbMaterial.SetColor(ColorId, Color.white);
            }
            return _batchedBulbMaterial;
        }

        private static MeshRenderer CreateBatchedBulbRenderer(string childName, Transform parent, Mesh mesh, Material mat, ShadowCastingMode shadowMode)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null)
                mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadowMode;
            return mr;
        }

        private static Mesh BuildBatchedBulbMesh(string meshName, List<BulbPlacement> placements, int stride, float radius)
        {
            int count = 0;
            for (int i = 0; i < placements.Count; i += stride)
                count++;

            var verts = new List<Vector3>(count * 6);
            var colors = new List<Color>(count * 6);
            var tris = new List<int>(count * 24);

            for (int i = 0; i < placements.Count; i += stride)
            {
                Vector3 c = placements[i].localPos;
                Color col = placements[i].color;
                col.a = 1f;

                int baseIdx = verts.Count;
                verts.Add(c + Vector3.up * radius);
                verts.Add(c + Vector3.down * radius);
                verts.Add(c + Vector3.forward * radius);
                verts.Add(c + Vector3.back * radius);
                verts.Add(c + Vector3.right * radius);
                verts.Add(c + Vector3.left * radius);

                for (int k = 0; k < 6; k++)
                    colors.Add(col);

                int top = baseIdx, bot = baseIdx + 1, fwd = baseIdx + 2, back = baseIdx + 3, right = baseIdx + 4, left = baseIdx + 5;
                tris.Add(top); tris.Add(fwd); tris.Add(right);
                tris.Add(top); tris.Add(right); tris.Add(back);
                tris.Add(top); tris.Add(back); tris.Add(left);
                tris.Add(top); tris.Add(left); tris.Add(fwd);

                tris.Add(bot); tris.Add(right); tris.Add(fwd);
                tris.Add(bot); tris.Add(back); tris.Add(right);
                tris.Add(bot); tris.Add(left); tris.Add(back);
                tris.Add(bot); tris.Add(fwd); tris.Add(left);
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void SpawnBulb(
            Transform container,
            Mesh sourceMesh,
            Material matToUse,
            int segIndex,
            float t,
            Vector3 sagDir,
            Quaternion rotOffset,
            Vector3 localScale,
            ShadowCastingMode shadowMode,
            System.Random rng,
            int index,
            List<BulbPlacement> placements,
            List<Renderer> lod0Renderers)
        {
            Vector3 worldPos = EvaluateSegmentPoint(segIndex, t);
            Vector3 tangent = EvaluateSegmentTangent(segIndex, t);
            Vector3 upDir = sagDir;

            if (enableGarland && garlandBulbRadialOffset > 0.001f)
            {
                ComputeOrthonormalFrame(tangent, out Vector3 n, out Vector3 b);
                float spiralAngle = index * 2.39996323f; // Golden angle distribution around garland
                Vector3 outward = (n * Mathf.Cos(spiralAngle) + b * Mathf.Sin(spiralAngle)).normalized;
                worldPos += outward * garlandBulbRadialOffset;
                upDir = outward;
            }

            Quaternion worldRot = Quaternion.LookRotation(tangent, upDir) * rotOffset;

            GameObject bulbGo;
            if (sourceMesh != null)
            {
                bulbGo = new GameObject($"Bulb_{index:00}");
                var mf = bulbGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sourceMesh;
                var mr = bulbGo.AddComponent<MeshRenderer>();
                if (matToUse != null)
                    mr.sharedMaterial = matToUse;
                mr.shadowCastingMode = shadowMode;
            }
            else
            {
                bulbGo = Instantiate(bulbSource);
                bulbGo.name = $"Bulb_{index:00}";
                var rList = bulbGo.GetComponentsInChildren<MeshRenderer>();
                for (int i = 0; i < rList.Length; i++)
                    rList[i].shadowCastingMode = shadowMode;
            }

            Transform bt = bulbGo.transform;
            bt.SetParent(container, false);
            bt.position = worldPos;
            bt.rotation = worldRot;
            bt.localScale = localScale;

            Color c = PickBulbColor(rng, out int paletteIndex);
            bool usedBakedMat = false;
            if (contributeToBakedGI && useFestivePalette && bakedPaletteMaterials != null &&
                paletteIndex >= 0 && paletteIndex < bakedPaletteMaterials.Length && bakedPaletteMaterials[paletteIndex] != null)
            {
                Material bakedMat = bakedPaletteMaterials[paletteIndex];
                var rList = bulbGo.GetComponentsInChildren<MeshRenderer>();
                for (int i = 0; i < rList.Length; i++)
                {
                    if (rList[i] != null)
                        rList[i].sharedMaterial = bakedMat;
                }
                usedBakedMat = true;
            }

            if (!usedBakedMat)
                ApplyColorToBulb(bulbGo, c);

#if UNITY_EDITOR
            if (contributeToBakedGI && !Application.isPlaying && GetComponent<FairyLightSpool>() == null)
            {
                GameObjectUtility.SetStaticEditorFlags(bulbGo, StaticEditorFlags.ContributeGI);
                var rList = bulbGo.GetComponentsInChildren<MeshRenderer>();
                for (int i = 0; i < rList.Length; i++)
                {
                    if (rList[i] != null)
                        rList[i].scaleInLightmap = 0f;
                }
            }
#endif

            if (placements != null)
                placements.Add(new BulbPlacement { localPos = transform.InverseTransformPoint(worldPos), color = c });
            if (lod0Renderers != null)
            {
                var mr = bulbGo.GetComponentInChildren<MeshRenderer>();
                if (mr != null)
                    lod0Renderers.Add(mr);
            }
        }

        private bool HasValidBakedPaletteMaterials()
        {
            if (!contributeToBakedGI || !useFestivePalette || bakedPaletteMaterials == null || bakedPaletteMaterials.Length == 0)
                return false;
            for (int i = 0; i < bakedPaletteMaterials.Length; i++)
            {
                if (bakedPaletteMaterials[i] != null)
                    return true;
            }
            return false;
        }

        private static bool HasValidMesh(Transform parent, string childName)
        {
            Transform child = parent != null ? parent.Find(childName) : null;
            MeshFilter mf = child != null ? child.GetComponent<MeshFilter>() : null;
            return mf != null && mf.sharedMesh != null;
        }

        private void ApplySavedOrRegenerateColors()
        {
            if (enableGarland)
            {
                Transform garland = transform.Find(GeneratedGarlandName);
                bool garlandValid = garland != null && (enableLODs
                    ? HasValidMesh(garland, "Garland_LOD0") && HasValidMesh(garland, "Garland_LOD1") && HasValidMesh(garland, "Garland_LOD2")
                    : garland.GetComponent<MeshFilter>()?.sharedMesh != null);
                if (!garlandValid && controlPoints != null && controlPoints.Count >= 2)
                {
                    Regenerate();
                    return;
                }
            }

            Transform container = transform.Find(GeneratedContainerName);
            if (container == null)
            {
                if (includeLights && controlPoints != null && controlPoints.Count >= 2)
                    Regenerate();
                else if (controlPoints != null && controlPoints.Count >= 2)
                    UpdateCableGeometry();
                return;
            }

            if (!includeLights)
            {
                RebuildBulbs();
                if (controlPoints != null && controlPoints.Count >= 2)
                    UpdateCableGeometry();
                return;
            }

            Transform bulbParent = container.Find("Bulbs_LOD0");
            if (enableLODs && (bulbParent == null || !HasValidMesh(container, "Bulbs_LOD1") || !HasValidMesh(container, "Bulbs_LOD2")))
            {
                if (controlPoints != null && controlPoints.Count >= 2)
                {
                    Regenerate();
                    return;
                }
            }

            if (bulbParent == null)
                bulbParent = container;

            if (!HasValidBakedPaletteMaterials())
            {
                // Re-apply MaterialPropertyBlock colors because Unity does not serialize MaterialPropertyBlocks
                var rng = new System.Random(randomSeed);
                for (int i = 0; i < bulbParent.childCount; i++)
                {
                    Color c = PickBulbColor(rng, out _);
                    ApplyColorToBulb(bulbParent.GetChild(i).gameObject, c);
                }
            }

            if (controlPoints != null && controlPoints.Count >= 2)
                UpdateCableGeometry();
        }

        private Color PickBulbColor(System.Random rng, out int paletteIndex)
        {
            if (useFestivePalette && festivePalette != null && festivePalette.Length > 0)
            {
                paletteIndex = rng.Next(0, festivePalette.Length);
                Color baseC = festivePalette[paletteIndex];
                Color.RGBToHSV(baseC, out float h, out float s, out float v);
                float jitter = (float)(rng.NextDouble() * 0.04 - 0.02);
                h = Mathf.Repeat(h + jitter, 1f);
                s = Mathf.Clamp(s, 0.80f, 1f);
                v = Mathf.Clamp(v, 0.85f, 1f);
                return Color.HSVToRGB(h, s, v);
            }

            paletteIndex = -1;
            float hue = Mathf.Lerp(hueMin, hueMax, (float)rng.NextDouble());
            float sat = Mathf.Lerp(saturationMin, saturationMax, (float)rng.NextDouble());
            float val = Mathf.Lerp(valueMin, valueMax, (float)rng.NextDouble());
            return Color.HSVToRGB(Mathf.Repeat(hue, 1f), Mathf.Clamp01(sat), Mathf.Clamp01(val));
        }

        private void ApplyColorToBulb(GameObject bulbGo, Color color)
        {
            if (_propBlock == null)
                _propBlock = new MaterialPropertyBlock();

            var renderers = bulbGo.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null)
                    continue;
                mr.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, color);
                _propBlock.SetColor(ColorId, color);
                _propBlock.SetColor(EmissionColorId, color * emissionIntensity);
                mr.SetPropertyBlock(_propBlock);
            }
        }
    }
}
