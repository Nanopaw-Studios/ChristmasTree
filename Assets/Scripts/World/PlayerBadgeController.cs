using System.Collections;
using ChristmasTree.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChristmasTree
{
    public class PlayerBadgeController : MonoBehaviour
    {
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Transform restAnchor;
        [SerializeField] private NetworkElfPlayer networkPlayer;
        [SerializeField] private PlayerGrabber playerGrabber;

        private Renderer[] _badgeRenderers;
        private Coroutine _scanRoutine;

        public bool IsScanning { get; private set; }
        public string CurrentBadgeName => nameText != null ? nameText.text : string.Empty;
        public bool IsBadgeVisible => badgeRoot != null && badgeRoot.activeSelf;

        public void Configure(GameObject badge, TMP_Text label, Transform anchor)
        {
            badgeRoot = badge;
            nameText = label;
            restAnchor = anchor;
        }

        private void Awake()
        {
            if (networkPlayer == null)
                networkPlayer = GetComponent<NetworkElfPlayer>();
            if (playerGrabber == null)
                playerGrabber = GetComponent<PlayerGrabber>();

            if (badgeRoot != null)
            {
                if (nameText == null)
                    nameText = badgeRoot.GetComponentInChildren<TMP_Text>(true);
                _badgeRenderers = badgeRoot.GetComponentsInChildren<Renderer>(true);
                foreach (var col in badgeRoot.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                SetBadgeVisible(false);
            }

            if (networkPlayer != null)
                networkPlayer.PlayerName.OnChange += HandlePlayerNameChanged;
        }

        private void Start()
        {
            RefreshBadgeName();
        }

        private void OnDestroy()
        {
            if (networkPlayer != null)
                networkPlayer.PlayerName.OnChange -= HandlePlayerNameChanged;
        }

        private void HandlePlayerNameChanged(string prev, string next, bool asServer)
        {
            RefreshBadgeName();
        }

        public void RefreshBadgeName()
        {
            if (nameText == null)
                return;

            string display = networkPlayer != null && !string.IsNullOrEmpty(networkPlayer.PlayerName.Value)
                ? networkPlayer.PlayerName.Value
                : "Elf";
            nameText.text = display;
        }

        public void SetBadgeVisible(bool visible)
        {
            if (badgeRoot == null)
                return;

            badgeRoot.SetActive(visible);
            if (_badgeRenderers != null)
            {
                for (int i = 0; i < _badgeRenderers.Length; i++)
                {
                    if (_badgeRenderers[i] != null)
                    {
                        _badgeRenderers[i].enabled = visible;
                        _badgeRenderers[i].shadowCastingMode = ShadowCastingMode.On;
                    }
                }
            }
            foreach (var canvas in badgeRoot.GetComponentsInChildren<Canvas>(true))
                canvas.enabled = visible;
        }

        public void PlayScanSequence(ScannerInteractable scanner, float duration = 1.1f)
        {
            if (scanner == null || badgeRoot == null)
                return;

            if (_scanRoutine != null)
                StopCoroutine(_scanRoutine);
            _scanRoutine = StartCoroutine(ScanRoutine(scanner, duration));
        }

        private IEnumerator ScanRoutine(ScannerInteractable scanner, float duration)
        {
            IsScanning = true;
            RefreshBadgeName();
            SetBadgeVisible(true);

            Transform badgeTf = badgeRoot.transform;
            Transform originalParent = restAnchor != null ? restAnchor : transform;
            Vector3 startWorldPos = originalParent.position;
            Quaternion startWorldRot = originalParent.rotation;

            var ctrl = GetComponent<ElfPlayerController>();
            if (ctrl != null && !ctrl.IsRemoteProxy && !ctrl.IsThirdPerson && ctrl.PlayerCamera != null && ctrl.PlayerCamera.enabled)
            {
                Transform camTf = ctrl.PlayerCamera.transform;
                startWorldPos = camTf.position + camTf.forward * 0.45f - camTf.up * 0.22f + camTf.right * 0.15f;
                startWorldRot = Quaternion.LookRotation(camTf.forward, Vector3.up);
            }

            badgeTf.SetParent(null, true);
            badgeTf.position = startWorldPos;
            badgeTf.rotation = startWorldRot;

            Vector3 targetPos = scanner.ScanTargetWorldPosition;
            Quaternion targetRot = scanner.ScanTargetWorldRotation;

            float reachTime = Mathf.Min(0.28f, duration * 0.3f);
            float holdTime = Mathf.Max(0.2f, duration - reachTime * 2f);

            float t = 0f;
            while (t < reachTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / reachTime));
                badgeTf.position = Vector3.Lerp(startWorldPos, targetPos, u);
                badgeTf.rotation = Quaternion.Slerp(startWorldRot, targetRot, u);
                if (playerGrabber != null)
                    playerGrabber.SetOverrideIk(badgeTf.position, u);
                yield return null;
            }

            badgeTf.position = targetPos;
            badgeTf.rotation = targetRot;
            if (playerGrabber != null)
                playerGrabber.SetOverrideIk(targetPos, 1f);

            yield return new WaitForSeconds(holdTime);

            t = 0f;
            while (t < reachTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / reachTime));
                Vector3 retPos = originalParent.position;
                Quaternion retRot = originalParent.rotation;
                badgeTf.position = Vector3.Lerp(targetPos, retPos, u);
                badgeTf.rotation = Quaternion.Slerp(targetRot, retRot, u);
                if (playerGrabber != null)
                    playerGrabber.SetOverrideIk(badgeTf.position, 1f - u);
                yield return null;
            }

            if (playerGrabber != null)
                playerGrabber.ClearOverrideIk();

            badgeTf.SetParent(originalParent, false);
            badgeTf.localPosition = Vector3.zero;
            badgeTf.localRotation = Quaternion.identity;
            SetBadgeVisible(false);
            IsScanning = false;
            _scanRoutine = null;
        }
    }
}
