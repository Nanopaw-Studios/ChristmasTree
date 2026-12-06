using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// Physics-driven cable lift controller. Moves the suspended basket via a winch spring-damper
    /// along its vertical cable path while incorporating physical player weight and travel limits.
    /// </summary>
    public class CableLiftController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody basketRigidbody;
        [SerializeField] private Transform overheadAnchor;
        [SerializeField] private Transform basketAttachPoint;
        [SerializeField] private LiftRopeSimulation ropeSimulation;

        [Header("Travel Limits (World Y of Basket Root)")]
        [SerializeField] private float minHeight = 0.05f;
        [SerializeField] private float maxHeight = 32.5f;
        [SerializeField] private bool autoMaxHeightFromAnchor = true;
        [SerializeField] private float topClearanceFromAnchor = 4.0f;

        [Header("Winch Motion")]
        [SerializeField] private float moveSpeed = 3.2f;
        [SerializeField] private float acceleration = 5.5f;
        [SerializeField] private float deceleration = 7.5f;

        [Header("Physics & Weight")]
        [SerializeField] private float basketMass = 260f;
        [SerializeField] private float playerMassContribution = 65f;
        [SerializeField] private float suspensionStiffness = 18000f;
        [SerializeField] private float suspensionDamping = 3400f;
        [SerializeField] private float horizontalCenterStiffness = 1800f;
        [SerializeField] private float horizontalCenterDamping = 480f;

        [Header("Rotation & Sway Physics")]
        [SerializeField] private Vector3 basketCenterOfMass = new Vector3(0f, 0.45f, 0f);
        [SerializeField] private float maxAngularVelocity = 2.6f;
        [SerializeField] private float uprightStiffness = 1400f;
        [SerializeField] private float uprightDamping = 380f;
        [SerializeField] private float maxSafeTiltDegrees = 20f;
        [SerializeField] private float excessiveTiltBoost = 0.35f;
        [SerializeField] private float yawRestoringStiffness = 18f;
        [SerializeField] private float yawDamping = 55f;
        [SerializeField] private float occupantTiltTorque = 280f;
        [SerializeField] private float winchTwistTorque = 65f;

        private readonly HashSet<int> _upHolders = new HashSet<int>();
        private readonly HashSet<int> _downHolders = new HashSet<int>();

        private Vector3 _baseAnchorXZ;
        private float _restYaw;
        private float _targetHeight;
        private float _currentWinchSpeed;
        private int _occupantCount;
        private Vector3 _occupantLocalOffset;
        private Vector3 _networkTargetPosition;
        private Quaternion _networkTargetRotation = Quaternion.identity;
        private float _networkVelocityY;
        private bool _hasNetworkState;

        public bool IsNetworkClientProxy { get; set; }
        public float MinHeight => minHeight;
        public float MaxHeight
        {
            get
            {
                if (overheadAnchor == null)
                    return maxHeight;
                float anchorLimit = Mathf.Max(minHeight + 1f, overheadAnchor.position.y - topClearanceFromAnchor);
                return autoMaxHeightFromAnchor ? anchorLimit : Mathf.Min(maxHeight, anchorLimit);
            }
        }
        public Vector3 CurrentPosition => basketRigidbody != null ? basketRigidbody.position : transform.position;
        public Quaternion CurrentRotation => basketRigidbody != null ? basketRigidbody.rotation : transform.rotation;
        public float CurrentHeight => basketRigidbody != null ? basketRigidbody.position.y : transform.position.y;
        public float TargetHeight => _targetHeight;
        public float CurrentVelocityY => _currentWinchSpeed;
        public int OccupantCount => _occupantCount;
        public float TotalSuspendedMass => basketMass + _occupantCount * playerMassContribution;

        public int ActiveCommandDirection
        {
            get
            {
                bool up = _upHolders.Count > 0;
                bool down = _downHolders.Count > 0;
                if (up == down)
                    return 0;
                return up ? 1 : -1;
            }
        }

        public void Configure(
            Rigidbody rb,
            Transform anchor,
            Transform attachPoint,
            LiftRopeSimulation rope,
            float minY,
            float maxY)
        {
            basketRigidbody = rb;
            overheadAnchor = anchor;
            basketAttachPoint = attachPoint;
            ropeSimulation = rope;
            minHeight = minY;
            maxHeight = Mathf.Max(minY + 1f, maxY);
            _targetHeight = Mathf.Clamp(transform.position.y, minHeight, maxHeight);
            _baseAnchorXZ = new Vector3(transform.position.x, 0f, transform.position.z);
        }

        public void SetControlActive(int sourceId, int direction, bool active)
        {
            if (direction > 0)
            {
                if (active) _upHolders.Add(sourceId);
                else _upHolders.Remove(sourceId);
            }
            else if (direction < 0)
            {
                if (active) _downHolders.Add(sourceId);
                else _downHolders.Remove(sourceId);
            }
        }

        public void ClearAllControls()
        {
            _upHolders.Clear();
            _downHolders.Clear();
        }

        public void SetOccupantCount(int count)
        {
            SetOccupantLoad(count, Vector3.zero);
        }

        public void SetOccupantLoad(int count, Vector3 localOffset)
        {
            _occupantCount = Mathf.Max(0, count);
            _occupantLocalOffset = _occupantCount > 0 ? localOffset : Vector3.zero;
            if (basketRigidbody != null && !IsNetworkClientProxy)
                basketRigidbody.mass = TotalSuspendedMass;
        }

        public void ApplyNetworkClientState(float syncedHeight, float syncedVelY, int syncedOccupants)
        {
            float anchorX = overheadAnchor != null ? overheadAnchor.position.x : _baseAnchorXZ.x;
            float anchorZ = overheadAnchor != null ? overheadAnchor.position.z : _baseAnchorXZ.z;
            ApplyNetworkClientState(new Vector3(anchorX, syncedHeight, anchorZ), Quaternion.identity, syncedVelY, syncedOccupants);
        }

        public void ApplyNetworkClientState(Vector3 syncedPos, Quaternion syncedRot, float syncedVelY, int syncedOccupants)
        {
            syncedPos.y = Mathf.Clamp(syncedPos.y, minHeight - 0.5f, maxHeight + 0.5f);
            _networkTargetPosition = syncedPos;
            _networkTargetRotation = syncedRot;
            _networkVelocityY = syncedVelY;
            _occupantCount = Mathf.Max(0, syncedOccupants);
            _hasNetworkState = true;
        }

        private void Awake()
        {
            if (basketRigidbody == null)
                basketRigidbody = GetComponent<Rigidbody>();
            if (ropeSimulation == null)
                ropeSimulation = GetComponentInChildren<LiftRopeSimulation>();

            _baseAnchorXZ = new Vector3(transform.position.x, 0f, transform.position.z);
            _restYaw = transform.eulerAngles.y;
            _targetHeight = Mathf.Clamp(transform.position.y, minHeight, maxHeight);
            _networkTargetPosition = transform.position;
            _networkTargetRotation = transform.rotation;

            if (basketRigidbody != null)
            {
                basketRigidbody.mass = TotalSuspendedMass;
                basketRigidbody.centerOfMass = basketCenterOfMass;
                basketRigidbody.angularDamping = 0.6f;
                basketRigidbody.maxAngularVelocity = maxAngularVelocity;
                basketRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                basketRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                basketRigidbody.constraints = RigidbodyConstraints.None;
            }
        }

        private void FixedUpdate()
        {
            if (basketRigidbody == null)
                return;

            if (IsNetworkClientProxy)
            {
                StepClientProxy();
                return;
            }

            StepAuthoritativeWinch();
        }

        private void StepAuthoritativeWinch()
        {
            float effectiveMaxHeight = MaxHeight;
            int cmd = ActiveCommandDirection;

            // Stop smoothly at travel limits
            if ((cmd > 0 && _targetHeight >= effectiveMaxHeight) || (cmd < 0 && _targetHeight <= minHeight))
                cmd = 0;

            float prevWinchSpeed = _currentWinchSpeed;
            float desiredSpeed = cmd * moveSpeed;
            float rate = Mathf.Abs(desiredSpeed) > Mathf.Abs(_currentWinchSpeed) ? acceleration : deceleration;
            _currentWinchSpeed = Mathf.MoveTowards(_currentWinchSpeed, desiredSpeed, rate * Time.fixedDeltaTime);
            float winchAccel = (_currentWinchSpeed - prevWinchSpeed) / Time.fixedDeltaTime;

            float prevTarget = _targetHeight;
            _targetHeight = Mathf.Clamp(_targetHeight + _currentWinchSpeed * Time.fixedDeltaTime, minHeight, effectiveMaxHeight);
            if (Mathf.Approximately(_targetHeight, prevTarget) && cmd == 0)
                _currentWinchSpeed = 0f;

            // Compensate gravity for the base basket mass so empty basket rests cleanly at _targetHeight,
            // while additional occupant mass produces a natural physical dip in the suspension spring.
            float totalMass = TotalSuspendedMass;
            basketRigidbody.mass = totalMass;

            Vector3 pos = basketRigidbody.position;
            Vector3 vel = basketRigidbody.linearVelocity;

            float heightError = _targetHeight - pos.y;
            float baseEquilibriumForce = basketMass * Mathf.Abs(Physics.gravity.y);
            float verticalSpringForce = heightError * suspensionStiffness - vel.y * suspensionDamping + baseEquilibriumForce;

            // Suspend from the top cable attach point so lateral swing creates natural pendulum tilt
            Vector3 attachPos = basketAttachPoint != null ? basketAttachPoint.position : basketRigidbody.worldCenterOfMass;
            Vector3 attachVel = basketRigidbody.GetPointVelocity(attachPos);
            float anchorX = overheadAnchor != null ? overheadAnchor.position.x : _baseAnchorXZ.x;
            float anchorZ = overheadAnchor != null ? overheadAnchor.position.z : _baseAnchorXZ.z;
            float forceX = (anchorX - attachPos.x) * horizontalCenterStiffness - attachVel.x * horizontalCenterDamping;
            float forceZ = (anchorZ - attachPos.z) * horizontalCenterStiffness - attachVel.z * horizontalCenterDamping;

            basketRigidbody.AddForceAtPosition(new Vector3(forceX, verticalSpringForce, forceZ), attachPos, ForceMode.Force);

            // Upright self-righting torque (pitch & roll) with progressive stiffening past maxSafeTiltDegrees
            Vector3 tiltAxis = Vector3.Cross(transform.up, Vector3.up);
            float tiltAngle = Vector3.Angle(transform.up, Vector3.up);
            float stiffnessMult = tiltAngle > maxSafeTiltDegrees ? 1f + (tiltAngle - maxSafeTiltDegrees) * excessiveTiltBoost : 1f;
            float groundDampingMult = pos.y <= minHeight + 0.12f ? 1.5f : 1f;

            Vector3 angVel = basketRigidbody.angularVelocity;
            Vector3 tiltAngVel = new Vector3(angVel.x, 0f, angVel.z);
            Vector3 uprightTorque = tiltAxis * (uprightStiffness * stiffnessMult) - tiltAngVel * (uprightDamping * groundDampingMult);
            basketRigidbody.AddTorque(uprightTorque, ForceMode.Force);

            // Playful gentle yaw restoring spring + cable-twist kick on winch acceleration/deceleration
            float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, _restYaw);
            float yawTorque = yawDelta * Mathf.Deg2Rad * yawRestoringStiffness - angVel.y * yawDamping;
            if (Mathf.Abs(winchAccel) > 0.25f)
                yawTorque += Mathf.Clamp(winchAccel, -6f, 6f) * (winchTwistTorque / 6f);
            basketRigidbody.AddTorque(Vector3.up * yawTorque, ForceMode.Force);

            // Off-center occupant weight leans the basket toward where players stand
            if (_occupantCount > 0 && _occupantLocalOffset.sqrMagnitude > 0.0001f)
            {
                Vector3 worldOffset = transform.TransformDirection(new Vector3(_occupantLocalOffset.x, 0f, _occupantLocalOffset.z));
                basketRigidbody.AddTorque(Vector3.Cross(worldOffset, Vector3.down) * occupantTiltTorque, ForceMode.Force);
            }

            if (ropeSimulation != null)
                ropeSimulation.SetLoadState(totalMass, basketMass, vel.y);
        }

        private void StepClientProxy()
        {
            if (!_hasNetworkState)
                return;

            basketRigidbody.isKinematic = true;
            float t = Mathf.Clamp01(Time.fixedDeltaTime * 16f);
            basketRigidbody.MovePosition(Vector3.Lerp(basketRigidbody.position, _networkTargetPosition, t));
            basketRigidbody.MoveRotation(Quaternion.Slerp(basketRigidbody.rotation, _networkTargetRotation, t));

            if (ropeSimulation != null)
                ropeSimulation.SetLoadState(TotalSuspendedMass, basketMass, _networkVelocityY);
        }
    }
}
