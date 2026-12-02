using UnityEngine;

namespace ChristmasTree
{
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbableItem : MonoBehaviour
    {
        public enum ItemState
        {
            Loose = 0,
            Held = 1,
            Attached = 2
        }

        [SerializeField] private string displayName = "Item";
        [SerializeField] private ItemCategory category = ItemCategory.Branch;
        [SerializeField] private SocketType socketType = SocketType.None;
        [SerializeField] private Vector3 holdOffset = new Vector3(0.32f, -0.22f, 0.95f);
        [SerializeField] private Vector3 holdEulerOffset = Vector3.zero;
        [SerializeField] private float throwForce = 7.5f;
        [SerializeField] private float heldScaleMultiplier = 1f;
        [SerializeField] private bool enablePendulumSway;
        [SerializeField] private float wobbleDegrees = 10f;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private AttachSocket[] childSockets;
        [SerializeField] private GlowableVisual[] glowables;
        [SerializeField] private Rigidbody rb;
        [SerializeField] private Collider[] colliders;

        private AttachSocket _currentSocket;
        private TreeStateTracker _tracker;
        private PresentSettler _presentSettler;
        private bool[] _initialTriggerStates;

        private float _wobbleTimer;
        private float _swayKick;
        private float _swayPhase;
        private Quaternion _visualBaseLocalRot = Quaternion.identity;

        public string DisplayName => displayName;
        public ItemCategory Category => category;
        public SocketType SocketType => socketType;
        public Vector3 HoldOffset => holdOffset;
        public Vector3 HoldEulerOffset => holdEulerOffset;
        public float ThrowForce => throwForce;
        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public ItemState State { get; private set; } = ItemState.Loose;
        public AttachSocket CurrentSocket => _currentSocket;

        public void Configure(
            string itemName,
            ItemCategory itemCategory,
            SocketType targetSocketType,
            Vector3 carryOffset,
            Vector3 carryEuler,
            float throwImpulse,
            bool pendulumSway,
            Transform visual,
            AttachSocket[] children,
            GlowableVisual[] glows,
            float heldScale = 1f)
        {
            displayName = itemName;
            category = itemCategory;
            socketType = targetSocketType;
            holdOffset = carryOffset;
            holdEulerOffset = carryEuler;
            throwForce = throwImpulse;
            heldScaleMultiplier = heldScale;
            enablePendulumSway = pendulumSway;
            visualRoot = visual;
            childSockets = children;
            glowables = glows;
            rb = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
        }

        private void Awake()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            if (colliders == null || colliders.Length == 0)
                colliders = GetComponentsInChildren<Collider>(true);
            _initialTriggerStates = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                    _initialTriggerStates[i] = colliders[i].isTrigger;
            }
            if (visualRoot != null)
                _visualBaseLocalRot = visualRoot.localRotation;

