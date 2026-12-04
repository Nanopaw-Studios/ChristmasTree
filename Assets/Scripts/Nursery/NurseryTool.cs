using System.Collections;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Nursery
{
    [RequireComponent(typeof(GrabbableItem))]
    public class NurseryTool : NetworkBehaviour
    {
        [SerializeField] private NurseryToolType toolType = NurseryToolType.WateringCan;
        [SerializeField] private float useCooldown = 0.36f;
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

        public NurseryToolType ToolType => toolType;
        public GrabbableItem Item => grabbableItem;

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
            if (!hasConfiguredHome)
            {
                homePosition = transform.position;
                homeRotation = transform.rotation;
            }
            CaptureVisualBase();
        }

        private void CaptureVisualBase()
        {
            if (_capturedVisualBase || grabbableItem == null || grabbableItem.VisualRoot == null)
                return;
            _visualBasePos = grabbableItem.VisualRoot.localPosition;
            _visualBaseRot = grabbableItem.VisualRoot.localRotation;
            _capturedVisualBase = true;
        }

        public bool CanTarget(Component target)
        {
            if (target == null)
                return false;

            if (toolType == NurseryToolType.WateringCan)
                return target is TreeGrowPlot plot && plot.CanWater;

            if (toolType == NurseryToolType.Axe)
                return target is HarvestableBranch branch && branch.CanChop;

            return false;
        }

        public string GetActionPrompt(Component target)
        {
            if (toolType == NurseryToolType.WateringCan && target is TreeGrowPlot plot && plot.CanWater)
                return $"Click [LMB / E] Water {plot.SizeLabel} Sapling";

            if (toolType == NurseryToolType.Axe && target is HarvestableBranch branch && branch.CanChop)
                return $"Click [LMB / E] Chop {branch.SizeLabel} Branch";

            return string.Empty;
        }

        public bool TryUseOn(Component target)
        {
            if (Time.time < _nextUseTime || !CanTarget(target))
                return false;

            _nextUseTime = Time.time + useCooldown;

            if (toolType == NurseryToolType.WateringCan && target is TreeGrowPlot plot)
            {
                TriggerUseAnimationLocal();
                if (IsSpawned)
                    NotifyUseServerRpc();
                plot.RequestWater();
                return true;
            }

            if (toolType == NurseryToolType.Axe && target is HarvestableBranch branch)
            {
                TriggerUseAnimationLocal();
                NurseryAudio.EnsureInstance().PlayAxeSwing();
                if (IsSpawned)
                    NotifyUseServerRpc();
                if (branch.OwnerPlot != null)
                    branch.OwnerPlot.RequestChopBranch(branch.BranchIndex);
                return true;
            }

            return false;
        }

        public void ResetToHomeIfLoose()
        {
            if (grabbableItem == null || grabbableItem.State != GrabbableItem.ItemState.Loose)
                return;
            if (IsSpawned && !IsServerInitialized)
                return;

            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = homePosition;
                rb.rotation = homeRotation;
            }
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }

        [ServerRpc(RequireOwnership = false)]
        private void NotifyUseServerRpc()
        {
            PlayUseObserversRpc();
        }

        [ObserversRpc(ExcludeOwner = true)]
        private void PlayUseObserversRpc()
        {
            TriggerUseAnimationLocal();
            if (toolType == NurseryToolType.Axe)
                NurseryAudio.EnsureInstance().PlayAxeSwing();
        }

        private void TriggerUseAnimationLocal()
        {
            CaptureVisualBase();
            if (actionParticles != null)
                actionParticles.Play();

            if (grabbableItem == null || grabbableItem.VisualRoot == null)
                return;

            if (_animRoutine != null)
                StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(toolType == NurseryToolType.Axe ? PlayAxeSwingRoutine() : PlayWaterPourRoutine());
        }

        private IEnumerator PlayWaterPourRoutine()
        {
            Transform vis = grabbableItem.VisualRoot;
            const float dur = 0.45f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                if (grabbableItem == null || grabbableItem.State != GrabbableItem.ItemState.Held || vis == null)
                    break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float wave = Mathf.Sin(t * Mathf.PI);
                vis.localRotation = _visualBaseRot * Quaternion.Euler(wave * 42f, 0f, wave * -12f);
                vis.localPosition = _visualBasePos + new Vector3(0f, -wave * 0.04f, wave * 0.14f);
                yield return null;
            }
            if (vis != null)
            {
                vis.localPosition = _visualBasePos;
                vis.localRotation = _visualBaseRot;
            }
            _animRoutine = null;
        }

        private IEnumerator PlayAxeSwingRoutine()
        {
            Transform vis = grabbableItem.VisualRoot;
            const float dur = 0.28f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                if (grabbableItem == null || grabbableItem.State != GrabbableItem.ItemState.Held || vis == null)
                    break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float angle;
                if (t < 0.25f)
                    angle = Mathf.Lerp(0f, -24f, t / 0.25f);
                else if (t < 0.55f)
                    angle = Mathf.Lerp(-24f, 62f, (t - 0.25f) / 0.30f);
                else
                    angle = Mathf.Lerp(62f, 0f, (t - 0.55f) / 0.45f);

                float roll = Mathf.Sin(t * Mathf.PI) * -18f;
                vis.localRotation = _visualBaseRot * Quaternion.Euler(angle, 0f, roll);
                vis.localPosition = _visualBasePos + new Vector3(0f, -Mathf.Sin(t * Mathf.PI) * 0.06f, Mathf.Sin(t * Mathf.PI) * 0.20f);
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
