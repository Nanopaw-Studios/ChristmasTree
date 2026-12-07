using System.Collections.Generic;
using ChristmasTree.Networking;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// Runtime 6m fairy light spool attached to FairyLights_String.prefab.
    /// Displays a compact bundle while loose/held, then lets the player place points
    /// along surfaces up to maxLength (6m) using ProceduralFairyLights.
    /// </summary>
    [RequireComponent(typeof(ProceduralFairyLights))]
    [RequireComponent(typeof(GrabbableItem))]
    public class FairyLightSpool : MonoBehaviour
    {
        [Header("Spool & Placement")]
        [SerializeField, Min(0.5f)] private float maxLength = 6.0f;
        [SerializeField, Min(0.05f)] private float minSegmentLength = 0.2f;
        [SerializeField] private float heldPreviewSpan = 0.65f;
        [SerializeField] private float heldSagAmount = 0.12f;
        [SerializeField] private float placedSagAmount = 0.35f;
        [SerializeField] private float bulbScale = 0.45f;
        [SerializeField] private float bulbPreviewRebuildThreshold = 0.14f;
        [SerializeField] private float previewSmoothSpeed = 18f;

        private ProceduralFairyLights _fairyLights;
        private GrabbableItem _grabbable;
        private NetworkFairyLightSync _networkSync;
        private Rigidbody _rb;
        private BoxCollider _spoolCollider;

        private readonly List<Vector3> _placedWorldPoints = new List<Vector3>(16);
        private readonly List<Vector3> _previewPointsBuffer = new List<Vector3>(17);
        private readonly List<Vector3> _localPointsBuffer = new List<Vector3>(16);
        private readonly HashSet<GrabbableItem> _anchoredBranches = new HashSet<GrabbableItem>();

        private Transform _firstSurface;
        private float _usedLength;
        private Vector3 _smoothedPreviewEnd;
        private Vector3 _lastBulbPreviewEnd;
        private bool _hasSmoothedPreview;
        private bool _hasLastBulbPreview;

        public float MaxLength => maxLength;
        public float UsedLength => _usedLength;
        public float RemainingLength => Mathf.Max(0f, maxLength - _usedLength);
        public bool IsPlacing { get; private set; }
        public int PlacedPointCount => _placedWorldPoints.Count;

        private void Awake()
        {
            _fairyLights = GetComponent<ProceduralFairyLights>();
            _grabbable = GetComponent<GrabbableItem>();
            _networkSync = GetComponent<NetworkFairyLightSync>();
            _rb = GetComponent<Rigidbody>();
            _spoolCollider = GetComponent<BoxCollider>();

            if (_grabbable != null && _grabbable.State != GrabbableItem.ItemState.Attached)
                ResetToSpoolVisual();
        }

        public void OnPickedUp()
        {
            ResetToSpoolVisual();
            if (_networkSync != null && _networkSync.IsSpawned)
                _networkSync.RequestResetToSpool();
        }

        public bool IsAnchoredToBranch(GrabbableItem branch)
        {
            return branch != null && _anchoredBranches.Contains(branch);
        }

        public void OnDetachedToLoose()
        {
            ResetToSpoolVisual();
            if (_networkSync != null && _networkSync.IsSpawned)
                _networkSync.RequestResetToSpool();
        }

        public void ResetToSpoolVisual()
        {
            IsPlacing = false;
            _placedWorldPoints.Clear();
            _anchoredBranches.Clear();
            _firstSurface = null;
            _usedLength = 0f;
            _hasSmoothedPreview = false;
            _hasLastBulbPreview = false;

            transform.localScale = Vector3.one;
            if (_spoolCollider != null)
                _spoolCollider.enabled = true;
            if (_rb != null && _grabbable != null && _grabbable.State == GrabbableItem.ItemState.Held)
                _rb.isKinematic = false;

            if (_fairyLights == null)
                _fairyLights = GetComponent<ProceduralFairyLights>();
            if (_fairyLights == null)
                return;

            _fairyLights.BulbScale = bulbScale;
            _fairyLights.SagAmount = heldSagAmount;
            float half = heldPreviewSpan * 0.5f;
            _localPointsBuffer.Clear();
            _localPointsBuffer.Add(new Vector3(-half, 0f, 0f));
            _localPointsBuffer.Add(new Vector3(half, 0f, 0f));
            _fairyLights.SetPoints(_localPointsBuffer, localSpace: true);
        }

        /// <summary>
        /// Adds a placement point on a surface. Returns true if the 6m spool is exhausted and placement should auto-finish.
        /// </summary>
        public bool BeginOrAddPoint(Vector3 worldPoint, Transform hitSurface)
        {
            if (_fairyLights == null)
                _fairyLights = GetComponent<ProceduralFairyLights>();

            if (hitSurface != null)
            {
                GrabbableItem branch = hitSurface.GetComponentInParent<GrabbableItem>();
                if (branch != null && branch.Category == ItemCategory.Branch)
                    _anchoredBranches.Add(branch);
            }

            if (_placedWorldPoints.Count == 0)
            {
                _placedWorldPoints.Add(worldPoint);
                _firstSurface = hitSurface;
                _usedLength = 0f;
                IsPlacing = true;
                _smoothedPreviewEnd = worldPoint;
                _hasSmoothedPreview = true;
                _hasLastBulbPreview = false;

                // Pin root at Point 0 so hand physics don't drag/jitter the placed string
                transform.SetParent(null, true);
                transform.position = worldPoint;
                transform.rotation = Quaternion.identity;
                transform.localScale = Vector3.one;
                if (_spoolCollider != null)
                    _spoolCollider.enabled = false;
                if (_rb != null)
                {
                    if (!_rb.isKinematic)
                    {
                        _rb.linearVelocity = Vector3.zero;
                        _rb.angularVelocity = Vector3.zero;
                    }
                    _rb.isKinematic = true;
                }

                if (_fairyLights != null)
                {
                    _fairyLights.BulbScale = bulbScale;
                    _fairyLights.SagAmount = placedSagAmount;
                    _fairyLights.SetPoints(_placedWorldPoints, localSpace: false);
                }
                return false;
            }

            Vector3 prev = _placedWorldPoints[_placedWorldPoints.Count - 1];
            Vector3 clamped = ClampToRemainingLength(prev, worldPoint, out float segLen);
            if (segLen < minSegmentLength)
                return false;

            _placedWorldPoints.Add(clamped);
            _usedLength += segLen;
            _smoothedPreviewEnd = clamped;
            _hasLastBulbPreview = false;

            if (_fairyLights != null)
                _fairyLights.SetPoints(_placedWorldPoints, localSpace: false);

            return RemainingLength <= minSegmentLength;
        }

        public void UpdateLivePreview(Vector3 aimedWorldPoint, bool hasValidSurface)
        {
            if (!IsPlacing || _placedWorldPoints.Count == 0 || _fairyLights == null)
                return;

            Vector3 prev = _placedWorldPoints[_placedWorldPoints.Count - 1];
            Vector3 targetEnd = hasValidSurface
                ? ClampToRemainingLength(prev, aimedWorldPoint, out _)
                : prev;

            if (!_hasSmoothedPreview)
            {
                _smoothedPreviewEnd = targetEnd;
                _hasSmoothedPreview = true;
            }
            else
            {
                _smoothedPreviewEnd = Vector3.Lerp(_smoothedPreviewEnd, targetEnd, Mathf.Clamp01(Time.deltaTime * previewSmoothSpeed));
            }

            _previewPointsBuffer.Clear();
            for (int i = 0; i < _placedWorldPoints.Count; i++)
                _previewPointsBuffer.Add(_placedWorldPoints[i]);

            if (Vector3.Distance(prev, _smoothedPreviewEnd) >= minSegmentLength * 0.5f)
                _previewPointsBuffer.Add(_smoothedPreviewEnd);

            _fairyLights.SagAmount = placedSagAmount;

            bool shouldRebuildBulbs = !_hasLastBulbPreview || Vector3.Distance(_lastBulbPreviewEnd, _smoothedPreviewEnd) >= bulbPreviewRebuildThreshold;
            if (shouldRebuildBulbs)
            {
                _lastBulbPreviewEnd = _smoothedPreviewEnd;
                _hasLastBulbPreview = true;
                _fairyLights.SetPoints(_previewPointsBuffer, localSpace: false);
            }
            else
            {
                _fairyLights.UpdateCableOnly(_previewPointsBuffer, localSpace: false);
            }
        }

        public bool TryFinishPlacement(out Transform attachParent, out Vector3 rootPos, out Quaternion rootRot)
        {
            attachParent = _firstSurface;
            rootPos = Vector3.zero;
            rootRot = Quaternion.identity;

            if (!IsPlacing || _placedWorldPoints.Count < 2)
                return false;

            if (attachParent != null)
            {
                Vector3 ps = attachParent.lossyScale;
                if (Mathf.Abs(ps.x - 1f) > 0.01f || Mathf.Abs(ps.y - 1f) > 0.01f || Mathf.Abs(ps.z - 1f) > 0.01f)
                    attachParent = null;
            }

            rootPos = _placedWorldPoints[0];
            rootRot = Quaternion.identity;
            return true;
        }

        public void FinalizeAfterAttach()
        {
            if (_placedWorldPoints.Count < 2)
                return;

            IsPlacing = false;
            _hasSmoothedPreview = false;
            _hasLastBulbPreview = false;
            transform.localScale = Vector3.one;
            if (_spoolCollider != null)
                _spoolCollider.enabled = true;

            _localPointsBuffer.Clear();
            for (int i = 0; i < _placedWorldPoints.Count; i++)
                _localPointsBuffer.Add(transform.InverseTransformPoint(_placedWorldPoints[i]));

            if (_fairyLights == null)
                _fairyLights = GetComponent<ProceduralFairyLights>();
            if (_fairyLights != null)
            {
                _fairyLights.BulbScale = bulbScale;
                _fairyLights.SagAmount = placedSagAmount;
                _fairyLights.SetPoints(_localPointsBuffer, localSpace: true);
            }

            if (_networkSync != null && _networkSync.IsSpawned)
                _networkSync.SendPlacedPoints(_localPointsBuffer.ToArray(), _fairyLights != null ? _fairyLights.RandomSeed : 12345);
        }

        public void CancelPlacement()
        {
            ResetToSpoolVisual();
        }

        public void ApplySyncedPlacement(Vector3[] localPoints, int seed)
        {
            if (localPoints == null || localPoints.Length < 2)
                return;

            IsPlacing = false;
            _hasSmoothedPreview = false;
            _hasLastBulbPreview = false;
            transform.localScale = Vector3.one;
            if (_spoolCollider != null)
                _spoolCollider.enabled = true;

            if (_fairyLights == null)
                _fairyLights = GetComponent<ProceduralFairyLights>();
            if (_fairyLights != null)
            {
                _fairyLights.RandomSeed = seed;
                _fairyLights.BulbScale = bulbScale;
                _fairyLights.SagAmount = placedSagAmount;
                _fairyLights.SetPoints(localPoints, localSpace: true);
            }
        }

        private Vector3 ClampToRemainingLength(Vector3 from, Vector3 to, out float segLen)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            float rem = RemainingLength;
            if (dist <= rem || dist < 1e-5f)
            {
                segLen = dist;
                return to;
            }

            segLen = rem;
            return from + (delta / dist) * rem;
        }
    }
}
