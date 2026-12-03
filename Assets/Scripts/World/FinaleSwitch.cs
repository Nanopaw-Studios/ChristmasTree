using ChristmasTree.Networking;
using UnityEngine;

namespace ChristmasTree
{
    public class FinaleSwitch : MonoBehaviour, IClickInteractable
    {
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private FinaleController finaleController;
        [SerializeField] private MeshRenderer indicatorRenderer;
        [SerializeField] private Transform leverPivot;

        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public Transform LeverPivot => leverPivot;

        public bool CanInteract => finaleController != null && !finaleController.IsRunning;

        public string PromptText
        {
            get
            {
                if (treeState == null || !treeState.IsStarPlaced)
                    return "Locked — Place the Star Topper first!";
                if (treeState.HasFinaleCompleted)
                    return "Click [LMB / E] Replay Lights-On Finale";
                return "Click [LMB / E] PULL SWITCH — LIGHTS ON!";
            }
        }

        public void Configure(TreeStateTracker tracker, FinaleController controller, MeshRenderer indicator, Transform lever)
        {
            treeState = tracker;
            finaleController = controller;
            indicatorRenderer = indicator;
            leverPivot = lever;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (indicatorRenderer == null)
                return;

            bool unlocked = treeState != null && treeState.IsStarPlaced;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (unlocked ? 5f : 2f));
            Color col = unlocked ? new Color(0.25f, 1f, 0.35f, 1f) : new Color(0.95f, 0.2f, 0.15f, 1f);
            float emit = unlocked ? Mathf.Lerp(1.6f, 3.2f, pulse) : Mathf.Lerp(0.4f, 0.9f, pulse);

            indicatorRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, col);
            _mpb.SetColor(EmissionColorId, col * emit);
            indicatorRenderer.SetPropertyBlock(_mpb);
        }

        public void OnInteract()
        {
            if (finaleController == null || finaleController.IsRunning)
                return;

            if (treeState == null || !treeState.IsStarPlaced)
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlaySwitchLocked();
                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                    hud.ShowToast("Place the Star on top of the tree first!", 2.4f);
                return;
            }

            if (TryGetComponent<NetworkFinaleSync>(out NetworkFinaleSync netFinale) && netFinale.IsSpawned)
                netFinale.RequestTriggerFinale();
            else
                finaleController.TriggerFinale();
        }
    }
}
