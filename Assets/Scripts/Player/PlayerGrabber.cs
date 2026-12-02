using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class PlayerGrabber : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform holdPoint;
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private Material ghostMaterial;
        [SerializeField] private ParticleSystem attachSparkleFx;
        [SerializeField] private float reachDistance = 12.0f;
        [SerializeField] private float socketSnapRadius = 8.0f;

        private GrabbableItem _heldItem;
        private IHoldInteractable _activeHoldTarget;
        private PhysicsLogLever _activeLever;
        private float _holdElapsed;
        private float _grabbedAtTime;
        private AttachSocket _targetedSocket;
        private GameObject _ghostPreviewObj;
        private readonly List<AttachSocket> _highlightedSockets = new List<AttachSocket>();

        public string CurrentPrompt { get; private set; }
        public bool HasInteractTarget { get; private set; }
        public bool IsSnapping => _heldItem != null && _targetedSocket != null;
        public float HoldProgress
        {
            get
            {
                if (_activeLever != null)
                    return _activeLever.Progress;
                if (_activeHoldTarget != null && _activeHoldTarget.HoldDuration > 0f)
                    return Mathf.Clamp01(_holdElapsed / _activeHoldTarget.HoldDuration);
                return 0f;
            }
        }
        public GrabbableItem HeldItem => _heldItem;
        public Vector3 HoldWorldPosition => holdPoint != null
            ? holdPoint.TransformPoint(_heldItem != null ? _heldItem.HoldOffset : new Vector3(0f, -0.2f, 0.85f))
            : transform.position + transform.forward * 0.85f + Vector3.up * 0.9f;

        public void Configure(
            Camera cam,
            Transform carryPoint,
            ElfPlayerController controller,
            TreeStateTracker tracker,
            Material ghostMat,
            ParticleSystem sparkleFx)
        {
            playerCamera = cam;
            holdPoint = carryPoint;
            playerController = controller;
            treeState = tracker;
            ghostMaterial = ghostMat;
            attachSparkleFx = sparkleFx;
        }

        public void DropHeldIfAny()
        {
            if (_heldItem == null)
                return;
            _heldItem.ReleaseLoose(Vector3.zero, Vector3.zero);
            _heldItem = null;
            if (playerController != null)
                playerController.SetCarrying(false);
            ClearSocketVisuals();
        }

        private void Update()
        {
            if (playerController != null && !playerController.ControlsEnabled)
            {
                if (_activeHoldTarget != null)
                {
                    _activeHoldTarget.OnHoldCancelled();
                    _activeHoldTarget = null;
                    _holdElapsed = 0f;
                }
                CurrentPrompt = string.Empty;
                HasInteractTarget = false;
                return;
            }

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool primaryDown = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                            || (kb != null && kb.eKey.wasPressedThisFrame);
            bool primaryHeld = (mouse != null && mouse.leftButton.isPressed)
                            || (kb != null && kb.eKey.isPressed);
            bool primaryUp = (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                          || (kb != null && kb.eKey.wasReleasedThisFrame);
            bool throwDown = mouse != null && mouse.rightButton.wasPressedThisFrame;

            if (_heldItem != null)
            {
                UpdateHeldCarry();
                UpdateSocketDiscovery();

                CurrentPrompt = _targetedSocket != null
                    ? $"Release [LMB / E] Attach {_heldItem.DisplayName}"
                    : $"Holding {_heldItem.DisplayName} — [LMB / E] Drop | [RMB] Throw";
                HasInteractTarget = true;

                if (throwDown)
                    ThrowHeldItem();
                else if (primaryDown && Time.time - _grabbedAtTime > 0.12f)
                    ReleaseOrAttachHeldItem();
                else if (primaryUp && (_targetedSocket != null || Time.time - _grabbedAtTime > 0.45f))
                    ReleaseOrAttachHeldItem();
            }
            else
            {
                UpdateLookingAtTarget(primaryDown, primaryHeld, primaryUp);
            }
        }

        private void UpdateLookingAtTarget(bool primaryDown, bool primaryHeld, bool primaryUp)
        {
            if (_activeLever != null)
            {
                if (primaryHeld && !_activeLever.IsCompleted && playerCamera != null)
                {
                    Vector3 pullTarget = playerCamera.transform.position + playerCamera.transform.forward * 2.2f;
                    _activeLever.PullToward(pullTarget);
                    CurrentPrompt = _activeLever.PromptText;
                    HasInteractTarget = true;
                    return;
                }
                _activeLever = null;
            }

            if (_activeHoldTarget != null)
            {
                if (primaryHeld)
                {
                    _holdElapsed += Time.deltaTime;
                    float progress = _holdElapsed / Mathf.Max(0.05f, _activeHoldTarget.HoldDuration);
                    _activeHoldTarget.OnHoldProgress(progress);
                    CurrentPrompt = _activeHoldTarget.PromptText;
                    HasInteractTarget = true;

                    if (progress >= 1f)
                    {
                        _activeHoldTarget.OnHoldCompleted();
                        _activeHoldTarget = null;
                        _holdElapsed = 0f;
                    }
                    return;
                }

                _activeHoldTarget.OnHoldCancelled();
                _activeHoldTarget = null;
                _holdElapsed = 0f;
            }

            CurrentPrompt = string.Empty;
            HasInteractTarget = false;

            if (!FindTarget(out RaycastHit hit))
                return;

            var lever = hit.collider.GetComponentInParent<PhysicsLogLever>();
            if (lever != null)
            {
                CurrentPrompt = lever.PromptText;
                HasInteractTarget = !lever.IsCompleted;
                if (primaryDown && !lever.IsCompleted)
                    _activeLever = lever;
                return;
            }

            var holdInteractable = hit.collider.GetComponentInParent<IHoldInteractable>();
            if (holdInteractable != null && holdInteractable.CanInteract)
            {
                CurrentPrompt = holdInteractable.PromptText;
                HasInteractTarget = true;
                if (primaryDown)
                {
                    _activeHoldTarget = holdInteractable;
                    _holdElapsed = 0f;
                }
                return;
            }

            var clickInteractable = hit.collider.GetComponentInParent<IClickInteractable>();
            if (clickInteractable != null && clickInteractable.CanInteract)
            {
                CurrentPrompt = clickInteractable.PromptText;
                HasInteractTarget = true;
                if (primaryDown)
                    clickInteractable.OnInteract();
                return;
            }

            var crate = hit.collider.GetComponentInParent<SupplyCrate>();
            if (crate != null)
            {
                CurrentPrompt = $"Grab from {crate.CrateLabel} [LMB / E]";
                HasInteractTarget = true;
                if (primaryDown)
                {
                    GrabbableItem spawned = crate.SpawnForGrab();
                    if (spawned != null)
                        PickupItem(spawned);
                }
                return;
            }

            var item = hit.collider.GetComponentInParent<GrabbableItem>();
            if (item != null && item.State != GrabbableItem.ItemState.Held)
            {
                CurrentPrompt = item.State == GrabbableItem.ItemState.Attached
                    ? $"Detach {item.DisplayName} [LMB / E]"
                    : $"Pick up {item.DisplayName} [LMB / E]";
                HasInteractTarget = true;
                if (primaryDown)
                {
                    if (item.State == GrabbableItem.ItemState.Attached && ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayDetach();
                    else if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayPickup();

                    PickupItem(item);
                }
            }
        }

        private bool FindTarget(out RaycastHit bestHit)
        {
            bestHit = default;
            if (playerCamera == null)
                return false;

            int layerMask = ~(1 << 2);
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out bestHit, reachDistance, layerMask, QueryTriggerInteraction.Collide))
            {
                if (!IsPlayerCollider(bestHit.collider) && IsValidTargetCollider(bestHit.collider))
                    return true;
            }

            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.18f, reachDistance, layerMask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsPlayerCollider(col) || !IsValidTargetCollider(col))
                    continue;

                if (hits[i].distance < closest)
                {
                    closest = hits[i].distance;
                    bestHit = hits[i];
                    found = true;
                }
            }
            return found;
        }

        private bool IsPlayerCollider(Collider col)
        {
            return playerController != null && col.transform.IsChildOf(playerController.transform);
        }

        private static bool IsValidTargetCollider(Collider col)
        {
            return col.GetComponentInParent<PhysicsLogLever>() != null
                || col.GetComponentInParent<IHoldInteractable>() != null
                || col.GetComponentInParent<IClickInteractable>() != null
                || col.GetComponentInParent<SupplyCrate>() != null
                || col.GetComponentInParent<GrabbableItem>() != null;
        }

        private void PickupItem(GrabbableItem item)
        {
            _heldItem = item;
            _grabbedAtTime = Time.time;
            _heldItem.BeginHold(holdPoint);
            if (playerController != null)
                playerController.SetCarrying(true);
            BuildGhostPreviewForHeld();
        }

        private void UpdateHeldCarry()
        {
            if (_heldItem == null || playerCamera == null || holdPoint == null)
                return;

            Vector3 targetWorld = holdPoint.TransformPoint(_heldItem.HoldOffset);
            targetWorld.y = Mathf.Max(targetWorld.y, 0.35f);
            Quaternion targetRot = holdPoint.rotation * Quaternion.Euler(_heldItem.HoldEulerOffset);

            _heldItem.transform.position = Vector3.Lerp(_heldItem.transform.position, targetWorld, Time.deltaTime * 18f);
            _heldItem.transform.rotation = Quaternion.Slerp(_heldItem.transform.rotation, targetRot, Time.deltaTime * 18f);
        }

        private void UpdateSocketDiscovery()
        {
            ClearHighlightsOnly();
            _targetedSocket = null;

            if (_heldItem == null || _heldItem.SocketType == SocketType.None || treeState == null || playerCamera == null)
            {
                if (_ghostPreviewObj != null)
                    _ghostPreviewObj.SetActive(false);
                return;
            }

            IReadOnlyList<AttachSocket> all = treeState.GetAllSockets();
            Vector3 camPos = playerCamera.transform.position;
            Vector3 camFwd = playerCamera.transform.forward;
            Vector3 itemPos = _heldItem.transform.position;

            float bestScore = float.MaxValue;
            AttachSocket bestSocket = null;

            for (int i = 0; i < all.Count; i++)
            {
                AttachSocket sock = all[i];
                if (sock == null || !sock.CanAccept(_heldItem))
                    continue;

                Vector3 sockPos = sock.AttachPoint.position;
                float distToItem = Vector3.Distance(sockPos, itemPos);
                float distToCam = Vector3.Distance(sockPos, camPos);

                if (distToCam <= 35.0f)
                {
                    sock.SetHighlightState(SocketHighlight.Subtle);
                    _highlightedSockets.Add(sock);
                }

                Vector3 dir = (sockPos - camPos).normalized;
                float angle = Vector3.Angle(camFwd, dir);

                bool withinReach = distToItem <= socketSnapRadius || (distToCam <= reachDistance + 4.0f && angle <= 20f);
                if (withinReach)
                {
                    float score = angle * 0.06f + distToItem;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestSocket = sock;
                    }
                }
            }

            if (bestSocket != null)
            {
                _targetedSocket = bestSocket;
                _targetedSocket.SetHighlightState(SocketHighlight.Targeted);
                if (!_highlightedSockets.Contains(_targetedSocket))
                    _highlightedSockets.Add(_targetedSocket);

                if (_ghostPreviewObj != null)
                {
                    _ghostPreviewObj.SetActive(true);
                    _ghostPreviewObj.transform.SetPositionAndRotation(
                        _targetedSocket.AttachPoint.position,
                        _targetedSocket.AttachPoint.rotation);
                }
            }
            else if (_ghostPreviewObj != null)
            {
                _ghostPreviewObj.SetActive(false);
            }
        }

        private void ReleaseOrAttachHeldItem()
        {
            if (_heldItem == null)
                return;

            GrabbableItem item = _heldItem;
            AttachSocket target = _targetedSocket;

            _heldItem = null;
            if (playerController != null)
                playerController.SetCarrying(false);
            ClearSocketVisuals();

            if (target != null && target.CanAccept(item))
            {
                item.AttachTo(target);
                if (attachSparkleFx != null)
                {
                    attachSparkleFx.transform.position = target.AttachPoint.position;
                    attachSparkleFx.Play();
                }
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayAttach(item.Category);
            }
            else
            {
                Vector3 dropVel = playerCamera != null ? playerCamera.transform.forward * 1.1f : Vector3.zero;
                item.ReleaseLoose(dropVel, Vector3.zero);
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayDrop();
            }
        }

        private void ThrowHeldItem()
        {
            if (_heldItem == null)
                return;

            GrabbableItem item = _heldItem;
            _heldItem = null;
            if (playerController != null)
                playerController.SetCarrying(false);
            ClearSocketVisuals();

            Vector3 dir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
            Vector3 velocity = (dir + Vector3.up * 0.18f).normalized * item.ThrowForce;
            item.ReleaseLoose(velocity, Random.insideUnitSphere * 4.5f);

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayThrow();
        }

        private void BuildGhostPreviewForHeld()
        {
            DestroyGhostPreview();
            if (_heldItem == null || _heldItem.SocketType == SocketType.None || _heldItem.VisualRoot == null)
                return;

            _ghostPreviewObj = Instantiate(_heldItem.VisualRoot.gameObject);
            _ghostPreviewObj.name = "GhostPreview";

            foreach (var col in _ghostPreviewObj.GetComponentsInChildren<Collider>(true))
                Destroy(col);
            foreach (var rb in _ghostPreviewObj.GetComponentsInChildren<Rigidbody>(true))
                Destroy(rb);
            foreach (var sock in _ghostPreviewObj.GetComponentsInChildren<AttachSocket>(true))
            {
                if (sock.gameObject != _ghostPreviewObj)
                    Destroy(sock.gameObject);
                else
                    Destroy(sock);
            }
            foreach (var light in _ghostPreviewObj.GetComponentsInChildren<Light>(true))
                Destroy(light);
            foreach (var ps in _ghostPreviewObj.GetComponentsInChildren<ParticleSystem>(true))
                Destroy(ps);
            foreach (var glow in _ghostPreviewObj.GetComponentsInChildren<GlowableVisual>(true))
                Destroy(glow);

            if (ghostMaterial != null)
            {
                foreach (var mr in _ghostPreviewObj.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = ghostMaterial;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            _ghostPreviewObj.SetActive(false);
        }

        private void ClearHighlightsOnly()
        {
            for (int i = 0; i < _highlightedSockets.Count; i++)
            {
                if (_highlightedSockets[i] != null)
                    _highlightedSockets[i].SetHighlightState(SocketHighlight.Hidden);
            }
            _highlightedSockets.Clear();
        }

        private void ClearSocketVisuals()
        {
            ClearHighlightsOnly();
            _targetedSocket = null;
            DestroyGhostPreview();
        }

        private void DestroyGhostPreview()
        {
            if (_ghostPreviewObj != null)
            {
                Destroy(_ghostPreviewObj);
                _ghostPreviewObj = null;
            }
        }
    }
}
