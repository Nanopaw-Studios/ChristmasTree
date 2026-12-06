using ChristmasTree.Networking;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// Interactive hold button inside the lift basket for raising (+1) or lowering (-1) the lift.
    /// Uses PlayerGrabber's IHoldInteractable contract so releasing LMB/E immediately stops movement.
    /// </summary>
    public class LiftControlButton : MonoBehaviour, IHoldInteractable
    {
        [SerializeField] private CableLiftController liftController;
        [SerializeField] private NetworkLiftSync networkSync;
        [SerializeField] private int direction = 1;
        [SerializeField] private string buttonLabel = "Up";
        [SerializeField] private Transform buttonCap;
        [SerializeField] private float pressDepth = 0.025f;

        private static int _nextButtonId = 1;
        private int _buttonId;
        private bool _isHeld;
        private Vector3 _capRestLocalPos;
        private bool _hasCapRestPos;

        public string PromptText => $"Hold to Move {buttonLabel} [LMB / E]";
        public bool CanInteract
        {
            get
            {
                if (liftController == null)
                    return false;
                if (direction > 0 && liftController.CurrentHeight >= liftController.MaxHeight - 0.05f)
                    return false;
                if (direction < 0 && liftController.CurrentHeight <= liftController.MinHeight + 0.05f)
                    return false;
                return true;
            }
        }

        public float HoldDuration => 9999f;

        public void Configure(CableLiftController controller, NetworkLiftSync netSync, int dir, string label, Transform cap = null)
        {
            liftController = controller;
            networkSync = netSync;
            direction = dir >= 0 ? 1 : -1;
            buttonLabel = label;
            if (cap != null)
                buttonCap = cap;
        }

        private void Awake()
        {
            _buttonId = _nextButtonId++;
            if (liftController == null)
                liftController = GetComponentInParent<CableLiftController>();
            if (networkSync == null)
                networkSync = GetComponentInParent<NetworkLiftSync>();
            if (buttonCap != null)
            {
                _capRestLocalPos = buttonCap.localPosition;
                _hasCapRestPos = true;
            }
        }

        public void OnHoldProgress(float progress)
        {
            SetPressed(true);
        }

        public void OnHoldCancelled()
        {
            SetPressed(false);
        }

        public void OnHoldCompleted()
        {
            SetPressed(false);
        }

        private void OnDisable()
        {
            SetPressed(false);
        }

        private void OnDestroy()
        {
            SetPressed(false);
        }

        private void SetPressed(bool pressed)
        {
            if (_isHeld == pressed)
                return;
            _isHeld = pressed;

            if (buttonCap != null && _hasCapRestPos)
                buttonCap.localPosition = pressed ? _capRestLocalPos + new Vector3(0f, 0f, pressDepth) : _capRestLocalPos;

            if (networkSync != null && networkSync.IsSpawned)
                networkSync.SendControlInput(_buttonId, direction, pressed);
            else if (liftController != null)
                liftController.SetControlActive(_buttonId, direction, pressed);
        }
    }
}
