using ChristmasTree.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree
{
    public class PlayerNameTag : MonoBehaviour
    {
        [SerializeField] private float heightOffset = 1.15f;
        [SerializeField] private float maxVisibleDistance = 28f;
        [SerializeField] private bool showForLocalInThirdPerson = true;

        private NetworkElfPlayer _networkPlayer;
        private ElfPlayerController _playerController;
        private ActiveRagdollController _activeRagdoll;
        private GameObject _canvasRoot;
        private RectTransform _panelRt;
        private TMP_Text _label;

        public string DisplayedName => _label != null ? _label.text : string.Empty;
        public bool IsTagVisible => _canvasRoot != null && _canvasRoot.activeSelf;

        private void Awake()
        {
            _networkPlayer = GetComponent<NetworkElfPlayer>();
            _playerController = GetComponent<ElfPlayerController>();
            _activeRagdoll = GetComponent<ActiveRagdollController>();
            BuildNameTagUI();
        }

        private void OnEnable()
        {
            if (_networkPlayer != null)
            {
                _networkPlayer.PlayerName.OnChange -= HandlePlayerNameChanged;
                _networkPlayer.PlayerName.OnChange += HandlePlayerNameChanged;
                ApplyName(_networkPlayer.PlayerName.Value);
            }
        }

        private void OnDisable()
        {
            if (_networkPlayer != null)
                _networkPlayer.PlayerName.OnChange -= HandlePlayerNameChanged;
        }

        private void OnDestroy()
        {
            if (_canvasRoot != null)
                Destroy(_canvasRoot);
        }

        private void HandlePlayerNameChanged(string prev, string next, bool asServer)
        {
            ApplyName(next);
        }

        private void ApplyName(string playerName)
        {
            if (_label == null)
                return;

            _label.text = playerName ?? string.Empty;
            if (_panelRt != null)
            {
                float width = Mathf.Clamp(Mathf.Max(140f, _label.preferredWidth + 38f), 140f, 520f);
                _panelRt.sizeDelta = new Vector2(width, 54f);
            }
        }

        private void LateUpdate()
        {
            if (_canvasRoot == null)
                return;

            bool hasName = _label != null && !string.IsNullOrWhiteSpace(_label.text);
            if (!hasName)
            {
                _canvasRoot.SetActive(false);
                return;
            }

            if (_networkPlayer != null && _networkPlayer.IsSpawned && _networkPlayer.IsOwner)
            {
                bool allowLocal = showForLocalInThirdPerson && _playerController != null && _playerController.IsThirdPerson;
                if (!allowLocal)
                {
                    _canvasRoot.SetActive(false);
                    return;
                }
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                _canvasRoot.SetActive(false);
                return;
            }

            Vector3 anchorPos = ResolveAnchorPosition();
            float dist = Vector3.Distance(cam.transform.position, anchorPos);
            if (dist > maxVisibleDistance)
            {
                _canvasRoot.SetActive(false);
                return;
            }

            _canvasRoot.SetActive(true);
            _canvasRoot.transform.position = anchorPos;
            Vector3 lookDir = anchorPos - cam.transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
                _canvasRoot.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        }

        private Vector3 ResolveAnchorPosition()
        {
            if (_activeRagdoll != null)
            {
                if (_activeRagdoll.RagdollHead != null)
                    return _activeRagdoll.RagdollHead.position + Vector3.up * heightOffset;
                if (_activeRagdoll.RagdollHips != null)
                    return _activeRagdoll.RagdollHips.position + Vector3.up * (0.44f + heightOffset);
            }
            return transform.position + Vector3.up * (1.85f + heightOffset);
        }

        private void BuildNameTagUI()
        {
            if (_canvasRoot != null)
                return;

            _canvasRoot = new GameObject("PlayerNameTagCanvas", typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);
            _canvasRoot.transform.localScale = Vector3.one * 0.0045f;

            var canvas = _canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;

            var panelGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(_canvasRoot.transform, false);
            _panelRt = panelGo.GetComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.anchoredPosition = Vector2.zero;
            _panelRt.sizeDelta = new Vector2(220f, 54f);

            var bg = panelGo.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.72f);
            bg.raycastTarget = false;

            var textGo = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(panelGo.transform, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(12f, 4f);
            textRt.offsetMax = new Vector2(-12f, -4f);

            _label = textGo.GetComponent<TextMeshProUGUI>();
            _label.fontSize = 36f;
            _label.fontStyle = FontStyles.Bold;
            _label.color = Color.white;
            _label.alignment = TextAlignmentOptions.Center;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.raycastTarget = false;
            _label.outlineWidth = 0.22f;
            _label.outlineColor = new Color32(0, 0, 0, 210);
        }
    }
}
