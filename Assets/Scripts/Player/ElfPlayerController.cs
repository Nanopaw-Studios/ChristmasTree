using UnityEngine;
using UnityEngine.InputSystem;

namespace ChristmasTree
{
    public class ElfPlayerController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [SerializeField] private ActiveRagdollController activeRagdoll;
        [SerializeField] private PlayerGrabber playerGrabber;
        [SerializeField] private float walkSpeed = 7.2f;
        [SerializeField] private float sprintSpeed = 11.0f;
        [SerializeField] private float jumpHeight = 1.6f;
        [SerializeField] private float extraFallGravity = 18.0f;
        [SerializeField] private float fallRagdollAirborneTime = 2.5f;
        [SerializeField] private float fallRagdollSpeedThreshold = -24.0f;
        [SerializeField] private float ragdollRecoverTime = 1.0f;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float headEyeHeightOffset = 0.22f;
        [SerializeField] private Vector3 firstPersonOffset = new Vector3(0f, 0.04f, 0.16f);
        [SerializeField] private Vector3 thirdPersonOffset = new Vector3(0.45f, 0.45f, -3.2f);
        [SerializeField] private float thirdPersonCamRadius = 0.22f;
        [SerializeField] private float thirdPersonWallPadding = 0.12f;

        [Header("Camera Feel")]
        [SerializeField] private float mouseSmoothing = 18f;
        [SerializeField] private float sprintFovBoost = 5.5f;
        [SerializeField] private float headbobAmplitude = 0.045f;
        [SerializeField] private float headbobFrequency = 9.5f;
        [SerializeField] private float strafeTiltDegrees = 1.1f;

        private float _yaw;
        private float _pitch;
        private float _targetYaw;
        private float _targetPitch;
        private bool _controlsEnabled;
        private float _shakeAmplitude;
        private bool _isCarrying;
        private LadderZone _activeLadder;
        private bool _thirdPerson;

        private Vector2 _moveInput;
        private bool _sprintHeld;
        private bool _jumpQueued;
        private bool _jumpedThisFrame;
        private bool _isGrounded;
        private float _pendingBoostVy;
        private float _jumpGraceUntil;
        private bool _isRagdolled;
        private float _airborneTime;
        private float _fallingTime;
        private float _recoverTimer;
        private float _peakFallSpeed;
        private bool _jumpedForNetwork;
        private float _heldItemRadius;
        private float _baseFov = 60f;
        private Camera _cachedCam;
        private bool _sleepLocked;
        private bool _movementLocked;
        private bool _hasYawClamp;
        private float _yawClampCenter;
        private float _yawClampHalfRange = 180f;
        private Transform _sleepCamTarget;
        private Vector3 _sleepCamWorldPos;
        private float _fatigueSpeedMultiplier = 1f;
        private float _fatigueSwayAmplitude;
        private bool _minigameLocked;
        private float _upgradeSpeedMultiplier = 1f;
        private float _upgradeJumpMultiplier = 1f;
        private bool _wasGrounded = true;
        private float _headbobPhase;
        private int _lastFootstepStep;
        private float _headbobWeight;
        private float _strafeTilt;
        private float _landDip;
        private bool _hasScanTether;
        private Vector3 _scanTetherAnchor;
        private float _scanTetherMaxRadius = 2.8f;
        private float _scanTetherSoftStart = 2.15f;

