using System.Collections;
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
        private float _baseMass = 1f;
        private Coroutine _scaleRoutine;
        private static PhysicsMaterial _branchGlidePhysMat;

        private float _wobbleTimer;
        private float _swayAngleX;
        private float _swayAngleZ;
        private float _swayVelX;
        private float _swayVelZ;
        private float _ambientPhase;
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
        private float ActiveScaleScalar => Mathf.Max(0.05f, transform.localScale.x);
        public float BoundingRadius => Mathf.Max(0.25f, _localBounds.extents.magnitude * ActiveScaleScalar);
        public float BottomExtent => Mathf.Max(0.12f, -_localBounds.min.y * ActiveScaleScalar);

        public float PortableScaleFactor
        {
            get
            {
                if (category != ItemCategory.Branch)
                    return 1f;
                if (heldScaleMultiplier > 0.01f && heldScaleMultiplier < 0.99f)
                    return heldScaleMultiplier;
                return socketType switch
                {
                    SocketType.BranchSmall => 0.20f,
                    SocketType.BranchMedium => 0.16f,
                    SocketType.BranchLarge => 0.13f,
                    _ => 0.15f
                };
            }
        }

        public Vector3 GetSmartHoldOffset(float userDistanceAdjust)
        {
            if (category == ItemCategory.Branch)
                return new Vector3(0.52f, -0.30f, Mathf.Max(0.45f, 0.88f + userDistanceAdjust));

            float clearZ = Mathf.Clamp(Mathf.Max(_localBounds.extents.z, BoundingRadius * 0.72f) + 1.15f, 1.35f, 5.2f) + userDistanceAdjust;
            float clearY = -Mathf.Clamp(_localBounds.extents.y * 0.45f, 0.22f, 1.15f);
            return new Vector3(holdOffset.x * 0.65f, clearY, Mathf.Max(0.85f, clearZ));
        }

        public Vector3 GetSmartHoldEuler()
        {
            if (category == ItemCategory.Branch)
                return new Vector3(-16f, 34f, -10f);
            return holdEulerOffset;
        }

        public Vector3 GetGripWorldPosition(Vector3 handOriginWorld)
        {
            if (category == ItemCategory.Branch)
                return transform.TransformPoint(new Vector3(0f, 0f, Mathf.Max(0.5f, _localBounds.max.z * 0.25f)));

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
                _baseMass = rb.mass;
            }
            if (colliders == null || colliders.Length == 0 || category == ItemCategory.Branch)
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
            _ambientPhase = Random.Range(0f, Mathf.PI * 2f);
            ComputeLocalBounds();
            if (category == ItemCategory.Branch)
            {
                ApplyBranchGlidePhysicsMaterial();
                ApplyPortableBranchScale(false);
                ApplyBranchPhysicsBody(false);
            }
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
            if (_scaleRoutine != null)
            {
                StopCoroutine(_scaleRoutine);
                _scaleRoutine = null;
                transform.localScale = State == ItemState.Attached ? Vector3.one : Vector3.one * PortableScaleFactor;
            }
        }

        private void HandleTreeBumped(float intensity)
        {
            if (State == ItemState.Attached && enablePendulumSway)
                ApplyPendulumImpulse(intensity);
        }

        private void ApplyPendulumImpulse(float intensity)
        {
            float clamped = Mathf.Clamp01(intensity);
            float dirZ = Random.value > 0.5f ? 1f : -1f;
            float dirX = Random.value > 0.5f ? 1f : -1f;
            _swayVelZ = Mathf.Clamp(_swayVelZ + dirZ * clamped * 55f, -90f, 90f);
            _swayVelX = Mathf.Clamp(_swayVelX + dirX * clamped * 28f, -55f, 55f);
        }

        private void ResetSwayState()
        {
            _wobbleTimer = 0f;
            _swayAngleX = 0f;
            _swayAngleZ = 0f;
            _swayVelX = 0f;
            _swayVelZ = 0f;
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

            bool wasAttached = State == ItemState.Attached;
            State = ItemState.Held;
            transform.SetParent(null, true);
            ApplyPortableBranchScale(wasAttached);

            SetIgnorePlayerCollisions(playerColliders, true);

            rb.isKinematic = false;
            rb.useGravity = false;
            rb.linearDamping = 6f;
            rb.angularDamping = 6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            ApplyBranchPhysicsBody(false);
            rb.WakeUp();

            if (visualRoot != null)
                visualRoot.localRotation = _visualBaseLocalRot;
            ResetSwayState();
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

            Vector3 preScale = transform.localScale;
            State = ItemState.Attached;
            _currentSocket = socket;

            transform.SetParent(socket.AttachPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            socket.Attach(this);
            CompleteAttachment(preScale);
        }

        public void AttachFreeToSurface(Transform surfaceParent, Vector3 worldPos, Quaternion worldRot)
        {
            Vector3 preScale = transform.localScale;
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

            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();
            if (_tracker != null)
                _tracker.RegisterFreeAttachment(this);

            CompleteAttachment(preScale);
        }

        private void CompleteAttachment(Vector3 preScale)
        {
            SetIgnorePlayerCollisions(_ignoredPlayerColliders, false);
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.isKinematic = true;
            rb.useGravity = true;
            rb.mass = _baseMass;
            rb.linearDamping = _baseLinearDamping;
            rb.angularDamping = _baseAngularDamping;
            SetCollidersTrigger(true);
            SetChildSocketsAvailable(true);

            if (preScale.x < 0.95f)
                StartScaleTransition(preScale, Vector3.one, 0.36f, true);
            else
                transform.localScale = Vector3.one;

            if (enablePendulumSway)
            {
                _wobbleTimer = 0f;
                ApplyPendulumImpulse(0.75f);
            }
            else
            {
                _wobbleTimer = 0.65f;
            }

            if (_tracker == null)
                _tracker = FindAnyObjectByType<TreeStateTracker>();

            if (_tracker != null && (_tracker.IsFinaleActive || _tracker.HasFinaleCompleted))
                SetGlowState(true);
        }

        public void ReleaseLooseAtPose(Vector3 worldPos, Quaternion worldRot)
        {
            transform.SetPositionAndRotation(worldPos, worldRot);
            ReleaseLoose(Vector3.zero, Vector3.zero);
            if (rb != null)
            {
                rb.position = worldPos;
                rb.rotation = worldRot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        public void ReleaseLoose(Vector3 velocity, Vector3 angularVelocity)
        {
            bool wasAttached = State == ItemState.Attached;
            if (_currentSocket != null)
            {
                _currentSocket.Detach();
                _currentSocket = null;
            }
            else if (wasAttached)
            {
                if (_tracker == null)
                    _tracker = FindAnyObjectByType<TreeStateTracker>();
                if (_tracker != null)
                    _tracker.UnregisterFreeAttachment(this);
            }

            State = ItemState.Loose;
            transform.SetParent(null, true);
            ApplyPortableBranchScale(wasAttached);

            if (TryGetComponent<FairyLightSpool>(out FairyLightSpool spool))
                spool.OnDetachedToLoose();

            if (_presentSettler != null)
                _presentSettler.ResetSettle();

            SetIgnorePlayerCollisions(_ignoredPlayerColliders, false);
            SetGlowState(false);
            RestoreCollidersTrigger();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearDamping = _baseLinearDamping;
            rb.angularDamping = _baseAngularDamping;
            ApplyBranchPhysicsBody(false);
            rb.WakeUp();
            rb.linearVelocity = velocity;
            rb.angularVelocity = angularVelocity;

            if (visualRoot != null)
                visualRoot.localRotation = _visualBaseLocalRot;
            ResetSwayState();
        }

        private void ApplyBranchGlidePhysicsMaterial()
        {
            if (colliders == null)
                return;

            if (_branchGlidePhysMat == null)
            {
                _branchGlidePhysMat = new PhysicsMaterial("BranchGlidePhysMat")
                {
                    dynamicFriction = 0.14f,
                    staticFriction = 0.14f,
                    bounciness = 0.08f,
                    frictionCombine = PhysicsMaterialCombine.Average,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                    colliders[i].sharedMaterial = _branchGlidePhysMat;
            }
        }

        private void ApplyBranchPhysicsBody(bool attached)
        {
            if (rb == null || category != ItemCategory.Branch)
                return;

            if (attached)
            {
                rb.mass = _baseMass;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            else
            {
                rb.mass = Mathf.Clamp(_baseMass * 0.36f, 0.95f, 1.55f);
                if (!rb.isKinematic)
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
        }

        private void ApplyPortableBranchScale(bool animate)
        {
            Vector3 target = Vector3.one * PortableScaleFactor;
            if (animate && category == ItemCategory.Branch && transform.localScale.x > PortableScaleFactor * 1.25f)
                StartScaleTransition(transform.localScale, target, 0.18f, false);
            else
            {
                StopActiveScaleRoutine();
                transform.localScale = target;
            }
        }

        private void StopActiveScaleRoutine()
        {
            if (_scaleRoutine != null)
            {
                StopCoroutine(_scaleRoutine);
                _scaleRoutine = null;
            }
        }

        private void StartScaleTransition(Vector3 fromScale, Vector3 toScale, float duration, bool overshoot)
        {
            StopActiveScaleRoutine();
            if (!gameObject.activeInHierarchy)
            {
                transform.localScale = toScale;
                return;
            }
            _scaleRoutine = StartCoroutine(PlayScaleRoutine(fromScale, toScale, duration, overshoot));
        }

        private IEnumerator PlayScaleRoutine(Vector3 fromScale, Vector3 toScale, float duration, bool overshoot)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                if (overshoot)
                    eased += Mathf.Sin(t * Mathf.PI) * 0.085f * (1f - t);
                transform.localScale = Vector3.LerpUnclamped(fromScale, toScale, eased);
                yield return null;
            }
            transform.localScale = toScale;
            _scaleRoutine = null;
        }

        public void ForcePopLoose()
        {
            Vector3 popVel = new Vector3(Random.Range(-1.4f, 1.4f), 2.2f, Random.Range(-1.4f, 1.4f));
            Vector3 popAng = Random.insideUnitSphere * 3f;
            if (TryGetComponent<ChristmasTree.Networking.NetworkGrabbable>(out var netItem) && netItem.IsSpawned)
                netItem.RequestRelease(popVel, popAng);
            if (State != ItemState.Loose)
                ReleaseLoose(popVel, popAng);
        }

        private void PopAttachedChildren()
        {
            if (childSockets != null)
            {
                for (int i = 0; i < childSockets.Length; i++)
                {
                    if (childSockets[i] != null && childSockets[i].Occupant != null)
                        childSockets[i].Occupant.ForcePopLoose();
                }
            }

            GrabbableItem[] nested = GetComponentsInChildren<GrabbableItem>(true);
            for (int i = 0; i < nested.Length; i++)
            {
                GrabbableItem child = nested[i];
                if (child != null && child != this && child.State == ItemState.Attached)
                    child.ForcePopLoose();
            }

            if (category == ItemCategory.Branch)
            {
                if (_tracker == null)
                    _tracker = FindAnyObjectByType<TreeStateTracker>();
                if (_tracker != null)
                {
                    var anchoredSpools = new System.Collections.Generic.List<GrabbableItem>();
                    foreach (GrabbableItem attached in _tracker.AttachedItems)
                    {
                        if (attached != null && attached != this && attached.TryGetComponent<FairyLightSpool>(out var spool) && spool.IsAnchoredToBranch(this))
                            anchoredSpools.Add(attached);
                    }
                    for (int i = 0; i < anchoredSpools.Count; i++)
                        anchoredSpools[i].ForcePopLoose();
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
                if (colliders[i] == null)
                    continue;
                if (category == ItemCategory.Branch && isTrigger && colliders[i].gameObject.name == "Stem")
                {
                    colliders[i].isTrigger = false;
                    continue;
                }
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
                pitchOffset += Mathf.Sin((1f - t) * 12f) * amp;
                rollOffset += Mathf.Cos((1f - t) * 9.5f) * amp * 0.5f;
            }

            if (enablePendulumSway)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                _ambientPhase += dt * 1.45f;
                float targetZ = Mathf.Sin(_ambientPhase) * 2.2f;
                float targetX = Mathf.Cos(_ambientPhase * 0.73f + 0.8f) * 1.1f;

                const float stiffness = 14f;
                const float damping = 1.6f;

                float accelZ = (targetZ - _swayAngleZ) * stiffness - _swayVelZ * damping;
                float accelX = (targetX - _swayAngleX) * stiffness - _swayVelX * damping;
                _swayVelZ += accelZ * dt;
                _swayVelX += accelX * dt;
                _swayAngleZ = Mathf.Clamp(_swayAngleZ + _swayVelZ * dt, -28f, 28f);
                _swayAngleX = Mathf.Clamp(_swayAngleX + _swayVelX * dt, -28f, 28f);

                rollOffset += _swayAngleZ;
                pitchOffset += _swayAngleX;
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
