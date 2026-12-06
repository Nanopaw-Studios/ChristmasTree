using System.Collections.Generic;
using ChristmasTree.Networking;
using ChristmasTree.Nursery;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class PlayerGrabber : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform holdPoint;
        [SerializeField] private Transform holdOrigin;
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private Material ghostMaterial;
        [SerializeField] private ParticleSystem attachSparkleFx;
        [SerializeField] private float reachDistance = 3.2f;
        [SerializeField] private float treeAttachReach = 6.5f;
        [SerializeField] private float socketSnapRadius = 8.0f;

        private GrabbableItem _heldItem;
        private IHoldInteractable _activeHoldTarget;
        private PhysicsLogLever _activeLever;
        private float _holdElapsed;
        private float _grabbedAtTime;
        private AttachSocket _targetedSocket;
        private GameObject _ghostPreviewObj;
        private readonly List<AttachSocket> _highlightedSockets = new List<AttachSocket>();
        private readonly List<TreeGrowPlot> _highlightedPlots = new List<TreeGrowPlot>();

        private ActiveRagdollController _activeRagdoll;
        private Vector3 _aimIkPoint;
        private float _aimIkWeight;
        private bool _hasFreeAttach;
        private Transform _freeAttachParent;
        private Vector3 _freeAttachPos;
        private Quaternion _freeAttachRot;
        private float _holdDistanceAdjust;
        private bool _sleepLocked;
        private float _fatigueInteractionDelay;
        private float _nextInteractAllowedTime;
        private TreeGrowPlot _targetedSaplingPlot;
        private Component _targetedToolTarget;
        private HarvestableBranch _highlightedBranch;
        private bool _isInitialGrabHold;
        private bool _suppressNextPrimaryUp;
        private TreeGrowPlot[] _cachedGrowPlots;
        private BranchSled _towedSled;
        private float _towStartedAt;
        private Outline _hoveredOutline;
        private bool _hasOverrideIk;
        private Vector3 _overrideIkTarget;
        private float _overrideIkWeight;
        private float _upgradeReachMultiplier = 1f;

        public void SetUpgradeReachMultiplier(float multiplier) => _upgradeReachMultiplier = Mathf.Clamp(multiplier, 0.5f, 3.0f);

        public void SetOverrideIk(Vector3 worldPos, float weight)
        {
            _hasOverrideIk = true;
            _overrideIkTarget = worldPos;
            _overrideIkWeight = Mathf.Clamp01(weight);
        }

        public void ClearOverrideIk()
        {
            _hasOverrideIk = false;
            _overrideIkWeight = 0f;
        }

        private void OnDisable()
        {
            ReleaseTowedSled();
            SetHoveredOutline(null);
        }

        private void SetHoveredOutline(Outline next)
        {
            if (_hoveredOutline == next)
                return;
            if (_hoveredOutline != null)
                _hoveredOutline.enabled = false;
            _hoveredOutline = next;
            if (_hoveredOutline != null)
                _hoveredOutline.enabled = true;
        }

        private static Outline ResolveOutline(Collider col)
        {
            if (col == null)
                return null;
            var o = col.GetComponentInParent<Outline>();
            if (o != null)
                return o;
            return col.GetComponentInChildren<Outline>();
        }

        public void SetSleepLocked(bool locked)
        {
            _sleepLocked = locked;
            if (locked)
            {
                ReleaseTowedSled();
                DropHeldIfAny();
                _activeLever = null;
                if (_activeHoldTarget != null)
                {
                    _activeHoldTarget.OnHoldCancelled();
                    _activeHoldTarget = null;
                    _holdElapsed = 0f;
                }
                CurrentPrompt = string.Empty;
                HasInteractTarget = false;
            }
        }

        public void SetFatigueInteractionDelay(float delay)
        {
            _fatigueInteractionDelay = Mathf.Max(0f, delay);
        }

        public bool IsRemoteProxy { get; set; }
        public string CurrentPrompt { get; private set; }
        public bool HasInteractTarget { get; private set; }
        public bool IsSnapping => _heldItem != null && (_targetedSocket != null || _hasFreeAttach || _targetedSaplingPlot != null || _targetedToolTarget != null);
        public float DesiredIkWeight
        {
            get
            {
                if (_hasOverrideIk)
                    return _overrideIkWeight;
                if (_heldItem != null || _activeLever != null)
                    return 1.0f;
                return _aimIkWeight;
            }
        }
        public Vector3 IkTargetWorldPosition
        {
            get
            {
                if (_hasOverrideIk)
                    return _overrideIkTarget;
                if (_heldItem != null)
                    return _heldItem.GetGripWorldPosition(CarryOrigin.position);
                if (_activeLever != null)
                    return _activeLever.HandleWorldPosition;
                return _aimIkPoint;
            }
        }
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
        private Transform CarryOrigin => holdOrigin != null ? holdOrigin : (holdPoint != null ? holdPoint : transform);
        public Vector3 HoldWorldPosition => CarryOrigin.TransformPoint(_heldItem != null ? _heldItem.HoldOffset : new Vector3(0f, -0.2f, 0.85f));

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

        public void SetTreeState(TreeStateTracker tracker)
        {
            treeState = tracker;
        }

        private void Awake()
        {
            _activeRagdoll = GetComponent<ActiveRagdollController>();
            if (treeState == null)
                treeState = FindAnyObjectByType<TreeStateTracker>();
            if (holdOrigin == null && playerCamera != null)
                holdOrigin = playerCamera.transform.parent != null ? playerCamera.transform.parent : playerCamera.transform;
        }

        public void DropHeldIfAny()
        {
            BranchCuttingMinigame.AbortIfActive();
            if (_heldItem == null)
                return;
            GrabbableItem item = _heldItem;
            if (item.TryGetComponent<FairyLightSpool>(out var spool) && spool.IsPlacing)
                spool.CancelPlacement();
            _heldItem = null;
            if (item.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem) && netItem.IsSpawned)
                netItem.RequestRelease(Vector3.zero, Vector3.zero);
            else
                item.ReleaseLoose(Vector3.zero, Vector3.zero);
            if (playerController != null)
            {
                playerController.SetCarrying(false);
                playerController.SetHeldItemRadius(0f);
            }
            _holdDistanceAdjust = 0f;
            _isInitialGrabHold = false;
            _suppressNextPrimaryUp = false;
            ClearSocketVisuals();
        }

        private void Update()
        {
            if (IsRemoteProxy || _sleepLocked)
            {
                SetHoveredOutline(null);
                return;
            }

            if (playerController != null && (!playerController.ControlsEnabled || BranchCuttingMinigame.IsAnyActive))
            {
                ReleaseTowedSled();
                if (_activeHoldTarget != null)
                {
                    _activeHoldTarget.OnHoldCancelled();
                    _activeHoldTarget = null;
                    _holdElapsed = 0f;
                }
                SetHoveredOutline(null);
                CurrentPrompt = string.Empty;
                HasInteractTarget = false;
                return;
            }

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool primaryDown = ((mouse != null && mouse.leftButton.wasPressedThisFrame)
                            || (kb != null && kb.eKey.wasPressedThisFrame))
                            && Time.time >= _nextInteractAllowedTime;
            if (primaryDown && _fatigueInteractionDelay > 0f)
                _nextInteractAllowedTime = Time.time + _fatigueInteractionDelay;
            bool primaryHeld = (mouse != null && mouse.leftButton.isPressed)
                            || (kb != null && kb.eKey.isPressed);
            bool primaryUp = (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                          || (kb != null && kb.eKey.wasReleasedThisFrame);
            bool throwDown = mouse != null && mouse.rightButton.wasPressedThisFrame;

            if (_towedSled != null)
            {
                SetHoveredOutline(null);
                if (!_towedSled.gameObject.activeInHierarchy || (!_towedSled.IsTowedByLocal && Time.time - _towStartedAt > 0.35f))
                {
                    ReleaseTowedSled();
                }
                else
                {
                    CurrentPrompt = "Pulling Branch Sled — [LMB / E / RMB] Release";
                    HasInteractTarget = true;
                    if ((primaryDown || throwDown) && Time.time - _towStartedAt > 0.22f)
                        ReleaseTowedSled();
                    return;
                }
            }

            if (_heldItem != null)
            {
                SetHoveredOutline(null);
                if (mouse != null)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                        _holdDistanceAdjust = Mathf.Clamp(_holdDistanceAdjust + Mathf.Sign(scrollY) * 0.45f, -1.0f, 5.0f);
                }

                bool wasInitialHold = _isInitialGrabHold;
                if (primaryUp)
                    _isInitialGrabHold = false;

                if (_heldItem.TryGetComponent<FairyLightSpool>(out FairyLightSpool heldSpool))
                {
                    UpdateFairyLightSpoolPlacement(heldSpool, primaryDown, throwDown);
                    return;
                }

                UpdateHeldDiscovery();

                if (_targetedToolTarget != null && _heldItem.TryGetComponent<NurseryTool>(out NurseryTool heldTool))
                {
                    CurrentPrompt = heldTool.GetActionPrompt(_targetedToolTarget);
                    HasInteractTarget = true;

                    if (throwDown)
                    {
                        ThrowHeldItem();
                    }
                    else if (primaryDown && Time.time - _grabbedAtTime > 0.12f)
                    {
                        if (heldTool.TryUseOn(_targetedToolTarget, playerController, this))
                        {
                            _suppressNextPrimaryUp = true;
                            _isInitialGrabHold = false;
                        }
                    }
                    else if (primaryUp && _suppressNextPrimaryUp)
                    {
                        _suppressNextPrimaryUp = false;
                    }
                }
                else
                {
                    if (primaryUp && _suppressNextPrimaryUp)
                    {
                        _suppressNextPrimaryUp = false;
                    }
                    else
                    {
                        CurrentPrompt = (_targetedSocket != null || _hasFreeAttach)
                            ? $"Release [LMB / E] Attach {_heldItem.DisplayName}"
                            : (_targetedSaplingPlot != null
                                ? $"Release [LMB / E] Plant {_heldItem.DisplayName}"
                                : $"Holding {_heldItem.DisplayName} — [LMB / E] Drop | [RMB] Throw | [Scroll] Distance");
                        HasInteractTarget = true;

                        if (throwDown)
                            ThrowHeldItem();
                        else if (primaryDown && Time.time - _grabbedAtTime > 0.12f)
                            ReleaseOrAttachHeldItem();
                        else if (primaryUp && wasInitialHold && (_targetedSocket != null || _hasFreeAttach || _targetedSaplingPlot != null || Time.time - _grabbedAtTime > 0.45f))
                            ReleaseOrAttachHeldItem();
                    }
                }
            }
            else
            {
                UpdateLookingAtTarget(primaryDown, primaryHeld, primaryUp);
            }
        }

        private void FixedUpdate()
        {
            if (IsRemoteProxy || _heldItem == null)
                return;

            if (_heldItem.TryGetComponent<FairyLightSpool>(out var spool) && spool.IsPlacing)
                return;

            Transform origin = CarryOrigin;
            Vector3 targetWorld = origin.TransformPoint(_heldItem.GetSmartHoldOffset(_holdDistanceAdjust));
            targetWorld.y = Mathf.Max(targetWorld.y, _heldItem.BottomExtent + 0.15f);
            Quaternion targetRot = origin.rotation * Quaternion.Euler(_heldItem.GetSmartHoldEuler());
            _heldItem.DrivePhysicalHold(targetWorld, targetRot);
        }

        private void UpdateLookingAtTarget(bool primaryDown, bool primaryHeld, bool primaryUp)
        {
            if (_activeLever != null)
            {
                if (primaryHeld && !_activeLever.IsCompleted && playerCamera != null)
                {
                    Vector3 pullTarget = playerCamera.transform.position + playerCamera.transform.forward * 2.2f;
                    if (_activeLever.TryGetComponent<NetworkLeverSync>(out NetworkLeverSync netLever) && netLever.IsSpawned)
                        netLever.PullTowardNetworked(pullTarget);
                    else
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
            _aimIkWeight = 0f;

            if (!FindTarget(out RaycastHit hit))
            {
                SetHoveredOutline(null);
                return;
            }

            var lever = hit.collider.GetComponentInParent<PhysicsLogLever>();
            if (lever != null)
            {
                SetHoveredOutline(!lever.IsCompleted ? ResolveOutline(hit.collider) : null);
                CurrentPrompt = lever.PromptText;
                HasInteractTarget = !lever.IsCompleted;
                if (!lever.IsCompleted)
                {
                    _aimIkWeight = 0.55f;
                    _aimIkPoint = lever.HandleWorldPosition;
                }
                if (primaryDown && !lever.IsCompleted)
                    _activeLever = lever;
                return;
            }

            var holdInteractable = hit.collider.GetComponentInParent<IHoldInteractable>();
            if (holdInteractable != null && holdInteractable.CanInteract)
            {
                SetHoveredOutline(ResolveOutline(hit.collider));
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
                SetHoveredOutline(ResolveOutline(hit.collider));
                CurrentPrompt = clickInteractable.PromptText;
                HasInteractTarget = true;
                if (primaryDown)
                {
                    if (clickInteractable is BranchSled sled)
                        sled.RequestStartTow(this);
                    else
                        clickInteractable.OnInteract();
                }
                return;
            }

            var crate = hit.collider.GetComponentInParent<SupplyCrate>();
            if (crate != null)
            {
                SetHoveredOutline(ResolveOutline(hit.collider));
                CurrentPrompt = $"Grab from {crate.CrateLabel} [LMB / E]";
                HasInteractTarget = true;
                _aimIkWeight = 0.45f;
                _aimIkPoint = hit.point;
                if (primaryDown)
                {
                    if (crate.IsSpawned)
                    {
                        crate.RequestSpawnForGrab(this);
                    }
                    else
                    {
                        GrabbableItem spawned = crate.SpawnForGrab();
                        if (spawned != null)
                            PickupItem(spawned);
                    }
                }
                return;
            }

            var item = hit.collider.GetComponentInParent<GrabbableItem>();
            if (item != null && item.State != GrabbableItem.ItemState.Held)
            {
                SetHoveredOutline(ResolveOutline(hit.collider));
                CurrentPrompt = item.State == GrabbableItem.ItemState.Attached
                    ? $"Detach {item.DisplayName} [LMB / E]"
                    : $"Pick up {item.DisplayName} [LMB / E]";
                HasInteractTarget = true;
                _aimIkWeight = 0.55f;
                _aimIkPoint = hit.point;
                if (primaryDown)
                {
                    if (item.State == GrabbableItem.ItemState.Attached && ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayDetach();
                    else if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayPickup();
                    playerController?.AddCameraShake(0.025f);

                    if (item.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem) && netItem.IsSpawned)
                        netItem.RequestGrab(this);
                    else
                        PickupItem(item);
                }
            }
        }

        private Vector3 GetInteractionOrigin()
        {
            if (holdOrigin != null)
                return holdOrigin.position;
            return playerCamera != null ? playerCamera.transform.position : transform.position;
        }

        private float GetEffectiveRayReach(float baseReach)
        {
            if (playerCamera == null || playerController == null || !playerController.IsThirdPerson)
                return baseReach;
            return baseReach + Vector3.Distance(playerCamera.transform.position, GetInteractionOrigin());
        }

        private bool FindTarget(out RaycastHit bestHit)
        {
            bestHit = default;
            if (playerCamera == null)
                return false;

            int layerMask = ~(1 << 2);
            float baseReach = reachDistance * _upgradeReachMultiplier;
            float rayReach = GetEffectiveRayReach(baseReach);
            Vector3 originPos = GetInteractionOrigin();
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

            RaycastHit[] directHits = Physics.RaycastAll(ray, rayReach, layerMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(directHits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < directHits.Length; i++)
            {
                Collider col = directHits[i].collider;
                if (col == null || IsPlayerCollider(col) || SnowCoverageManager.IsExclusionCollider(col))
                    continue;

                if (IsValidTargetCollider(col))
                {
                    if (Vector3.Distance(directHits[i].point, originPos) <= baseReach + 0.75f
                        && Vector3.Dot(directHits[i].point - originPos, ray.direction) >= -0.35f)
                    {
                        bestHit = directHits[i];
                        return true;
                    }
                    continue;
                }

                if (!col.isTrigger)
                    break;
            }

            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.18f, rayReach, layerMask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || IsPlayerCollider(col) || SnowCoverageManager.IsExclusionCollider(col) || !IsValidTargetCollider(col))
                    continue;
                if (Vector3.Distance(hits[i].point, originPos) > baseReach + 0.75f)
                    continue;
                if (Vector3.Dot(hits[i].point - originPos, ray.direction) < -0.35f)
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

        public void AssignTowedSled(BranchSled sled)
        {
            if (sled == null)
                return;
            DropHeldIfAny();
            _towedSled = sled;
            _towStartedAt = Time.time;
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayPickup();
        }

        private void ReleaseTowedSled()
        {
            if (_towedSled == null)
                return;
            BranchSled sled = _towedSled;
            _towedSled = null;
            sled.RequestReleaseTow(this);
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayDrop();
        }

        public void CompleteNetworkedPickup(GrabbableItem item)
        {
            if (item == null || _heldItem == item)
                return;
            PickupItem(item);
        }

        private void PickupItem(GrabbableItem item)
        {
            _heldItem = item;
            _grabbedAtTime = Time.time;
            _holdDistanceAdjust = 0f;
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            _isInitialGrabHold = (mouse != null && mouse.leftButton.isPressed)
                              || (kb != null && kb.eKey.isPressed);
            _suppressNextPrimaryUp = false;
            Collider[] playerCols = _activeRagdoll != null ? _activeRagdoll.RagdollColliders : null;
            _heldItem.BeginHold(holdPoint, playerCols);
            if (_heldItem.TryGetComponent<FairyLightSpool>(out FairyLightSpool spool))
                spool.OnPickedUp();
            if (playerController != null)
            {
                playerController.SetCarrying(true);
                playerController.SetHeldItemRadius(item.BoundingRadius);
            }
            BuildGhostPreviewForHeld();
        }

        private void UpdateHeldDiscovery()
        {
            ClearHighlightsOnly();
            _targetedSocket = null;
            _hasFreeAttach = false;
            _freeAttachParent = null;
            _targetedSaplingPlot = null;
            _targetedToolTarget = null;

            if (_heldItem == null || playerCamera == null)
            {
                if (_ghostPreviewObj != null)
                    _ghostPreviewObj.SetActive(false);
                return;
            }

            if (_heldItem.TryGetComponent<SaplingItem>(out _))
            {
                UpdateSaplingPlotDiscovery();
                return;
            }

            if (_heldItem.TryGetComponent<NurseryTool>(out NurseryTool tool))
            {
                if (_ghostPreviewObj != null)
                    _ghostPreviewObj.SetActive(false);
                UpdateToolTargetDiscovery(tool);
                return;
            }

            UpdateSocketDiscovery();
        }

        private void UpdateSaplingPlotDiscovery()
        {
            if (_cachedGrowPlots == null || _cachedGrowPlots.Length == 0)
                _cachedGrowPlots = FindObjectsByType<TreeGrowPlot>();

            Vector3 camPos = playerCamera.transform.position;
            Vector3 camFwd = playerCamera.transform.forward;
            Vector3 itemPos = _heldItem.transform.position;

            float bestScore = float.MaxValue;
            TreeGrowPlot bestPlot = null;

            for (int i = 0; i < _cachedGrowPlots.Length; i++)
            {
                TreeGrowPlot plot = _cachedGrowPlots[i];
                if (plot == null || !plot.CanPlant)
                    continue;

                Vector3 attachPos = plot.SaplingAttachPoint.position;
                float distToCam = Vector3.Distance(attachPos, camPos);
                float distToItem = Vector3.Distance(attachPos, itemPos);

                if (distToCam <= 28f)
                {
                    plot.SetPlantHighlight(true);
                    _highlightedPlots.Add(plot);
                }

                Vector3 dir = (attachPos - camPos).normalized;
                float angle = Vector3.Angle(camFwd, dir);
                bool withinReach = distToItem <= 4.5f || (distToCam <= reachDistance + 2f && angle <= 26f);
                if (withinReach)
                {
                    float score = angle * 0.08f + distToItem;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPlot = plot;
                    }
                }
            }

            if (bestPlot != null)
            {
                _targetedSaplingPlot = bestPlot;
                if (_ghostPreviewObj != null)
                {
                    _ghostPreviewObj.SetActive(true);
                    _ghostPreviewObj.transform.SetPositionAndRotation(
                        bestPlot.SaplingAttachPoint.position,
                        bestPlot.SaplingAttachPoint.rotation);
                }
            }
            else if (_ghostPreviewObj != null)
            {
                _ghostPreviewObj.SetActive(false);
            }
        }

        private void UpdateToolTargetDiscovery(NurseryTool tool)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            int mask = ~(1 << 2);
            float baseReach = reachDistance * _upgradeReachMultiplier;
            float rayReach = GetEffectiveRayReach(baseReach);
            Vector3 originPos = GetInteractionOrigin();

            RaycastHit[] directHits = Physics.RaycastAll(ray, rayReach, mask, QueryTriggerInteraction.Collide);
            System.Array.Sort(directHits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < directHits.Length; i++)
            {
                Collider col = directHits[i].collider;
                if (col == null || IsPlayerCollider(col) || SnowCoverageManager.IsExclusionCollider(col) || (_heldItem != null && col.transform.IsChildOf(_heldItem.transform)))
                    continue;
                if (Vector3.Distance(directHits[i].point, originPos) <= baseReach + 0.75f
                    && TryExtractToolTarget(tool, col, directHits[i].point, out Component target))
                {
                    AssignToolTarget(target);
                    return;
                }
                if (!col.isTrigger)
                    break;
            }

            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.24f, rayReach, mask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            Component bestTarget = null;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || hits[i].distance >= closest)
                    continue;
                if (Vector3.Distance(hits[i].point, originPos) > baseReach + 0.75f)
                    continue;
                if (TryExtractToolTarget(tool, col, hits[i].point, out Component candidate))
                {
                    closest = hits[i].distance;
                    bestTarget = candidate;
                }
            }

            if (bestTarget != null)
                AssignToolTarget(bestTarget);
        }

        private bool TryExtractToolTarget(NurseryTool tool, Collider col, Vector3 hitPoint, out Component target)
        {
            target = null;
            if (col == null || IsPlayerCollider(col) || (_heldItem != null && col.transform.IsChildOf(_heldItem.transform)))
                return false;

            if (tool.ToolType == NurseryToolType.WateringCan)
            {
                TreeGrowPlot plot = col.GetComponentInParent<TreeGrowPlot>();
                if (plot != null && plot.CanWater)
                {
                    target = plot;
                    return true;
                }
                return false;
            }

            if (NurseryDefaults.IsCuttingTool(tool.ToolType))
            {
                HarvestableBranch branch = col.GetComponentInParent<HarvestableBranch>();
                if (branch != null && branch.CanChop)
                {
                    target = branch;
                    return true;
                }

                TreeGrowPlot plot = col.GetComponentInParent<TreeGrowPlot>();
                if (plot != null && plot.CanHarvest)
                {
                    HarvestableBranch[] branches = plot.GetComponentsInChildren<HarvestableBranch>(false);
                    float bestDistSq = 36f;
                    HarvestableBranch bestBranch = null;
                    for (int i = 0; i < branches.Length; i++)
                    {
                        HarvestableBranch b = branches[i];
                        if (b == null || !b.CanChop)
                            continue;
                        float dSq = (b.CutWorldPosition - hitPoint).sqrMagnitude;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestBranch = b;
                        }
                    }
                    if (bestBranch != null)
                    {
                        target = bestBranch;
                        return true;
                    }
                }
            }

            return false;
        }

        private void AssignToolTarget(Component target)
        {
            _targetedToolTarget = target;
            if (target is HarvestableBranch branch)
            {
                _highlightedBranch = branch;
                _highlightedBranch.SetHighlighted(true);
            }
        }

        private void UpdateSocketDiscovery()
        {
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

                bool withinReach = distToItem <= socketSnapRadius || (distToCam <= treeAttachReach + 4.0f && angle <= 20f);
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
                    _ghostPreviewObj.transform.localScale = Vector3.one;
                    _ghostPreviewObj.transform.SetPositionAndRotation(
                        _targetedSocket.AttachPoint.position,
                        _targetedSocket.AttachPoint.rotation);
                }
                return;
            }

            if (treeState.IsTrunkUpright && TryFindFreeTreeSurface(camPos, camFwd, out _freeAttachParent, out _freeAttachPos, out _freeAttachRot))
            {
                _hasFreeAttach = true;
                if (_ghostPreviewObj != null)
                {
                    _ghostPreviewObj.SetActive(true);
                    _ghostPreviewObj.transform.localScale = Vector3.one;
                    _ghostPreviewObj.transform.SetPositionAndRotation(_freeAttachPos, _freeAttachRot);
                }
            }
            else if (_ghostPreviewObj != null)
            {
                _ghostPreviewObj.SetActive(false);
            }
        }

        private void UpdateFairyLightSpoolPlacement(FairyLightSpool spool, bool primaryDown, bool throwDown)
        {
            bool hasSurface = TryFindFairyLightSurface(out Transform hitSurface, out Vector3 hitPoint);
            if (spool.IsPlacing)
                spool.UpdateLivePreview(hitPoint, hasSurface);

            if (!spool.IsPlacing)
            {
                CurrentPrompt = hasSurface
                    ? $"Aim at surface — [LMB / E] Start {spool.MaxLength:0.#}m Fairy Lights | [RMB] Throw"
                    : $"Holding {_heldItem.DisplayName} ({spool.RemainingLength:0.#}m) — [LMB / E] Drop | [RMB] Throw";
            }
            else if (spool.PlacedPointCount < 2)
            {
                CurrentPrompt = $"[LMB / E] Place Next Point ({spool.RemainingLength:F1}m left) | [RMB] Cancel";
            }
            else
            {
                CurrentPrompt = $"[LMB / E] Place Next Point ({spool.RemainingLength:F1}m left) | [RMB] Finish String";
            }
            HasInteractTarget = true;

            if (throwDown)
            {
                if (spool.IsPlacing)
                {
                    if (spool.PlacedPointCount >= 2)
                        FinishFairyLightSpool(_heldItem, spool);
                    else
                        spool.CancelPlacement();
                }
                else
                {
                    ThrowHeldItem();
                }
                return;
            }

            if (primaryDown && Time.time - _grabbedAtTime > 0.15f)
            {
                if (hasSurface)
                {
                    bool autoFinished = spool.BeginOrAddPoint(hitPoint, hitSurface);
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayPickup();
                    if (autoFinished)
                        FinishFairyLightSpool(_heldItem, spool);
                }
                else if (!spool.IsPlacing)
                {
                    ReleaseOrAttachHeldItem();
                }
            }
        }

        private bool TryFindFairyLightSurface(out Transform surfaceParent, out Vector3 hitPoint)
        {
            surfaceParent = null;
            hitPoint = Vector3.zero;
            if (playerCamera == null)
                return false;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, treeAttachReach + 6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            RaycastHit bestHit = default;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || IsPlayerCollider(c) || (_heldItem != null && c.transform.IsChildOf(_heldItem.transform)))
                    continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestHit = hits[i];
                    found = true;
                }
            }

            if (!found)
                return false;

            surfaceParent = bestHit.collider.transform;
            Vector3 normal = bestHit.normal.sqrMagnitude > 0.001f ? bestHit.normal.normalized : Vector3.up;
            hitPoint = bestHit.point + normal * 0.10f;
            return true;
        }

        private void FinishFairyLightSpool(GrabbableItem item, FairyLightSpool spool)
        {
            if (item == null || spool == null)
                return;
            if (!spool.TryFinishPlacement(out Transform attachParent, out Vector3 rootPos, out Quaternion rootRot))
                return;

            _heldItem = null;
            if (playerController != null)
            {
                playerController.SetCarrying(false);
                playerController.SetHeldItemRadius(0f);
            }
            _holdDistanceAdjust = 0f;
            _isInitialGrabHold = false;
            _suppressNextPrimaryUp = false;
            ClearSocketVisuals();

            bool isNet = item.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem) && netItem.IsSpawned;
            if (isNet)
                netItem.RequestAttachFree(attachParent, rootPos, rootRot);
            item.AttachFreeToSurface(attachParent, rootPos, rootRot);
            spool.FinalizeAfterAttach();

            if (attachSparkleFx != null)
            {
                attachSparkleFx.transform.position = rootPos;
                attachSparkleFx.Play();
            }
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayAttach(item.Category);
        }

        private bool TryFindFreeTreeSurface(Vector3 camPos, Vector3 camFwd, out Transform parentTf, out Vector3 pos, out Quaternion rot)
        {
            parentTf = null;
            pos = Vector3.zero;
            rot = Quaternion.identity;

            Ray ray = new Ray(camPos, camFwd);
            RaycastHit[] hits = Physics.RaycastAll(ray, treeAttachReach + 6f, ~(1 << 2), QueryTriggerInteraction.Collide);
            float bestDist = float.MaxValue;
            RaycastHit bestHit = default;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || IsPlayerCollider(c) || c.transform.IsChildOf(_heldItem.transform))
                    continue;
                if (!c.transform.IsChildOf(treeState.transform))
                    continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestHit = hits[i];
                    found = true;
                }
            }

            if (!found)
                return false;

            parentTf = bestHit.collider.transform;
            Vector3 normal = bestHit.normal.sqrMagnitude > 0.001f ? bestHit.normal.normalized : Vector3.up;

            switch (_heldItem.Category)
            {
                case ItemCategory.Branch:
                    pos = bestHit.point;
                    rot = Quaternion.LookRotation(normal, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
                    break;
                case ItemCategory.FairyLights:
                    pos = bestHit.point + normal * 0.15f;
                    rot = Quaternion.LookRotation(normal, Vector3.up);
                    break;
                default:
                    pos = bestHit.point;
                    rot = Quaternion.identity;
                    break;
            }
            return true;
        }

        private void ReleaseOrAttachHeldItem()
        {
            if (_heldItem == null)
                return;

            GrabbableItem item = _heldItem;
            AttachSocket target = _targetedSocket;
            TreeGrowPlot saplingPlot = _targetedSaplingPlot;
            bool freeAttach = _hasFreeAttach;
            Transform freeParent = _freeAttachParent;
            Vector3 freePos = _freeAttachPos;
            Quaternion freeRot = _freeAttachRot;

            _heldItem = null;
            if (playerController != null)
            {
                playerController.SetCarrying(false);
                playerController.SetHeldItemRadius(0f);
            }
            _holdDistanceAdjust = 0f;
            _isInitialGrabHold = false;
            _suppressNextPrimaryUp = false;
            ClearSocketVisuals();

            bool isNet = item.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem) && netItem.IsSpawned;

            if (saplingPlot != null && saplingPlot.CanPlant && item.TryGetComponent<SaplingItem>(out SaplingItem sapling))
            {
                saplingPlot.RequestPlantSapling(sapling);
                if (attachSparkleFx != null)
                {
                    attachSparkleFx.transform.position = saplingPlot.SaplingAttachPoint.position;
                    attachSparkleFx.Play();
                }
            }
            else if (target != null && target.CanAccept(item))
            {
                if (isNet)
                    netItem.RequestAttachSocket(target);
                item.AttachTo(target);
                if (attachSparkleFx != null)
                {
                    attachSparkleFx.transform.position = target.AttachPoint.position;
                    attachSparkleFx.Play();
                }
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayAttach(item.Category);
                playerController?.AddCameraShake(0.045f);
            }
            else if (freeAttach && freeParent != null)
            {
                if (isNet)
                    netItem.RequestAttachFree(freeParent, freePos, freeRot);
                item.AttachFreeToSurface(freeParent, freePos, freeRot);
                if (attachSparkleFx != null)
                {
                    attachSparkleFx.transform.position = freePos;
                    attachSparkleFx.Play();
                }
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayAttach(item.Category);
                playerController?.AddCameraShake(0.045f);
            }
            else
            {
                Vector3 dropVel = playerCamera != null ? playerCamera.transform.forward * 1.1f : Vector3.zero;
                if (isNet)
                    netItem.RequestRelease(dropVel, Vector3.zero);
                else
                    item.ReleaseLoose(dropVel, Vector3.zero);
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayDrop();
            }
        }

        private void ThrowHeldItem()
        {
            BranchCuttingMinigame.AbortIfActive();
            if (_heldItem == null)
                return;

            GrabbableItem item = _heldItem;
            _heldItem = null;
            if (playerController != null)
            {
                playerController.SetCarrying(false);
                playerController.SetHeldItemRadius(0f);
            }
            _holdDistanceAdjust = 0f;
            _isInitialGrabHold = false;
            _suppressNextPrimaryUp = false;
            ClearSocketVisuals();

            Vector3 dir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
            Vector3 velocity = (dir + Vector3.up * 0.18f).normalized * item.ThrowForce;
            Vector3 angVel = Random.insideUnitSphere * 4.5f;
            if (item.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem) && netItem.IsSpawned)
                netItem.RequestRelease(velocity, angVel);
            else
                item.ReleaseLoose(velocity, angVel);

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayThrow();
            playerController?.AddCameraShake(0.04f);
        }

        private void BuildGhostPreviewForHeld()
        {
            DestroyGhostPreview();
            bool isSapling = _heldItem != null && _heldItem.GetComponent<SaplingItem>() != null;
            if (_heldItem == null || _heldItem.GetComponent<FairyLightSpool>() != null || (_heldItem.SocketType == SocketType.None && !isSapling) || _heldItem.VisualRoot == null)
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

            for (int i = 0; i < _highlightedPlots.Count; i++)
            {
                if (_highlightedPlots[i] != null)
                    _highlightedPlots[i].SetPlantHighlight(false);
            }
            _highlightedPlots.Clear();

            if (_highlightedBranch != null)
            {
                _highlightedBranch.SetHighlighted(false);
                _highlightedBranch = null;
            }
        }

        private void ClearSocketVisuals()
        {
            ClearHighlightsOnly();
            _targetedSocket = null;
            _targetedSaplingPlot = null;
            _targetedToolTarget = null;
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
