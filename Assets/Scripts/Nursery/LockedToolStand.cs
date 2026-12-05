using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Nursery
{
    public class LockedToolStand : MonoBehaviour, IClickInteractable
    {
        [SerializeField] private NurseryToolType toolType = NurseryToolType.PruningShears;
        [SerializeField] private int requiredCuts = 2;
        [SerializeField] private Renderer cageRenderer;
        [SerializeField] private Collider cageCollider;
        [SerializeField] private Text plaqueText;

        private int _currentCuts;
        private bool _isUnlocked;

        public bool CanInteract => !_isUnlocked;

        public string PromptText
        {
            get
            {
                if (_isUnlocked)
                    return string.Empty;
                string toolName = NurseryDefaults.GetToolDisplayName(toolType);
                return $"Locked: {toolName} (Cut {requiredCuts} branches — {_currentCuts}/{requiredCuts})";
            }
        }

        public void Configure(NurseryToolType type, int reqCuts, Renderer cageRend, Collider cageCol, Text label)
        {
            toolType = type;
            requiredCuts = reqCuts;
            cageRenderer = cageRend;
            cageCollider = cageCol;
            plaqueText = label;
        }

        public void ApplyProgress(int currentCuts)
        {
            _currentCuts = currentCuts;
            _isUnlocked = currentCuts >= requiredCuts;

            if (cageRenderer != null)
                cageRenderer.enabled = !_isUnlocked;
            if (cageCollider != null)
                cageCollider.enabled = !_isUnlocked;

            if (plaqueText != null)
            {
                string toolName = NurseryDefaults.GetToolDisplayName(toolType).ToUpperInvariant();
                if (_isUnlocked)
                {
                    plaqueText.text = $"{toolName}\nUNLOCKED";
                    plaqueText.color = new Color(0.55f, 1f, 0.62f, 1f);
                }
                else
                {
                    plaqueText.text = $"{toolName}\nLOCKED ({Mathf.Min(currentCuts, requiredCuts)}/{requiredCuts})";
                    plaqueText.color = new Color(1f, 0.72f, 0.45f, 1f);
                }
            }
        }

        public void OnInteract()
        {
            if (_isUnlocked)
                return;

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlaySwitchLocked();

            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
            {
                int remaining = Mathf.Max(0, requiredCuts - _currentCuts);
                string toolName = NurseryDefaults.GetToolDisplayName(toolType);
                hud.ShowToast($"Cut {remaining} more branch{(remaining == 1 ? "" : "es")} to unlock {toolName}!", 2.4f);
            }
        }
    }
}
