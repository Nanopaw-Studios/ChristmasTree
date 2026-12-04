using System.Collections;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Nursery
{
    [RequireComponent(typeof(GrabbableItem))]
    public class NurseryTool : NetworkBehaviour
    {
        [SerializeField] private NurseryToolType toolType = NurseryToolType.WateringCan;
        [SerializeField] private float useCooldown = 0.25f;
        [SerializeField] private GrabbableItem grabbableItem;
        [SerializeField] private ParticleSystem actionParticles;
        [SerializeField] private Vector3 homePosition;
        [SerializeField] private Quaternion homeRotation = Quaternion.identity;
        [SerializeField] private bool hasConfiguredHome;

        private float _nextUseTime;
        private Coroutine _animRoutine;
        private Vector3 _visualBasePos;
        private Quaternion _visualBaseRot = Quaternion.identity;
        private bool _capturedVisualBase;
        private bool _isLocked;
        private Collider _grabCollider;
        private Rigidbody _rb;
        private Outline _outline;

        public NurseryToolType ToolType => toolType;
        public GrabbableItem Item => grabbableItem;
        public bool IsLocked => _isLocked;

        public void Configure(NurseryToolType type, GrabbableItem item, ParticleSystem fx, Vector3 homePos, Quaternion homeRot)
        {
            toolType = type;
            grabbableItem = item;
            actionParticles = fx;
            homePosition = homePos;
            homeRotation = homeRot;
            hasConfiguredHome = true;
        }

        private void Awake()
        {
            if (grabbableItem == null)
                grabbableItem = GetComponent<GrabbableItem>();
            _grabCollider = GetComponent<Collider>();
            _rb = GetComponent<Rigidbody>();
            _outline = GetComponent<Outline>();

            if (!hasConfiguredHome)
            {
                homePosition = transform.position;
                homeRotation = transform.rotation;
            }
            CaptureVisualBase();
        }

        private void Start()
        {
            ApplyLockPhysicsState();
        }

        private void FixedUpdate()
        {
            if (_isLocked && _rb != null && (!_rb.isKinematic || _rb.useGravity))
                ApplyLockPhysicsState();
        }

        private void CaptureVisualBase()
        {
            if (_capturedVisualBase || grabbableItem == null || grabbableItem.VisualRoot == null)
                return;
            _visualBasePos = grabbableItem.VisualRoot.localPosition;
            _visualBaseRot = grabbableItem.VisualRoot.localRotation;
            _capturedVisualBase = true;
        }

        public void SetLockedOnWorkbench(bool locked)
        {
            if (_isLocked == locked)
                return;
            _isLocked = locked;
            ApplyLockPhysicsState();
        }

        private void ApplyLockPhysicsState()
        {
            if (_grabCollider == null)
                _grabCollider = GetComponent<Collider>();
            if (_rb == null)
                _rb = GetComponent<Rigidbody>();
            if (_outline == null)
                _outline = GetComponent<Outline>();

            if (_grabCollider != null)
                _grabCollider.enabled = !_isLocked;
            if (_isLocked && _outline != null)
                _outline.enabled = false;

            if (_rb != null)
            {
                if (_isLocked)
                {
                    if (!_rb.isKinematic)
                    {
                        _rb.linearVelocity = Vector3.zero;
                        _rb.angularVelocity = Vector3.zero;
                    }
                    _rb.useGravity = false;
                    _rb.isKinematic = true;
                    transform.SetPositionAndRotation(homePosition, homeRotation);
                }
                else if (grabbableItem == null || grabbableItem.State == GrabbableItem.ItemState.Loose)
                {
                    _rb.isKinematic = false;
                    _rb.useGravity = true;
                    _rb.WakeUp();
                }
            }
        }

        public bool CanTarget(Component target)
        {
            if (target == null || _isLocked)
                return false;

            if (toolType == NurseryToolType.WateringCan)
                return target is TreeGrowPlot plot && plot.CanWater;

            if (NurseryDefaults.IsCuttingTool(toolType))
                return target is HarvestableBranch branch && branch.CanChop;

            return false;
        }

        public string GetActionPrompt(Component target)
        {
            if (_isLocked)
                return string.Empty;

            if (toolType == NurseryToolType.WateringCan && target is TreeGrowPlot plot && plot.CanWater)
                return $"Water {plot.SizeLabel} Sapling [LMB / E]";

            if (NurseryDefaults.IsCuttingTool(toolType) && target is HarvestableBranch branch && branch.CanChop)
                return $"Cut {branch.SizeLabel} Branch ({NurseryDefaults.GetToolDisplayName(toolType)}) [LMB / E]";

            return string.Empty;
        }

        public bool TryUseOn(Component target, ElfPlayerController playerController = null, PlayerGrabber grabber = null)
        {
            if (_isLocked || Time.time < _nextUseTime || !CanTarget(target))
                return false;

            _nextUseTime = Time.time + useCooldown;

            if (toolType == NurseryToolType.WateringCan && target is TreeGrowPlot plot)
            {
                TriggerToolMotionLocal(0f, true);
                if (IsSpawned)
                    NotifyMotionServerRpc(0f, true);
                plot.RequestWater();
                return true;
            }

            if (NurseryDefaults.IsCuttingTool(toolType) && target is HarvestableBranch branch)
            {
                BranchCuttingMinigame minigame = BranchCuttingMinigame.EnsureInstance();
                if (minigame != null)
                {
                    minigame.BeginMinigame(this, branch, playerController, grabber);
                    return true;
                }
            }

            return false;
        }

        public void TriggerCuttingStroke(float directionOrIntensity, bool playLocalVisual)
        {
            if (playLocalVisual)
                TriggerToolMotionLocal(directionOrIntensity, true);
            if (IsSpawned)
                NotifyMotionServerRpc(directionOrIntensity, true);
        }

        public void ResetToHomeIfLoose()
        {
            if (_isLocked || grabbableItem == null || grabbableItem.State != GrabbableItem.ItemState.Loose)
                return;
            if (IsSpawned && !IsServerInitialized)
                return;

            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = homePosition;
                rb.rotation = homeRotation;
            }
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }

        [ServerRpc(RequireOwnership = false)]
        private void NotifyMotionServerRpc(float intensity, bool playAudio)
        {
            PlayMotionObserversRpc(intensity, playAudio);
        }

        [ObserversRpc(ExcludeOwner = true)]
        private void PlayMotionObserversRpc(float intensity, bool playAudio)
        {
            TriggerToolMotionLocal(intensity, playAudio);
            if (playAudio && toolType == NurseryToolType.Axe)
                NurseryAudio.EnsureInstance().PlayAxeSwing();
        }

        private void TriggerToolMotionLocal(float intensity, bool playParticles)
        {
            CaptureVisualBase();
            if (playParticles && actionParticles != null)
                actionParticles.Play();

            if (grabbableItem == null || grabbableItem.VisualRoot == null)
                return;

            if (_animRoutine != null)
                StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(PlayMotionRoutine(intensity));
        }

        private IEnumerator PlayMotionRoutine(float intensity)
        {
            Transform vis = grabbableItem.VisualRoot;
            float dur = toolType switch
            {
                NurseryToolType.WateringCan => 0.45f,
                NurseryToolType.ButterKnife => 0.14f,
                NurseryToolType.PruningShears => 0.18f,
                NurseryToolType.HandSaw => 0.22f,
                NurseryToolType.Axe => 0.26f,
                _ => 0.22f
            };

            float elapsed = 0f;
            while (elapsed < dur)
            {
                if (grabbableItem == null || grabbableItem.State != GrabbableItem.ItemState.Held || vis == null)
                    break;

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float wave = Mathf.Sin(t * Mathf.PI);

                if (toolType == NurseryToolType.WateringCan)
                {
                    vis.localRotation = _visualBaseRot * Quaternion.Euler(wave * 42f, 0f, wave * -12f);
                    vis.localPosition = _visualBasePos + new Vector3(0f, -wave * 0.04f, wave * 0.14f);
                }
                else if (toolType == NurseryToolType.ButterKnife)
                {
                    float jiggle = Mathf.Sin(t * Mathf.PI * 2f);
                    vis.localRotation = _visualBaseRot * Quaternion.Euler(wave * 18f, jiggle * 14f, wave * -12f);
                    vis.localPosition = _visualBasePos + new Vector3(jiggle * 0.05f, -wave * 0.03f, wave * 0.16f);
                }
                else if (toolType == NurseryToolType.PruningShears)
                {
                    vis.localRotation = _visualBaseRot * Quaternion.Euler(wave * 24f, 0f, wave * -10f);
                    vis.localPosition = _visualBasePos + new Vector3(0f, 0f, wave * 0.18f);
                }
                else if (toolType == NurseryToolType.HandSaw)
                {
                    float dirSign = intensity >= 0f ? 1f : -1f;
                    vis.localRotation = _visualBaseRot * Quaternion.Euler(wave * 10f, 0f, 0f);
                    vis.localPosition = _visualBasePos + new Vector3(0f, -wave * 0.02f, dirSign * wave * 0.22f);
                }
                else
                {
                    float angle = t < 0.25f
                        ? Mathf.Lerp(0f, -24f, t / 0.25f)
                        : (t < 0.55f ? Mathf.Lerp(-24f, 62f, (t - 0.25f) / 0.30f) : Mathf.Lerp(62f, 0f, (t - 0.55f) / 0.45f));
                    float roll = wave * -18f;
                    vis.localRotation = _visualBaseRot * Quaternion.Euler(angle, 0f, roll);
                    vis.localPosition = _visualBasePos + new Vector3(0f, -wave * 0.06f, wave * 0.20f);
                }

                yield return null;
            }

            if (vis != null)
            {
                vis.localPosition = _visualBasePos;
                vis.localRotation = _visualBaseRot;
            }
            _animRoutine = null;
        }
    }
}
