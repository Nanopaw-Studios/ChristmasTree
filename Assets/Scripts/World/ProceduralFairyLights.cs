using System.Collections.Generic;
using UnityEngine;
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
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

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
        [SerializeField] private GameObject bulbSource;
        [SerializeField] private Material bulbMaterial;
        [SerializeField, Min(0.01f)] private float baseModelScale = 64.4604645f;
        [SerializeField, Min(0.05f)] private float bulbScale = 1.0f;
        [SerializeField, Range(0.05f, 1f)] private float bulbSpacing = 0.25f;
        [SerializeField] private bool placeBulbAtEnd = true;
        [SerializeField] private Vector3 bulbRotationOffset = Vector3.zero;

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

        private LineRenderer _lineRenderer;
        private readonly List<Vector3> _cablePoints = new List<Vector3>(128);
        private MaterialPropertyBlock _propBlock;
        private static Material _fallbackCableMaterial;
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
#endif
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

            if (bulbSource == null)
                return;

            var containerGo = new GameObject(GeneratedContainerName);
            Transform container = containerGo.transform;
            container.SetParent(transform, false);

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

            var rng = new System.Random(randomSeed);
            int segCount = controlPoints.Count - 1;
            float stepSize = Mathf.Clamp(bulbSpacing, 0.05f, 1f);
            int bulbIndex = 0;

            for (int s = 0; s < segCount; s++)
            {
                for (float t = 0f; t < 1f - 1e-4f; t += stepSize)
                {
                    SpawnBulb(container, sourceMesh, matToUse, s, t, sagDir, rotOffset, localBulbScale, rng, bulbIndex++);
                }
            }

            if (placeBulbAtEnd && segCount > 0)
            {
                SpawnBulb(container, sourceMesh, matToUse, segCount - 1, 1f, sagDir, rotOffset, localBulbScale, rng, bulbIndex);
            }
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
            System.Random rng,
            int index)
        {
            Vector3 worldPos = EvaluateSegmentPoint(segIndex, t);
            Vector3 tangent = EvaluateSegmentTangent(segIndex, t);
            Quaternion worldRot = Quaternion.LookRotation(tangent, sagDir) * rotOffset;

            GameObject bulbGo;
            if (sourceMesh != null)
            {
                bulbGo = new GameObject($"Bulb_{index:00}");
                var mf = bulbGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sourceMesh;
                var mr = bulbGo.AddComponent<MeshRenderer>();
                if (matToUse != null)
                    mr.sharedMaterial = matToUse;
            }
            else
            {
                bulbGo = Instantiate(bulbSource);
                bulbGo.name = $"Bulb_{index:00}";
            }

            Transform bt = bulbGo.transform;
            bt.SetParent(container, false);
            bt.position = worldPos;
            bt.rotation = worldRot;
            bt.localScale = localScale;

            Color c = PickBulbColor(rng);
            ApplyColorToBulb(bulbGo, c);
        }

        private void ApplySavedOrRegenerateColors()
        {
            Transform container = transform.Find(GeneratedContainerName);
            if (container == null)
            {
                if (controlPoints != null && controlPoints.Count >= 2)
                    Regenerate();
                return;
            }

            // Re-apply MaterialPropertyBlock colors because Unity does not serialize MaterialPropertyBlocks
            var rng = new System.Random(randomSeed);
            for (int i = 0; i < container.childCount; i++)
            {
                Color c = PickBulbColor(rng);
                ApplyColorToBulb(container.GetChild(i).gameObject, c);
            }

            if (controlPoints != null && controlPoints.Count >= 2)
                UpdateCableGeometry();
        }

        private Color PickBulbColor(System.Random rng)
        {
            if (useFestivePalette && festivePalette != null && festivePalette.Length > 0)
            {
                Color baseC = festivePalette[rng.Next(0, festivePalette.Length)];
                Color.RGBToHSV(baseC, out float h, out float s, out float v);
                float jitter = (float)(rng.NextDouble() * 0.04 - 0.02);
                h = Mathf.Repeat(h + jitter, 1f);
                s = Mathf.Clamp(s, 0.80f, 1f);
                v = Mathf.Clamp(v, 0.85f, 1f);
                return Color.HSVToRGB(h, s, v);
            }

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