            _presentSettler = GetComponent<PresentSettler>();
            _swayPhase = Random.Range(0f, Mathf.PI * 2f);
            SetChildSocketsAvailable(false);
        }

        private void OnEnable()
        {
            _tracker = FindAnyObjectByType<TreeStateTracker>();
            if (_tracker != null)
                _tracker.OnTreeBumped += HandleTreeBumped;
        }

        private void OnDisable()
        {
            if (_tracker != null)
                _tracker.OnTreeBumped -= HandleTreeBumped;
        }

        private void HandleTreeBumped(float intensity)
        {
            if (State == ItemState.Attached)
                _swayKick = Mathf.Max(_swayKick, intensity);
        }

        public void BeginHold(Transform holder)
        {
            if (State == ItemState.Attached && _currentSocket != null)
            {
                _currentSocket.Detach();
                _currentSocket = null;
            }

            PopAttachedChildren();
            SetChildSocketsAvailable(false);

            if (_presentSettler != null)
                _presentSettler.ResetSettle();

            SetGlowState(false);

            State = ItemState.Held;
            transform.SetParent(holder, true);
            transform.localScale = Vector3.one * heldScaleMultiplier;

            rb.isKinematic = true;
            SetCollidersTrigger(true);

            if (visualRoot != null)
                visualRoot.localRotation = _visualBaseLocalRot;
        }

        public void AttachTo(AttachSocket socket)
        {
            if (socket == null)
                return;

            State = ItemState.Attached;
            _currentSocket = socket;

            transform.SetParent(socket.AttachPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            rb.isKinematic = true;
            SetCollidersTrigger(true);

            socket.Attach(this);
            SetChildSocketsAvailable(true);

            _wobbleTimer = 0.65f;
            _swayKick = 0.85f;

            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();

            if (_tracker != null && (_tracker.IsFinaleActive || _tracker.HasFinaleCompleted))
                SetGlowState(true);
        }

        public void ReleaseLoose(Vector3 velocity, Vector3 angularVelocity)
        {
            if (_currentSocket != null)
            {
                _currentSocket.Detach();
                _currentSocket = null;
            }

            State = ItemState.Loose;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;

            if (_presentSettler != null)
                _presentSettler.ResetSettle();

            SetGlowState(false);
            RestoreCollidersTrigger();
            rb.isKinematic = false;
            rb.WakeUp();
            rb.linearVelocity = velocity;
            rb.angularVelocity = angularVelocity;

            if (visualRoot != null)
                visualRoot.localRotation = _visualBaseLocalRot;
        }

        public void ForcePopLoose()
        {
            Vector3 popVel = new Vector3(Random.Range(-1.4f, 1.4f), 2.2f, Random.Range(-1.4f, 1.4f));
            ReleaseLoose(popVel, Random.insideUnitSphere * 3f);
        }

        private void PopAttachedChildren()
        {
            if (childSockets == null)
                return;

            for (int i = 0; i < childSockets.Length; i++)
            {
                if (childSockets[i] != null && childSockets[i].Occupant != null)
                {
                    GrabbableItem child = childSockets[i].Occupant;
                    child.ForcePopLoose();
                }
            }
        }

        private void SetChildSocketsAvailable(bool available)
        {
            if (childSockets == null)
                return;

            for (int i = 0; i < childSockets.Length; i++)
            {
                if (childSockets[i] != null)
                    childSockets[i].SetAvailable(available);
            }
        }

        private void SetCollidersTrigger(bool isTrigger)
        {
            if (colliders == null)
                return;

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                    colliders[i].isTrigger = isTrigger;
            }
        }

        private void RestoreCollidersTrigger()
        {
            if (colliders == null)
                return;

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                    colliders[i].isTrigger = _initialTriggerStates != null && i < _initialTriggerStates.Length && _initialTriggerStates[i];
            }
        }

        private void SetGlowState(bool on)
        {
            if (glowables == null)
                return;

            for (int i = 0; i < glowables.Length; i++)
            {
                if (glowables[i] != null)
                    glowables[i].SetGlow(on ? 1f : 0f);
            }
        }

        private void Update()
        {
            if (State != ItemState.Attached || visualRoot == null)
                return;

            float pitchOffset = 0f;
            float rollOffset = 0f;

            if (_wobbleTimer > 0f)
            {
                _wobbleTimer = Mathf.Max(0f, _wobbleTimer - Time.deltaTime);
                float t = _wobbleTimer / 0.65f;
                float amp = wobbleDegrees * t * t;
                pitchOffset += Mathf.Sin((1f - t) * 26f) * amp;
                rollOffset += Mathf.Cos((1f - t) * 20f) * amp * 0.5f;
            }

            if (enablePendulumSway)
            {
                _swayKick = Mathf.MoveTowards(_swayKick, 0f, Time.deltaTime * 0.45f);
                float swayAmp = 2.8f + _swayKick * 14f;
                float time = Time.time * (2.6f + _swayKick * 1.4f) + _swayPhase;
                rollOffset += Mathf.Sin(time) * swayAmp;
                pitchOffset += Mathf.Cos(time * 0.77f) * swayAmp * 0.45f;
            }

            visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(pitchOffset, 0f, rollOffset);
        }

        private void FixedUpdate()
        {
            if (State == ItemState.Loose && transform.position.y < -4f)
            {
                transform.position = new Vector3(2.5f, 1.5f, 2.5f);
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
