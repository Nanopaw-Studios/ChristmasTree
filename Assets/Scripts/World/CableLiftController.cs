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
        [SerializeField] private float horizontalCenterStiffness = 4500f;
        [SerializeField] private float horizontalCenterDamping = 900f;

        private readonly HashSet<int> _upHolders = new HashSet<int>();
        private readonly HashSet<int> _downHolders = new HashSet<int>();

        private Vector3 _baseAnchorXZ;
        private float _targetHeight;
        private float _currentWinchSpeed;
        private int _occupantCount;
        private float _networkTargetHeight;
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
            _occupantCount = Mathf.Max(0, count);
            if (basketRigidbody != null && !IsNetworkClientProxy)
                basketRigidbody.mass = TotalSuspendedMass;
        }

        public void ApplyNetworkClientState(float syncedHeight, float syncedVelY, int syncedOccupants)
        {
            _networkTargetHeight = Mathf.Clamp(syncedHeight, minHeight - 0.5f, maxHeight + 0.5f);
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
            _targetHeight = Mathf.Clamp(transform.position.y, minHeight, maxHeight);

            if (basketRigidbody != null)
            {
                basketRigidbody.mass = TotalSuspendedMass;
                basketRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                basketRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                basketRigidbody.constraints =
                    RigidbodyConstraints.FreezeRotationX |
                    RigidbodyConstraints.FreezeRotationY |
                    RigidbodyConstraints.FreezeRotationZ;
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

            float desiredSpeed = cmd * moveSpeed;
            float rate = Mathf.Abs(desiredSpeed) > Mathf.Abs(_currentWinchSpeed) ? acceleration : deceleration;
            _currentWinchSpeed = Mathf.MoveTowards(_currentWinchSpeed, desiredSpeed, rate * Time.fixedDeltaTime);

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

            // Keep basket aligned directly beneath the overhead cable anchor with gentle lateral compliance
            float anchorX = overheadAnchor != null ? overheadAnchor.position.x : _baseAnchorXZ.x;
            float anchorZ = overheadAnchor != null ? overheadAnchor.position.z : _baseAnchorXZ.z;
            float forceX = (anchorX - pos.x) * horizontalCenterStiffness - vel.x * horizontalCenterDamping;
            float forceZ = (anchorZ - pos.z) * horizontalCenterStiffness - vel.z * horizontalCenterDamping;

            basketRigidbody.AddForce(new Vector3(forceX, verticalSpringForce, forceZ), ForceMode.Force);

            if (ropeSimulation != null)
                ropeSimulation.SetLoadState(totalMass, basketMass, vel.y);
        }

        private void StepClientProxy()
        {
            if (!_hasNetworkState)
                return;

            basketRigidbody.isKinematic = true;
            Vector3 pos = basketRigidbody.position;
            float anchorX = overheadAnchor != null ? overheadAnchor.position.x : _baseAnchorXZ.x;
            float anchorZ = overheadAnchor != null ? overheadAnchor.position.z : _baseAnchorXZ.z;
            float nextY = Mathf.Lerp(pos.y, _networkTargetHeight, Time.fixedDeltaTime * 16f);
            basketRigidbody.MovePosition(new Vector3(anchorX, nextY, anchorZ));

            if (ropeSimulation != null)
                ropeSimulation.SetLoadState(TotalSuspendedMass, basketMass, _networkVelocityY);
        }
    }
}
