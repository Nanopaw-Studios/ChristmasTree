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
        [SerializeField] private float scanTetherRadius = 2.8f;
        [SerializeField] private int lanyardSegments = 12;
        [SerializeField] private float lanyardWidth = 0.018f;
        [SerializeField] private Color lanyardColor = new Color(0.68f, 0.12f, 0.14f, 1f);

        private Renderer[] _badgeRenderers;
        private Coroutine _scanRoutine;
        private bool _stopRequested;
        private LineRenderer _lanyardLine;
        private Material _lanyardMaterial;
        private Vector3[] _lanyardPoints;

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
            var ctrl = GetComponent<ElfPlayerController>();
            if (ctrl != null && !ctrl.IsRemoteProxy)
            {
                ctrl.SetScanMovementLock(false);
                ctrl.SetScanTether(false, Vector3.zero);
            }
            if (_lanyardMaterial != null)
            {
                Destroy(_lanyardMaterial);
                _lanyardMaterial = null;
            }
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

        public void StartScanning(ScannerInteractable scanner, float reachDuration = 0.28f)
        {
            if (scanner == null)
                return;

            StartScanning(scanner.ScanTargetWorldPosition, scanner.ScanTargetWorldRotation, reachDuration);
        }

        public void StartScanning(Vector3 targetPos, Quaternion targetRot, float reachDuration = 0.28f)
        {
            if (badgeRoot == null)
                return;

            _stopRequested = false;
            if (_scanRoutine != null)
                StopCoroutine(_scanRoutine);
            _scanRoutine = StartCoroutine(ToggleScanRoutine(targetPos, targetRot, reachDuration));
        }

        public void StopScanning()
        {
            _stopRequested = true;
        }

        public void PlayScanSequence(ScannerInteractable scanner, float duration = 1.1f)
        {
            StartScanning(scanner, Mathf.Min(0.28f, duration * 0.3f));
        }

        private IEnumerator ToggleScanRoutine(Vector3 targetPos, Quaternion targetRot, float reachTime)
        {
            IsScanning = true;
            RefreshBadgeName();
            SetBadgeVisible(true);

            Transform badgeTf = badgeRoot.transform;
            Transform originalParent = restAnchor != null ? restAnchor : transform;
            Vector3 startWorldPos = originalParent.position;
            Quaternion startWorldRot = originalParent.rotation;

            var ctrl = GetComponent<ElfPlayerController>();
            if (ctrl != null && !ctrl.IsRemoteProxy)
            {
                ctrl.SetScanTether(true, targetPos, scanTetherRadius);
                if (!ctrl.IsThirdPerson && ctrl.PlayerCamera != null && ctrl.PlayerCamera.enabled)
                {
                    Transform camTf = ctrl.PlayerCamera.transform;
                    startWorldPos = camTf.position + camTf.forward * 0.45f - camTf.up * 0.22f + camTf.right * 0.15f;
                    startWorldRot = Quaternion.LookRotation(camTf.forward, Vector3.up);
                }
            }

            badgeTf.SetParent(null, true);
            badgeTf.position = startWorldPos;
            badgeTf.rotation = startWorldRot;

            reachTime = Mathf.Max(0.12f, reachTime);

            float t = 0f;
            while (t < reachTime && !_stopRequested)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / reachTime));
                badgeTf.position = Vector3.Lerp(startWorldPos, targetPos, u);
                badgeTf.rotation = Quaternion.Slerp(startWorldRot, targetRot, u);
                UpdateLanyardLine(originalParent.position, badgeTf.position);
                if (playerGrabber != null)
                    playerGrabber.SetOverrideIk(badgeTf.position, u);
                yield return null;
            }

            if (playerGrabber != null)
                playerGrabber.ClearOverrideIk();

            while (!_stopRequested)
            {
                badgeTf.position = targetPos;
                badgeTf.rotation = targetRot;
                UpdateLanyardLine(originalParent.position, targetPos);
                yield return null;
            }

            Vector3 fromPos = badgeTf.position;
            Quaternion fromRot = badgeTf.rotation;
            t = 0f;
            while (t < reachTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / reachTime));
                Vector3 retPos = originalParent.position;
                Quaternion retRot = originalParent.rotation;
                badgeTf.position = Vector3.Lerp(fromPos, retPos, u);
                badgeTf.rotation = Quaternion.Slerp(fromRot, retRot, u);
                UpdateLanyardLine(retPos, badgeTf.position);
                if (playerGrabber != null)
                    playerGrabber.SetOverrideIk(badgeTf.position, 1f - u);
                yield return null;
            }

            if (playerGrabber != null)
                playerGrabber.ClearOverrideIk();

            SetLanyardVisible(false);

            if (ctrl != null && !ctrl.IsRemoteProxy)
                ctrl.SetScanTether(false, Vector3.zero);

            badgeTf.SetParent(originalParent, false);
            badgeTf.localPosition = Vector3.zero;
            badgeTf.localRotation = Quaternion.identity;
            SetBadgeVisible(false);
            IsScanning = false;
            _scanRoutine = null;
        }

        private void EnsureLanyardLine()
        {
            if (_lanyardLine != null)
                return;

            var cordGo = new GameObject("BadgeLanyard");
            cordGo.transform.SetParent(transform, false);
            _lanyardLine = cordGo.AddComponent<LineRenderer>();
            _lanyardLine.useWorldSpace = true;
            _lanyardLine.positionCount = Mathf.Max(2, lanyardSegments);
            _lanyardLine.startWidth = lanyardWidth;
            _lanyardLine.endWidth = lanyardWidth;
            _lanyardLine.numCapVertices = 4;
            _lanyardLine.shadowCastingMode = ShadowCastingMode.Off;
            _lanyardLine.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            _lanyardMaterial = new Material(shader);
            _lanyardMaterial.color = lanyardColor;
            if (_lanyardMaterial.HasProperty("_BaseColor"))
                _lanyardMaterial.SetColor("_BaseColor", lanyardColor);
            _lanyardLine.sharedMaterial = _lanyardMaterial;
        }

        private void UpdateLanyardLine(Vector3 startPos, Vector3 endPos)
        {
            EnsureLanyardLine();
            int segCount = Mathf.Max(2, lanyardSegments);
            if (_lanyardPoints == null || _lanyardPoints.Length != segCount)
                _lanyardPoints = new Vector3[segCount];

            if (_lanyardLine.positionCount != segCount)
                _lanyardLine.positionCount = segCount;

            float dist = Vector3.Distance(startPos, endPos);
            float slack = Mathf.Clamp01(1f - dist / Mathf.Max(0.5f, scanTetherRadius));
            float sag = slack * 0.35f;

            for (int i = 0; i < segCount; i++)
            {
                float u = i / (float)(segCount - 1);
                Vector3 p = Vector3.Lerp(startPos, endPos, u);
                p.y -= 4f * u * (1f - u) * sag;
                _lanyardPoints[i] = p;
            }

            _lanyardLine.enabled = true;
            _lanyardLine.SetPositions(_lanyardPoints);
        }

        private void SetLanyardVisible(bool visible)
        {
            if (_lanyardLine != null)
                _lanyardLine.enabled = visible;
        }
    }
}
