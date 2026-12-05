using UnityEngine;

namespace ChristmasTree.Nursery
{
    public class HarvestableBranch : MonoBehaviour, IClickInteractable
    {
        [SerializeField] private TreeGrowPlot ownerPlot;
        [SerializeField] private int branchIndex;
        [SerializeField] private Transform cutPoint;
        [SerializeField] private Collider branchCollider;
        [SerializeField] private Renderer[] highlightRenderers;

        private MaterialPropertyBlock _mpb;
        private bool _isHighlighted;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public TreeGrowPlot OwnerPlot => ownerPlot;
        public int BranchIndex => branchIndex;
        public bool CanChop => ownerPlot != null && ownerPlot.CanChopBranch(branchIndex);
        public string SizeLabel => ownerPlot != null ? ownerPlot.SizeLabel : "Tree";
        public Vector3 CutWorldPosition => cutPoint != null ? cutPoint.position : transform.position;
        public bool CanInteract => CanChop;

        public string PromptText => CanChop
            ? $"Grown {SizeLabel} Branch — Grab a Cutting Tool to Cut"
            : string.Empty;

        public void Configure(TreeGrowPlot plot, int index, Transform cut, Collider col, Renderer[] renderers)
        {
            ownerPlot = plot;
            branchIndex = index;
            cutPoint = cut;
            branchCollider = col;
            highlightRenderers = renderers;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (branchCollider == null)
                branchCollider = GetComponent<Collider>();
            if (highlightRenderers == null || highlightRenderers.Length == 0)
                highlightRenderers = GetComponentsInChildren<Renderer>(true);
        }

        public void SetColliderEnabled(bool enabledState)
        {
            if (branchCollider != null)
                branchCollider.enabled = enabledState;
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_isHighlighted == highlighted)
                return;

            _isHighlighted = highlighted;
            if (highlightRenderers == null)
                return;

            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            Color emissive = highlighted ? new Color(1f, 0.82f, 0.25f, 1f) * 0.45f : Color.black;
            for (int i = 0; i < highlightRenderers.Length; i++)
            {
                Renderer r = highlightRenderers[i];
                if (r == null)
                    continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, emissive);
                r.SetPropertyBlock(_mpb);
            }
        }

        public void OnInteract()
        {
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlaySwitchLocked();
            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
                hud.ShowToast("Grab a Cutting Tool from the Nursery Workbench to cut branches!", 2.4f);
        }
    }
}