        public void SetUpgradeSpeedMultiplier(float multiplier) => _upgradeSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 3.0f);
        public void SetUpgradeJumpMultiplier(float multiplier) => _upgradeJumpMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.5f);

        public bool IsSleepLocked => _sleepLocked;
        public bool IsMinigameLocked => _minigameLocked;
        public bool HasScanTether => _hasScanTether;

        public void SetScanMovementLock(bool locked, float maxYawOffset = 180f)
        {
            _movementLocked = locked;
            if (locked)
            {
                _moveInput = Vector2.zero;
                _sprintHeld = false;
                _jumpQueued = false;
                _hasYawClamp = maxYawOffset > 0f;
                _targetYaw = _yaw;
                _yawClampCenter = _targetYaw;
                _yawClampHalfRange = maxYawOffset;
            }
            else
            {
                _hasYawClamp = false;
            }
        }

        public void SetScanTether(bool active, Vector3 anchorWorldPos, float maxRadius = 2.8f)
        {
            _hasScanTether = active;
            if (active)
            {
                _movementLocked = false;
                _hasYawClamp = false;
                _scanTetherAnchor = anchorWorldPos;
                _scanTetherMaxRadius = Mathf.Max(0.75f, maxRadius);
                _scanTetherSoftStart = _scanTetherMaxRadius * 0.76f;
            }
        }

        public void SetHeldItemRadius(float radius) => _heldItemRadius = Mathf.Max(0f, radius);

        public void SetMinigameLocked(bool locked)
        {
            _minigameLocked = locked;
            if (locked)
            {
                _moveInput = Vector2.zero;
                _sprintHeld = false;
                _jumpQueued = false;
                _pendingBoostVy = 0f;
            }
        }

        public void SetFatigueEffects(float speedMultiplier, float swayAmplitude)
        {
            _fatigueSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.35f, 1.25f);
            _fatigueSwayAmplitude = Mathf.Max(0f, swayAmplitude);
        }

        public void SetSleepLocked(bool locked, Transform sleepCamTarget = null, Vector3 sleepCamPos = default)
        {
            _sleepLocked = locked;
            _sleepCamTarget = sleepCamTarget;
            _sleepCamWorldPos = sleepCamPos;
            if (locked)
            {
                _moveInput = Vector2.zero;
                _sprintHeld = false;
                _jumpQueued = false;
                _pendingBoostVy = 0f;
                _activeLadder = null;
                if (activeRagdoll != null)
                    activeRagdoll.SetFirstPersonShadowsOnly(true);
            }
            else
            {
                UpdateRagdollShadowMode();
            }
        }

        public void ForceWakeStandingPose(Vector3 standPos, float wakeYaw)
        {
            _yaw = wakeYaw;
            _pitch = 0f;
            _targetYaw = wakeYaw;
            _targetPitch = 0f;
            _isRagdolled = false;
            _airborneTime = 0f;
            _fallingTime = 0f;
            _recoverTimer = 0f;
            _jumpQueued = false;
            _pendingBoostVy = 0f;
            if (activeRagdoll != null && activeRagdoll.RagdollHips != null)
                activeRagdoll.TeleportStanding(standPos, wakeYaw);
        }

        /// <summary>
        /// Where the elf actually is in the world. The controlled body lives on the ragdoll hips,
        /// so this transform's own position stays wherever the player was spawned.
        /// </summary>
        public Vector3 WorldPosition
        {
            get
            {
                if (activeRagdoll != null && activeRagdoll.RagdollHips != null)
                    return activeRagdoll.RagdollHips.position;
                if (cameraPivot != null)
                    return cameraPivot.position;
                return transform.position;
            }
        }

        public bool IsRemoteProxy { get; set; }
        public bool IsThirdPerson => _thirdPerson;
        public bool IsRagdolled => _isRagdolled;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public bool IsGrounded => _isGrounded;
        public bool IsCarrying => _isCarrying;
        public float NormalizedSpeed
        {
            get
            {
                if (activeRagdoll == null || activeRagdoll.RagdollHips == null)
                    return 0f;
                Vector3 flatVel = activeRagdoll.RagdollHips.linearVelocity;
                flatVel.y = 0f;
                return Mathf.Clamp01(flatVel.magnitude / sprintSpeed);
            }
        }
        public Camera PlayerCamera => cameraTransform != null ? cameraTransform.GetComponent<Camera>() : null;
        public AudioListener PlayerAudioListener => cameraTransform != null ? cameraTransform.GetComponent<AudioListener>() : null;

        public bool ConsumeJumpedForNetwork()
        {
            if (!_jumpedForNetwork)
                return false;
            _jumpedForNetwork = false;
            return true;
        }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.04f, 0.6f);
        }

        public float MouseSmoothing
        {
            get => mouseSmoothing;
            set => mouseSmoothing = Mathf.Max(0f, value);
        }

        public bool ControlsEnabled => _controlsEnabled;

        public void Configure(
            Transform camPivot,
            Transform lHand,
            Transform rHand,
            ActiveRagdollController ragdoll = null,
            Transform camTx = null,
            PlayerGrabber grabber = null)
        {
            cameraPivot = camPivot;
            leftHand = lHand;
            rightHand = rHand;
            activeRagdoll = ragdoll;
            cameraTransform = camTx;
            playerGrabber = grabber;
        }

        private void Awake()
        {
            _yaw = transform.eulerAngles.y;
            if (cameraPivot != null)
            {
                float xAngle = cameraPivot.localEulerAngles.x;
                _pitch = xAngle > 180f ? xAngle - 360f : xAngle;
            }
            _targetYaw = _yaw;
            _targetPitch = _pitch;
        }

        private void Start()
        {
            if (PlayerPrefs.HasKey("Menu_MouseSens"))
                mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("Menu_MouseSens"), 0.04f, 0.6f);
            _cachedCam = PlayerCamera;
            if (_cachedCam != null)
                _baseFov = _cachedCam.fieldOfView;
            _wasGrounded = _isGrounded;
            UpdateRagdollShadowMode();
        }

        public void SetControlsEnabled(bool enabled)
        {
            _controlsEnabled = enabled;
            _targetYaw = _yaw;
            _targetPitch = _pitch;
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled;
            if (leftHand != null) leftHand.gameObject.SetActive(enabled);
            if (rightHand != null) rightHand.gameObject.SetActive(enabled);
            UpdateRagdollShadowMode();
        }

        private void UpdateRagdollShadowMode()
        {
            if (activeRagdoll == null)
                return;
            bool isRemote = IsRemoteProxy || (TryGetComponent<ChristmasTree.Networking.NetworkElfPlayer>(out var netPlayer) && netPlayer.IsSpawned && !netPlayer.IsOwner);
            activeRagdoll.SetFirstPersonShadowsOnly(!_thirdPerson && !isRemote && !_sleepLocked);
        }

        public void SetCarrying(bool carrying)
        {
            _isCarrying = carrying;
        }

        public void AddCameraShake(float amount)
        {
            _shakeAmplitude = Mathf.Max(_shakeAmplitude, amount);
        }

        public void ApplyBoostVelocity(float vy)
        {
            _pendingBoostVy = Mathf.Max(_pendingBoostVy, vy);
            _activeLadder = null;
        }

        public void SetLadderZone(LadderZone zone, bool entered)
        {
            if (entered)
                _activeLadder = zone;
            else if (_activeLadder == zone)
                _activeLadder = null;
        }

        private void Update()
        {
            if (IsRemoteProxy)
                return;

            if (_sleepLocked || !_controlsEnabled || _minigameLocked)
            {
                _moveInput = Vector2.zero;
                _sprintHeld = false;
                if (activeRagdoll != null)
                {
                    Vector3 aim = cameraPivot != null
                        ? cameraPivot.position + cameraPivot.forward * 8f
                        : transform.position + transform.forward * 8f;
                    activeRagdoll.UpdateLocomotion(0f, _isGrounded, false, false, aim, 0f, aim);
                }
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame)
            {
                _thirdPerson = !_thirdPerson;
                UpdateRagdollShadowMode();
            }

            HandleLook();
            ReadMovementInput(kb);
            UpdateRagdollAnim();
        }

        private void HandleLook()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _targetYaw += delta.x * mouseSensitivity;
                if (_hasYawClamp)
                {
                    float offset = Mathf.DeltaAngle(_yawClampCenter, _targetYaw);
                    _targetYaw = _yawClampCenter + Mathf.Clamp(offset, -_yawClampHalfRange, _yawClampHalfRange);
                }
                _targetPitch = Mathf.Clamp(_targetPitch - delta.y * mouseSensitivity, -82f, 82f);
            }

            if (mouseSmoothing > 0f)
            {
                float t = 1f - Mathf.Exp(-mouseSmoothing * Time.deltaTime);
                _yaw = Mathf.Lerp(_yaw, _targetYaw, t);
                _pitch = Mathf.Lerp(_pitch, _targetPitch, t);
            }
            else
            {
                _yaw = _targetYaw;
                _pitch = _targetPitch;
            }
        }

        private void ReadMovementInput(Keyboard kb)
        {
            _moveInput = Vector2.zero;
            _sprintHeld = false;

            if (kb == null || _movementLocked)
            {
                _jumpQueued = false;
                return;
            }

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) _moveInput.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) _moveInput.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) _moveInput.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) _moveInput.x -= 1f;
            if (_moveInput.sqrMagnitude > 1f)
                _moveInput.Normalize();

            _sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (kb.spaceKey.wasPressedThisFrame)
                _jumpQueued = true;
        }

        private void FixedUpdate()
        {
            if (IsRemoteProxy)
                return;

            if (_sleepLocked)
                return;

            if (activeRagdoll == null || activeRagdoll.RagdollHips == null)
                return;

            Rigidbody hips = activeRagdoll.RagdollHips;
            _isGrounded = CheckGrounded(hips.position, out float groundY);

            if (!hips.useGravity)
                hips.useGravity = true;

            if (!_isGrounded && _activeLadder == null)
            {
                _airborneTime += Time.fixedDeltaTime;
                _peakFallSpeed = Mathf.Min(_peakFallSpeed, hips.linearVelocity.y);
                hips.AddForce(Vector3.down * extraFallGravity, ForceMode.Acceleration);

                if (hips.linearVelocity.y < -1.0f)
                    _fallingTime += Time.fixedDeltaTime;
                else
                    _fallingTime = 0f;

                if (!_isRagdolled && _fallingTime >= fallRagdollAirborneTime)
                {
                    _isRagdolled = true;
                    _recoverTimer = 0f;
                    activeRagdoll.SetRagdollLimp(true);
                }
            }
            else
            {
                _fallingTime = 0f;
            }

            if (_isRagdolled)
            {
                _jumpQueued = false;
                _pendingBoostVy = 0f;
                _peakFallSpeed = 0f;
                if (_isGrounded && hips.linearVelocity.magnitude < 2.0f)
                {
                    _recoverTimer += Time.fixedDeltaTime;
                    if (_recoverTimer >= ragdollRecoverTime)
                    {
                        _isRagdolled = false;
                        _airborneTime = 0f;
                        _fallingTime = 0f;
                        if (hips.position.y < groundY + activeRagdoll.HipGroundOffset * 0.7f)
                            hips.position = new Vector3(hips.position.x, groundY + activeRagdoll.HipGroundOffset, hips.position.z);
                        activeRagdoll.SetRagdollLimp(false, _yaw);
                    }
                }
                else
                {
                    _recoverTimer = 0f;
                }
                if (_hasScanTether)
                {
                    Vector3 ragVel = hips.linearVelocity;
                    Vector3 ragHoriz = new Vector3(ragVel.x, 0f, ragVel.z);
                    float ragVy = ragVel.y;
                    ApplyScanTetherConstraint(hips, ref ragHoriz, ref ragVy);
                    hips.linearVelocity = new Vector3(ragHoriz.x, ragVy, ragHoriz.z);
                }
                activeRagdoll.SyncCloneToRagdoll(_yaw);
                return;
            }

            if (_isGrounded)
            {
                if (!_wasGrounded && _peakFallSpeed < -3.5f)
                {
                    _landDip = Mathf.Max(_landDip, Mathf.Clamp(-_peakFallSpeed * 0.012f, 0.04f, 0.22f));
                    AddCameraShake(Mathf.Clamp(-_peakFallSpeed * 0.014f, 0.02f, 0.22f));
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayLand(Mathf.InverseLerp(3.5f, 18f, -_peakFallSpeed));
                }
                _airborneTime = 0f;
                _fallingTime = 0f;
                _peakFallSpeed = 0f;
            }
            _wasGrounded = _isGrounded;

            activeRagdoll.ApplyUprightDrive(_yaw);

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 fwd = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;

            bool allowMove = _controlsEnabled && !_minigameLocked;
            if (allowMove && _activeLadder != null && (!_isGrounded || _moveInput.y > 0.05f || _jumpQueued))
            {
                if (_jumpQueued)
                {
                    _jumpQueued = false;
                    _activeLadder = null;
                    hips.useGravity = true;
                    Vector3 v = hips.linearVelocity;
                    v.y = Mathf.Sqrt(jumpHeight * _upgradeJumpMultiplier * 2f * 9.81f);
                    hips.linearVelocity = v;
                    _jumpGraceUntil = Time.time + 0.25f;
                    _jumpedThisFrame = true;
                    _jumpedForNetwork = true;
                }
                else
                {
                    hips.useGravity = false;
                    _airborneTime = 0f;
                    _peakFallSpeed = 0f;
                    Vector3 climbVel = Vector3.up * (_moveInput.y * _activeLadder.ClimbSpeed)
                                     + right * (_moveInput.x * walkSpeed * 0.55f);
                    hips.linearVelocity = climbVel;
                    activeRagdoll.SyncCloneToRagdoll(_yaw);
                    return;
                }
            }

            float speed = (_sprintHeld ? sprintSpeed : walkSpeed) * _fatigueSpeedMultiplier * _upgradeSpeedMultiplier;
            Vector3 targetHoriz = allowMove ? (fwd * _moveInput.y + right * _moveInput.x) * speed : Vector3.zero;
            Vector3 currentVel = hips.linearVelocity;
            Vector3 newHoriz = Vector3.Lerp(new Vector3(currentVel.x, 0f, currentVel.z), targetHoriz, Time.fixedDeltaTime * 22f);

            float vy = currentVel.y;
            bool jumpedOrBoosted = false;
            if (_pendingBoostVy > 0f)
            {
                vy = Mathf.Max(vy, _pendingBoostVy);
                _pendingBoostVy = 0f;
                _jumpGraceUntil = Time.time + 0.25f;
                _jumpedThisFrame = true;
                _jumpedForNetwork = true;
                jumpedOrBoosted = true;
            }
            else if (allowMove && _jumpQueued && _isGrounded)
            {
                vy = Mathf.Sqrt(jumpHeight * _upgradeJumpMultiplier * 2f * 9.81f);
                _jumpGraceUntil = Time.time + 0.25f;
                _jumpedThisFrame = true;
                _jumpedForNetwork = true;
                jumpedOrBoosted = true;
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayJump();
            }
            _jumpQueued = false;

            if (_hasScanTether)
                ApplyScanTetherConstraint(hips, ref newHoriz, ref vy);

            hips.linearVelocity = new Vector3(newHoriz.x, vy, newHoriz.z);

            if (!jumpedOrBoosted && _isGrounded && Time.time > _jumpGraceUntil && currentVel.y > -4.5f)
            {
                float targetY = groundY + activeRagdoll.HipGroundOffset;
                float heightError = targetY - hips.position.y;
                float accelY = heightError * 260f - currentVel.y * 34f + 9.81f;
                hips.AddForce(Vector3.up * accelY, ForceMode.Acceleration);
            }

            activeRagdoll.SyncCloneToRagdoll(_yaw);
        }

        private void ApplyScanTetherConstraint(Rigidbody hips, ref Vector3 horizVel, ref float vy)
        {
            Vector3 toPlayer = hips.position - _scanTetherAnchor;
            Vector3 horizDelta = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float dist = horizDelta.magnitude;

            if (dist > _scanTetherSoftStart)
            {
                Vector3 outwardDir = horizDelta / dist;
                float outwardSpeed = Vector3.Dot(horizVel, outwardDir);
                Vector3 tangentVel = horizVel - outwardDir * outwardSpeed;

                if (dist < _scanTetherMaxRadius)
                {
                    float tension = Mathf.InverseLerp(_scanTetherSoftStart, _scanTetherMaxRadius, dist);
                    if (outwardSpeed > 0f)
                        outwardSpeed *= (1f - tension * 0.92f);
                    float pullBack = tension * tension * 5.5f;
                    horizVel = tangentVel + outwardDir * (outwardSpeed - pullBack);
                }
                else
                {
                    float overshoot = dist - _scanTetherMaxRadius;
                    float dampedOutward = outwardSpeed > 0f ? 0f : outwardSpeed;
                    float snapBack = Mathf.Min(overshoot * 14f + 1.8f, 12f);
                    horizVel = tangentVel + outwardDir * (dampedOutward - snapBack);
                }
            }

            float dist3d = toPlayer.magnitude;
            float max3d = _scanTetherMaxRadius + 0.9f;
            if (dist3d > max3d)
            {
                Vector3 dir3d = toPlayer / dist3d;
                Vector3 fullVel = new Vector3(horizVel.x, vy, horizVel.z);
                float out3d = Vector3.Dot(fullVel, dir3d);
                if (out3d > 0f)
                    fullVel -= dir3d * out3d;
                fullVel -= dir3d * Mathf.Min((dist3d - max3d) * 12f + 1.5f, 10f);
                horizVel = new Vector3(fullVel.x, 0f, fullVel.z);
                vy = fullVel.y;
            }
        }

        private bool CheckGrounded(Vector3 hipsPos, out float groundY)
        {
            float maxDist = (activeRagdoll != null ? activeRagdoll.HipGroundOffset : 0.85f) + 0.45f;
            RaycastHit[] hits = Physics.SphereCastAll(
                hipsPos + Vector3.up * 0.25f,
                0.24f,
                Vector3.down,
                maxDist,
                ~0,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            groundY = float.MinValue;
            Transform ladderRoot = _activeLadder != null && _activeLadder.transform.parent != null
                ? _activeLadder.transform.parent
                : (_activeLadder != null ? _activeLadder.transform : null);
            int playerLayerMask = 1 << gameObject.layer;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform))
                    continue;
                if (hits[i].distance <= 0.0001f && hits[i].point == Vector3.zero)
                    continue;
                if (SnowCoverageManager.IsExclusionCollider(c))
                    continue;
                if ((c.excludeLayers.value & playerLayerMask) != 0)
                    continue;
                if (ladderRoot == null || !c.transform.IsChildOf(ladderRoot))
                {
                    if (!found || hits[i].point.y > groundY)
                    {
                        groundY = hits[i].point.y;
                        found = true;
                    }
                }
            }
            return found;
        }

        private void UpdateRagdollAnim()
        {
            if (activeRagdoll == null || activeRagdoll.RagdollHips == null)
                return;

            Vector3 flatVel = activeRagdoll.RagdollHips.linearVelocity;
            flatVel.y = 0f;
            float normSpeed = Mathf.Clamp01(flatVel.magnitude / sprintSpeed);
            Vector3 aim = cameraPivot != null
                ? cameraPivot.position + cameraPivot.forward * 10f
                : activeRagdoll.RagdollHips.position + Vector3.forward * 10f;
            float ikWeight = playerGrabber != null ? playerGrabber.DesiredIkWeight : 0f;
            Vector3 ikTarget = playerGrabber != null ? playerGrabber.IkTargetWorldPosition : aim;
            activeRagdoll.UpdateLocomotion(normSpeed, _isGrounded, _isCarrying, _jumpedThisFrame, aim, ikWeight, ikTarget);
            _jumpedThisFrame = false;
        }

        private void LateUpdate()
        {
            if (IsRemoteProxy)
                return;

            if (cameraPivot == null)
                return;

            if (_sleepLocked)
            {
                Vector3 fpEyePos = (activeRagdoll != null && activeRagdoll.RagdollHead != null)
                    ? activeRagdoll.RagdollHead.position
                    : ((activeRagdoll != null && activeRagdoll.RagdollHips != null)
                        ? activeRagdoll.RagdollHips.position + Vector3.up * 0.45f
                        : transform.position + Vector3.up * 1.25f);

                cameraPivot.position = Vector3.Lerp(cameraPivot.position, fpEyePos, Time.deltaTime * 12f);
                Quaternion restRot = Quaternion.Euler(-15f, _yaw, 0f);
                cameraPivot.rotation = Quaternion.Slerp(cameraPivot.rotation, restRot, Time.deltaTime * 5f);

                if (cameraTransform != null)
                {
                    cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, Vector3.zero, Time.deltaTime * 10f);
                    cameraTransform.localRotation = Quaternion.identity;
                }
                return;
            }

            Vector3 shake = Vector3.zero;
            if (_shakeAmplitude > 0.001f)
            {
                _shakeAmplitude = Mathf.MoveTowards(_shakeAmplitude, 0f, Time.deltaTime * 0.85f);
                shake = new Vector3(
                    Mathf.Sin(Time.time * 48f) * _shakeAmplitude * 0.22f,
                    Mathf.Cos(Time.time * 55f) * _shakeAmplitude * 0.22f,
                    0f);
            }
            if (_fatigueSwayAmplitude > 0.001f)
            {
                shake += new Vector3(
                    Mathf.Sin(Time.time * 1.4f) * _fatigueSwayAmplitude * 0.08f,
                    Mathf.Cos(Time.time * 2.1f) * _fatigueSwayAmplitude * 0.06f,
                    0f);
            }

            Vector3 headPos;
            if (activeRagdoll != null && activeRagdoll.RagdollHead != null)
                headPos = activeRagdoll.RagdollHead.position;
            else if (activeRagdoll != null && activeRagdoll.RagdollHips != null)
                headPos = activeRagdoll.RagdollHips.position + Vector3.up * 0.55f;
            else
                headPos = transform.position + Vector3.up * 1.35f;

            headPos += Vector3.up * headEyeHeightOffset;

            float normSpeed = NormalizedSpeed;
            bool movingInFp = !_thirdPerson && _controlsEnabled && _isGrounded && !_isRagdolled && _moveInput.sqrMagnitude > 0.05f && normSpeed > 0.08f;
            _headbobWeight = Mathf.Lerp(_headbobWeight, movingInFp ? 1f : 0f, Time.deltaTime * 10f);
            if (movingInFp)
            {
                _headbobPhase += Time.deltaTime * headbobFrequency * Mathf.Lerp(0.75f, 1.35f, normSpeed);
                int step = Mathf.FloorToInt(_headbobPhase / Mathf.PI);
                if (step != _lastFootstepStep)
                {
                    _lastFootstepStep = step;
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayFootstep(_sprintHeld);
                }
            }

            Vector3 bobOffset = Vector3.zero;
            if (_headbobWeight > 0.001f)
            {
                bobOffset.y = Mathf.Sin(_headbobPhase * 2f) * headbobAmplitude * _headbobWeight;
                bobOffset.x = Mathf.Cos(_headbobPhase) * headbobAmplitude * 0.55f * _headbobWeight;
            }

            _landDip = Mathf.MoveTowards(_landDip, 0f, Time.deltaTime * 0.85f);
            bobOffset.y -= _landDip;

            float targetTilt = (!_thirdPerson && _controlsEnabled && !_isRagdolled) ? -_moveInput.x * strafeTiltDegrees : 0f;
            _strafeTilt = Mathf.Lerp(_strafeTilt, targetTilt, Time.deltaTime * 10f);

            cameraPivot.position = headPos + shake + cameraPivot.TransformDirection(bobOffset);
            cameraPivot.rotation = Quaternion.Euler(_pitch, _yaw, _strafeTilt);

            if (cameraTransform != null)
            {
                if (_thirdPerson)
                {
                    float extraBack = _isCarrying ? Mathf.Clamp((_heldItemRadius - 0.8f) * 1.15f, 0f, 9.0f) : 0f;
                    Vector3 desiredOffset = thirdPersonOffset + new Vector3(0f, extraBack * 0.25f, -extraBack);
                    Vector3 resolvedOffset = ResolveThirdPersonCollision(desiredOffset);
                    float speed = resolvedOffset.sqrMagnitude < cameraTransform.localPosition.sqrMagnitude ? 28f : 10f;
                    cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, resolvedOffset, Time.deltaTime * speed);
                }
                else
                {
                    cameraTransform.localPosition = firstPersonOffset;
                }
            }

            if (_cachedCam != null)
            {
                float extraFov = (!_thirdPerson && _isCarrying) ? Mathf.Clamp((_heldItemRadius - 0.8f) * 2.2f, 0f, 12f) : 0f;
                float sprintFov = (_controlsEnabled && _sprintHeld && _moveInput.sqrMagnitude > 0.05f && !_isRagdolled) ? sprintFovBoost : 0f;
                _cachedCam.fieldOfView = Mathf.Lerp(_cachedCam.fieldOfView, _baseFov + extraFov + sprintFov, Time.deltaTime * 8f);
            }
        }

        private Vector3 ResolveThirdPersonCollision(Vector3 desiredLocalOffset)
        {
            Vector3 pivotPos = cameraPivot.position;
            Vector3 desiredWorldPos = cameraPivot.TransformPoint(desiredLocalOffset);
            Vector3 toCam = desiredWorldPos - pivotPos;
            float desiredDist = toCam.magnitude;
            if (desiredDist < 0.01f)
                return desiredLocalOffset;

            RaycastHit[] hits = Physics.SphereCastAll(
                pivotPos,
                thirdPersonCamRadius,
                toCam / desiredDist,
                desiredDist,
                ~(1 << 2),
                QueryTriggerInteraction.Ignore);

            float minHitDist = desiredDist;
            GrabbableItem heldItem = playerGrabber != null ? playerGrabber.HeldItem : null;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(transform))
                    continue;
                if (SnowCoverageManager.IsExclusionCollider(col))
                    continue;
                if (heldItem != null && col.transform.IsChildOf(heldItem.transform))
                    continue;
                if (hits[i].distance <= 0.0001f && hits[i].point == Vector3.zero)
                    continue;
                if (hits[i].distance < minHitDist)
                    minHitDist = hits[i].distance;
            }

            if (minHitDist < desiredDist)
            {
                float clampedDist = Mathf.Clamp(minHitDist - thirdPersonWallPadding, 0.25f, desiredDist);
                return desiredLocalOffset * (clampedDist / desiredDist);
            }
            return desiredLocalOffset;
        }
    }
}
