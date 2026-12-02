using System.Collections;
using UnityEngine;

namespace ChristmasTree
{
    public class TreeTrunkController : MonoBehaviour, IHoldInteractable
    {
        [SerializeField] private Transform trunkPivot;
        [SerializeField] private GameObject standClamps;
        [SerializeField] private ParticleSystem snowPuffFx;
        [SerializeField] private TreeStateTracker stateTracker;
        [SerializeField] private float holdDuration = 1.8f;
        [SerializeField] private Vector3 fallenEuler = new Vector3(90f, 0f, 0f);

        private bool _isUpright;
        private bool _isSettling;
        private float _lastCreakProgress;
        private Coroutine _settleCoroutine;

        public string PromptText => _isUpright ? string.Empty : "Hold [LMB / E] Stand Log Upright";
        public bool CanInteract => !_isUpright && !_isSettling;
        public float HoldDuration => holdDuration;
        public bool IsUpright => _isUpright;

        public void Configure(Transform pivot, GameObject clamps, ParticleSystem puff, TreeStateTracker tracker)
        {
            trunkPivot = pivot;
            standClamps = clamps;
            snowPuffFx = puff;
            stateTracker = tracker;
        }

        private void Awake()
        {
            if (trunkPivot != null && !_isUpright)
                trunkPivot.localRotation = Quaternion.Euler(fallenEuler);
            if (standClamps != null && !_isUpright)
                standClamps.SetActive(false);
        }

        public void OnHoldProgress(float progress)
        {
            SetLeverProgress(progress);
        }

        public void SetLeverProgress(float progress)
        {
            if (_isUpright || trunkPivot == null)
                return;

            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            trunkPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(fallenEuler), Quaternion.identity, eased);

            if (Mathf.Abs(progress - _lastCreakProgress) >= 0.30f)
            {
                _lastCreakProgress = progress;
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayLogCreak();
            }
        }

        public void OnHoldCancelled()
        {
            if (_isUpright || trunkPivot == null)
                return;

            _lastCreakProgress = 0f;
            if (_settleCoroutine != null)
                StopCoroutine(_settleCoroutine);
            _settleCoroutine = StartCoroutine(EaseBackDown());
        }

        public void OnHoldCompleted()
        {
            if (_isUpright)
                return;

            _isUpright = true;
            _isSettling = true;
            if (_settleCoroutine != null)
                StopCoroutine(_settleCoroutine);
            _settleCoroutine = StartCoroutine(SettleUprightRoutine());
        }

        public void CompleteStandUpInstant()
        {
            if (_settleCoroutine != null)
                StopCoroutine(_settleCoroutine);

            _isUpright = true;
            _isSettling = false;
            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;
            if (standClamps != null)
                standClamps.SetActive(true);
            if (snowPuffFx != null)
                snowPuffFx.Play();
            if (stateTracker != null)
                stateTracker.NotifyTrunkRaised();
        }

        private IEnumerator EaseBackDown()
        {
            Quaternion startRot = trunkPivot.localRotation;
            Quaternion targetRot = Quaternion.Euler(fallenEuler);
            float t = 0f;
            while (t < 0.35f && !_isUpright)
            {
                t += Time.deltaTime;
                trunkPivot.localRotation = Quaternion.Slerp(startRot, targetRot, t / 0.35f);
                yield return null;
            }
            if (!_isUpright)
                trunkPivot.localRotation = targetRot;
        }

        private IEnumerator SettleUprightRoutine()
        {
            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;
            if (standClamps != null)
                standClamps.SetActive(true);
            if (snowPuffFx != null)
                snowPuffFx.Play();
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayLogThud();

            var player = FindAnyObjectByType<ElfPlayerController>();
            if (player != null)
                player.AddCameraShake(0.18f);

            if (stateTracker != null)
                stateTracker.NotifyTrunkRaised();

            float elapsed = 0f;
            const float settleDur = 0.45f;
            while (elapsed < settleDur && trunkPivot != null)
            {
                elapsed += Time.deltaTime;
                float u = elapsed / settleDur;
                float angle = Mathf.Sin(u * Mathf.PI * 2.5f) * (1f - u) * -3.5f;
                trunkPivot.localRotation = Quaternion.Euler(angle, 0f, angle * 0.3f);
                yield return null;
            }

            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;
            _isSettling = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isUpright || stateTracker == null)
                return;

            if (other.GetComponentInParent<ElfPlayerController>() != null)
                stateTracker.NotifyTreeBumped(0.55f);
        }
    }
}
