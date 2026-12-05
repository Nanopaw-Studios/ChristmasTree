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
        private Collider[] _ignoredPlayerColliders;
        private float _baseLinearDamping;
        private float _baseAngularDamping;

        private float _wobbleTimer;
        private float _swayKick;
        private float _swayPhase;
        private Quaternion _visualBaseLocalRot = Quaternion.identity;
        private Bounds _localBounds = new Bounds(Vector3.zero, Vector3.one * 0.5f);

        public string DisplayName => displayName;
        public ItemCategory Category => category;
        public SocketType SocketType => socketType;
        public Vector3 HoldOffset => holdOffset;
        public Vector3 HoldEulerOffset => holdEulerOffset;
        public float ThrowForce => throwForce;
        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public ItemState State { get; private set; } = ItemState.Loose;
        public AttachSocket CurrentSocket => _currentSocket;
        public float BoundingRadius => Mathf.Max(0.25f, _localBounds.extents.magnitude);
        public float BottomExtent => Mathf.Max(0.15f, -_localBounds.min.y);

        public Vector3 GetSmartHoldOffset(float userDistanceAdjust)
        {
            if (category == ItemCategory.Branch)
                return new Vector3(0.65f, -0.45f, Mathf.Max(0.8f, 1.35f + userDistanceAdjust));

            float clearZ = Mathf.Clamp(Mathf.Max(_localBounds.extents.z, BoundingRadius * 0.72f) + 1.15f, 1.35f, 5.2f) + userDistanceAdjust;
            float clearY = -Mathf.Clamp(_localBounds.extents.y * 0.45f, 0.22f, 1.15f);
            return new Vector3(holdOffset.x * 0.65f, clearY, Mathf.Max(0.85f, clearZ));
        }

        public Vector3 GetSmartHoldEuler()
        {
            if (category == ItemCategory.Branch)
                return new Vector3(-12f, 6f, 0f);
            return holdEulerOffset;
        }

        public Vector3 GetGripWorldPosition(Vector3 handOriginWorld)
        {
            if (category == ItemCategory.Branch)
                return transform.TransformPoint(new Vector3(0f, 0f, 0.65f));

            if (colliders != null)
            {
                Vector3 bestPoint = transform.position;
                float bestDistSq = float.MaxValue;
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] == null || !colliders[i].enabled)
                        continue;
                    Vector3 p = colliders[i].ClosestPoint(handOriginWorld);
                    float dSq = (p - handOriginWorld).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestPoint = p;
                    }
                }
                return bestPoint;
            }
            return transform.position;
        }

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
            if (rb != null)
            {
                _baseLinearDamping = rb.linearDamping;
                _baseAngularDamping = rb.angularDamping;
            }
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
            ComputeLocalBounds();
            SetChildSocketsAvailable(false);
        }

        private void ComputeLocalBounds()
        {
            var meshFilters = GetComponentsInChildren<MeshFilter>(true);
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            Matrix4x4 invRoot = transform.worldToLocalMatrix;

            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null)
                    continue;
                if (mf.GetComponentInParent<AttachSocket>() != null && mf.gameObject.name.Contains("Indicator"))
                    continue;

                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 localMat = invRoot * mf.transform.localToWorldMatrix;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(sx, sy, sz));
                    Vector3 localPt = localMat.MultiplyPoint3x4(corner);
                    if (!hasBounds)
                    {
                        b = new Bounds(localPt, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        b.Encapsulate(localPt);
                    }
                }
            }

            if (hasBounds)
                _localBounds = b;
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

        public void BeginHold(Transform holder, Collider[] playerColliders = null)
        {
            if (State == ItemState.Attached)
            {
                if (_currentSocket != null)
                {
                    _currentSocket.Detach();
                    _currentSocket = null;
                }
                else
                {
                    if (_tracker == null)
                        _tracker = FindAnyObjectByType<TreeStateTracker>();
                    if (_tracker != null)
                        _tracker.UnregisterFreeAttachment(this);
                }
            }

            PopAttachedChildren();
            SetChildSocketsAvailable(false);

            if (_presentSettler != null)
                _presentSettler.ResetSettle();

            SetGlowState(false);
            RestoreCollidersTrigger();

            State = ItemState.Held;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;

            SetIgnorePlayerCollisions(playerColliders, true);

            rb.isKinematic = false;
            rb.useGravity = false;
            rb.linearDamping = 6f;
            rb.angularDamping = 6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.WakeUp();

            if (visualRoot != null)
                visualRoot.localRotation = _visualBaseLocalRot;
        }

        public void DrivePhysicalHold(Vector3 targetWorldPos, Quaternion targetWorldRot)
        {
            if (State != ItemState.Held || rb == null)
                return;

            float sizeFactor = Mathf.Clamp(1.0f / (1.0f + BoundingRadius * 0.14f), 0.35f, 1.0f);
            Vector3 delta = targetWorldPos - rb.position;
            rb.linearVelocity = Vector3.ClampMagnitude(delta * (18f * sizeFactor), 22f);

            Quaternion rotDelta = targetWorldRot * Quaternion.Inverse(rb.rotation);
            rotDelta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            if (Mathf.Abs(angle) > 0.4f && axis.sqrMagnitude > 0.0001f)
                rb.angularVelocity = Vector3.ClampMagnitude(axis.normalized * (angle * Mathf.Deg2Rad * 14f * sizeFactor), 18f);
            else
                rb.angularVelocity *= 0.3f;
        }

        public void AttachTo(AttachSocket socket)
        {
            if (socket == null)
                return;

            SetIgnorePlayerCollisions(_ignoredPlayerColliders, false);

            State = ItemState.Attached;
            _currentSocket = socket;

            transform.SetParent(socket.AttachPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            rb.isKinematic = true;
            rb.useGravity = true;
            rb.linearDamping = _baseLinearDamping;
            rb.angularDamping = _baseAngularDamping;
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

        public void AttachFreeToSurface(Transform surfaceParent, Vector3 worldPos, Quaternion worldRot)
        {
            SetIgnorePlayerCollisions(_ignoredPlayerColliders, false);

            State = ItemState.Attached;
            _currentSocket = null;

            if (surfaceParent != null && GetComponent<FairyLightSpool>() != null)
            {
                Vector3 ps = surfaceParent.lossyScale;
                if (Mathf.Abs(ps.x - 1f) > 0.01f || Mathf.Abs(ps.y - 1f) > 0.01f || Mathf.Abs(ps.z - 1f) > 0.01f)
                    surfaceParent = null;
            }

            transform.SetParent(surfaceParent, true);
            transform.position = worldPos;
            transform.rotation = worldRot;
            transform.localScale = Vector3.one;

            rb.isKinematic = true;
            rb.useGravity = true;
            rb.linearDamping = _baseLinearDamping;
            rb.angularDamping = _baseAngularDamping;
            SetCollidersTrigger(true);

            SetChildSocketsAvailable(true);

            _wobbleTimer = 0.65f;
            _swayKick = 0.85f;

            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();

            if (_tracker != null)
            {
                _tracker.RegisterFreeAttachment(this);
                if (_tracker.IsFinaleActive || _tracker.HasFinaleCompleted)
                    SetGlowState(true);
            }
        }

        public void ReleaseLoose(Vector3 velocity, Vector3 angularVelocity)
        {
            if (_currentSocket != null)
            {
                _currentSocket.Detach();
                _currentSocket = null;
            }
            else if (State == ItemState.Attached)
            {
                if (_tracker == null)
                    _tracker = FindAnyObjectByType<TreeStateTracker>();
                if (_tracker != null)
                    _tracker.UnregisterFreeAttachment(this);
            }

            State = ItemState.Loose;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;

            if (_presentSettler != null)
                _presentSettler.ResetSettle();

            SetIgnorePlayerCollisions(_ignoredPlayerColliders, false);
            SetGlowState(false);
            RestoreCollidersTrigger();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearDamping = _baseLinearDamping;
            rb.angularDamping = _baseAngularDamping;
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

        private void SetIgnorePlayerCollisions(Collider[] playerCols, bool ignore)
        {
            if (ignore)
                _ignoredPlayerColliders = playerCols;

            Collider[] targetCols = ignore ? playerCols : _ignoredPlayerColliders;
            if (targetCols == null || colliders == null)
                return;

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == null)
                    continue;
                for (int j = 0; j < targetCols.Length; j++)
                {
                    if (targetCols[j] != null)
                        Physics.IgnoreCollision(colliders[i], targetCols[j], ignore);
                }
            }

            if (!ignore)
                _ignoredPlayerColliders = null;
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
