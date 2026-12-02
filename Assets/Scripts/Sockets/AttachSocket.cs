using UnityEngine;

namespace ChristmasTree
{
    public class AttachSocket : MonoBehaviour
    {
        [SerializeField] private SocketType socketType = SocketType.BranchLarge;
        [SerializeField] private string socketId;
        [SerializeField] private bool startsAvailable;
        [SerializeField] private bool isTrunkSocket = true;
        [SerializeField] private Transform attachPoint;
        [SerializeField] private MeshRenderer indicatorRenderer;

        private MaterialPropertyBlock _mpb;
        private SocketHighlight _highlightState = SocketHighlight.Hidden;
        private Vector3 _baseIndicatorScale = Vector3.one;
        private TreeStateTracker _tracker;

        public SocketType SocketType => socketType;
        public string SocketId => socketId;
        public bool IsTrunkSocket => isTrunkSocket;
        public bool IsAvailable { get; private set; }
        public GrabbableItem Occupant { get; private set; }
        public bool IsEmpty => Occupant == null;
        public Transform AttachPoint => attachPoint != null ? attachPoint : transform;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (string.IsNullOrEmpty(socketId))
                socketId = $"{gameObject.name}_{System.Guid.NewGuid():N}";
            IsAvailable = startsAvailable;
            _mpb = new MaterialPropertyBlock();
            if (indicatorRenderer != null)
            {
                _baseIndicatorScale = indicatorRenderer.transform.localScale;
                indicatorRenderer.enabled = false;
            }
            _tracker = FindAnyObjectByType<TreeStateTracker>();
            if (_tracker != null)
            {
                _tracker.RegisterSocket(this);
                if (isTrunkSocket && _tracker.IsTrunkUpright)
                    IsAvailable = true;
            }
        }

        private void OnDestroy()
        {
            if (_tracker != null)
                _tracker.UnregisterSocket(this);
        }

        public void Configure(SocketType type, string id, bool trunkSocket, bool availableAtStart, Transform point, MeshRenderer indicator)
        {
            socketType = type;
            socketId = id;
            isTrunkSocket = trunkSocket;
            startsAvailable = availableAtStart;
            attachPoint = point;
            indicatorRenderer = indicator;
        }

        public void SetAvailable(bool available)
        {
            IsAvailable = available;
            if (!available)
                SetHighlightState(SocketHighlight.Hidden);
        }

        public bool CanAccept(GrabbableItem item)
        {
            return item != null
                && IsAvailable
                && IsEmpty
                && socketType != SocketType.None
                && item.SocketType == socketType;
        }

        public void Attach(GrabbableItem item)
        {
            Occupant = item;
            SetHighlightState(SocketHighlight.Hidden);
            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();
            if (_tracker != null)
            {
                _tracker.NotifySocketChanged();
                _tracker.NotifyTreeBumped(0.45f);
            }
        }

        public void Detach()
        {
            if (Occupant == null)
                return;
            Occupant = null;
            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();
            if (_tracker != null)
            {
                _tracker.NotifySocketChanged();
                _tracker.NotifyTreeBumped(0.35f);
            }
        }

        public void SetHighlightState(SocketHighlight state)
        {
            _highlightState = state;
            if (indicatorRenderer == null)
                return;

            if (state == SocketHighlight.Hidden || !IsAvailable || !IsEmpty)
            {
                indicatorRenderer.enabled = false;
                return;
            }

            indicatorRenderer.enabled = true;
            ApplyHighlightVisual(Time.time);
        }

        private void Update()
        {
            if (indicatorRenderer != null && indicatorRenderer.enabled && _highlightState != SocketHighlight.Hidden)
                ApplyHighlightVisual(Time.time);
        }

        private void ApplyHighlightVisual(float time)
        {
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            bool targeted = _highlightState == SocketHighlight.Targeted;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * (targeted ? 7f : 3.5f));

            float scaleMul = targeted ? Mathf.Lerp(1.15f, 1.45f, pulse) : Mathf.Lerp(0.75f, 0.95f, pulse);
            indicatorRenderer.transform.localScale = _baseIndicatorScale * scaleMul;

            Color baseCol = targeted ? new Color(1f, 0.88f, 0.25f, 1f) : new Color(0.55f, 0.95f, 0.85f, 1f);
            Color emissive = baseCol * (targeted ? Mathf.Lerp(2.2f, 3.6f, pulse) : Mathf.Lerp(0.7f, 1.3f, pulse));

            indicatorRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, baseCol);
            _mpb.SetColor(EmissionColorId, emissive);
            indicatorRenderer.SetPropertyBlock(_mpb);
        }
    }
}
